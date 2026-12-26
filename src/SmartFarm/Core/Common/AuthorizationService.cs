using System;
using System.Collections.Generic;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;

namespace SmartFarm.Core.Common;

/// <summary>Các quyền nghiệp vụ. Ma trận Admin/Technician nằm tập trung trong AuthorizationService.</summary>
public enum Permission
{
    ViewDashboard,
    ChangeOwnPassword,

    // Quản trị (chỉ Admin, ngoại trừ ConfigureThresholds được cấp theo nhà kính).
    ManageAccounts,
    ManageMembers,
    AssignRoles,
    ManageGreenhouses,
    ManageCrops,
    ManageSeasons,
    ManageDevices,
    ManageSensors,
    ConfigureThresholds,
    CreateTasks,
    AssignTasks,
    ApproveTasks,
    ViewSystemReports,
    DeleteCriticalData,

    // Nghiệp vụ theo nhà kính (Admin tổng: mọi nhà kính; Admin/KTV có mã nhà kính: phạm vi được giao)
    ViewGreenhouses,
    ViewCrops,
    UpdateSeasons,
    RecordGrowthLogs,
    RecordHarvests,
    RecordCosts,
    ViewIoT,
    UpdateDeviceStatus,
    ViewAlerts,
    HandleAlerts,
    ViewTasks,
    PerformTasks,
    ViewReports,
    UseAi
}

/// <summary>Phạm vi dữ liệu nhà kính mà người dùng được truy cập - dùng cho Repository/Service.</summary>
/// <param name="IsUnrestricted">true chỉ với Admin tổng (NhaKinhID null).</param>
/// <param name="GreenhouseId">NhaKinhID được giao cho Admin quản lý hoặc Technician.</param>
public readonly record struct GreenhouseScope(bool IsUnrestricted, int? GreenhouseId)
{
    // Truyền thẳng vào SQL: WHERE @isAdmin = TRUE OR "NhaKinhID" = @greenhouseId.
}

public static class AuthorizationService
{
    private static readonly HashSet<Permission> TechnicianPermissions = new()
    {
        Permission.ViewDashboard,
        Permission.ChangeOwnPassword,
        Permission.ViewGreenhouses,
        Permission.UpdateSeasons,
        Permission.RecordGrowthLogs,
        Permission.RecordHarvests,
        Permission.RecordCosts,
        Permission.ViewIoT,
        Permission.ConfigureThresholds,
        Permission.UpdateDeviceStatus,
        Permission.ViewAlerts,
        Permission.HandleAlerts,
        Permission.ViewTasks,
        Permission.PerformTasks,
        Permission.UseAi
    };

    private static readonly HashSet<Permission> AdminPermissions = new((Permission[])Enum.GetValues(typeof(Permission)));

    // Route nào cần quyền nào. Route không có trong bảng => bị từ chối.
    private static readonly Dictionary<string, Permission> RoutePermissions = new(StringComparer.Ordinal)
    {
        [AppRoutes.Dashboard] = Permission.ViewDashboard,
        [AppRoutes.Greenhouses] = Permission.ViewGreenhouses,
        [AppRoutes.GrowthLogs] = Permission.RecordGrowthLogs,
        [AppRoutes.Members] = Permission.ManageMembers,
        [AppRoutes.Plants] = Permission.ManageCrops,
        [AppRoutes.Seasons] = Permission.UpdateSeasons,
        [AppRoutes.Tasks] = Permission.ViewTasks,
        [AppRoutes.IoT] = Permission.ViewIoT,
        [AppRoutes.Ai] = Permission.UseAi,
        [AppRoutes.Statistics] = Permission.ViewReports,
        [AppRoutes.Profile] = Permission.ChangeOwnPassword
    };

    public static bool HasPermission(User? user, Permission permission)
    {
        if (user is null || !user.TrangThai) return false;

        return user.VaiTro switch
        {
            RoleEnum.Admin => AdminPermissions.Contains(permission),
            RoleEnum.Technician => TechnicianPermissions.Contains(permission),
            _ => false // vai trò lạ => không có quyền nào
        };
    }

    public static bool HasPermission(Permission permission) => HasPermission(AppSession.CurrentUser, permission);

    public static bool CanAccess(string route, User? user)
    {
        if (user?.VaiTro != RoleEnum.Admin &&
            string.Equals(route, AppRoutes.Statistics, StringComparison.Ordinal))
            return false;

        if (user?.VaiTro == RoleEnum.Admin &&
            string.Equals(route, AppRoutes.IoT, StringComparison.Ordinal))
            return false;

        return RoutePermissions.TryGetValue(route, out Permission required) && HasPermission(user, required);
    }

    public static bool CanAccess(string route) => CanAccess(route, AppSession.CurrentUser);

    /// <summary>Ném UnauthorizedAccessException nếu người dùng hiện tại không có quyền (lớp bảo vệ thứ hai).</summary>
    public static void Demand(Permission permission)
    {
        if (!HasPermission(permission))
            throw new UnauthorizedAccessException("Bạn không có quyền truy cập chức năng này.");
    }

    /// <summary>Admin tổng: mọi nhà kính; Admin/KTV có phạm vi: chỉ nhà kính được giao.</summary>
    public static bool CanAccessGreenhouse(User? user, int greenhouseId)
    {
        if (user is null || !user.TrangThai || greenhouseId <= 0) return false;
        return user.VaiTro switch
        {
            RoleEnum.Admin => user.NhaKinhID is null || user.NhaKinhID == greenhouseId,
            RoleEnum.Technician => user.NhaKinhID.HasValue && user.NhaKinhID.Value == greenhouseId,
            _ => false
        };
    }

    public static bool CanAccessGreenhouse(int greenhouseId) => CanAccessGreenhouse(AppSession.CurrentUser, greenhouseId);

    /// <summary>Admin toàn cục quản lý mọi tài khoản; Admin gắn nhà kính chỉ quản lý KTV của nhà kính đó.</summary>
    public static bool CanManageEmployeeInScope(
        RoleEnum actorRole, bool actorActive, int? actorGreenhouseId,
        RoleEnum employeeRole, int? employeeGreenhouseId)
    {
        if (!actorActive || actorRole != RoleEnum.Admin)
            return false;

        return actorGreenhouseId is null
            || (employeeRole == RoleEnum.Technician && employeeGreenhouseId == actorGreenhouseId);
    }

    /// <summary>
    /// Phạm vi lọc dữ liệu cho người dùng hiện tại. Lấy từ session, KHÔNG nhận NhaKinhID từ UI
    /// nên Technician không thể tự truyền nhà kính khác.
    /// </summary>
    public static GreenhouseScope GetGreenhouseScope()
    {
        User? user = AppSession.CurrentUser;
        if (user is null || !user.TrangThai)
            throw new UnauthorizedAccessException("Chưa đăng nhập.");

        return user.VaiTro switch
        {
            RoleEnum.Admin when user.NhaKinhID is null => new GreenhouseScope(true, null),
            RoleEnum.Admin when user.NhaKinhID is > 0 => new GreenhouseScope(false, user.NhaKinhID),
            RoleEnum.Technician when user.NhaKinhID is > 0 => new GreenhouseScope(false, user.NhaKinhID),
            _ => throw new UnauthorizedAccessException("Tài khoản không có phạm vi nhà kính hợp lệ.")
        };
    }
}
