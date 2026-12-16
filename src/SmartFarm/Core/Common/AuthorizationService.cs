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

    // Nghiệp vụ theo nhà kính (Admin: mọi nhà kính, Technician: nhà kính được giao)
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
/// <param name="IsUnrestricted">true = Admin, không giới hạn NhaKinhID.</param>
/// <param name="GreenhouseId">NhaKinhID của Technician (null khi Admin).</param>
public readonly record struct GreenhouseScope(bool IsUnrestricted, int? GreenhouseId)
{
    // Truyền thẳng vào SQL:  WHERE @isAdmin = TRUE OR "NhaKinhID" = @greenhouseId
    // (Technician luôn có GreenhouseId; Admin có IsUnrestricted = true.)
}

public static class AuthorizationService
{
    private static readonly HashSet<Permission> TechnicianPermissions = new()
    {
        Permission.ViewDashboard,
        Permission.ChangeOwnPassword,
        Permission.ViewGreenhouses,
        Permission.ViewCrops,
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
        Permission.ViewReports,
        Permission.UseAi
    };

    private static readonly HashSet<Permission> AdminPermissions = new((Permission[])Enum.GetValues(typeof(Permission)));

    // Route nào cần quyền nào. Route không có trong bảng => bị từ chối.
    private static readonly Dictionary<string, Permission> RoutePermissions = new(StringComparer.Ordinal)
    {
        [AppRoutes.Dashboard] = Permission.ViewDashboard,
        [AppRoutes.Greenhouses] = Permission.ViewGreenhouses,
        [AppRoutes.Members] = Permission.ManageMembers,
        [AppRoutes.Plants] = Permission.ViewCrops,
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

    public static bool CanAccess(string route, User? user) =>
        RoutePermissions.TryGetValue(route, out Permission required) && HasPermission(user, required);

    public static bool CanAccess(string route) => CanAccess(route, AppSession.CurrentUser);

    /// <summary>Ném UnauthorizedAccessException nếu người dùng hiện tại không có quyền (lớp bảo vệ thứ hai).</summary>
    public static void Demand(Permission permission)
    {
        if (!HasPermission(permission))
            throw new UnauthorizedAccessException("Bạn không có quyền truy cập chức năng này.");
    }

    /// <summary>Admin: mọi nhà kính. Technician: chỉ nhà kính được giao. Vai trò khác: không được truy cập.</summary>
    public static bool CanAccessGreenhouse(User? user, int greenhouseId)
    {
        if (user is null || !user.TrangThai) return false;
        return user.VaiTro switch
        {
            RoleEnum.Admin => true,
            RoleEnum.Technician => user.NhaKinhID.HasValue && user.NhaKinhID.Value == greenhouseId,
            _ => false
        };
    }

    public static bool CanAccessGreenhouse(int greenhouseId) => CanAccessGreenhouse(AppSession.CurrentUser, greenhouseId);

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
            RoleEnum.Admin => new GreenhouseScope(true, null),
            RoleEnum.Technician when user.NhaKinhID.HasValue => new GreenhouseScope(false, user.NhaKinhID),
            _ => throw new UnauthorizedAccessException("Tài khoản không có phạm vi nhà kính hợp lệ.")
        };
    }
}
