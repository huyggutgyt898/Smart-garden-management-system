using System;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;

namespace SmartFarm.Core.Common;

/// <summary>Người dùng đang đăng nhập. Chỉ SignIn/SignOut mới thay đổi được trạng thái.</summary>
public static class AppSession
{
    private static volatile User? currentUser;

    public static User? CurrentUser => currentUser;
    public static bool IsLoggedIn => currentUser != null;

    /// <summary>Tên cũ của <see cref="IsLoggedIn"/>, giữ lại vì MainDashboardForm đang dùng.</summary>
    public static bool IsAuthenticated => IsLoggedIn;

    /// <summary>NguoiDungID của người đang đăng nhập; null nếu chưa đăng nhập.</summary>
    public static int? CurrentUserId => currentUser?.NguoiDungID;
    public static RoleEnum? CurrentRole => currentUser?.VaiTro;
    public static int? CurrentGreenhouseId => currentUser?.NhaKinhID;
    public static bool IsAdmin => currentUser?.VaiTro == RoleEnum.Admin;
    public static bool IsTechnician => currentUser?.VaiTro == RoleEnum.Technician;

    public static void SignIn(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.TrangThai)
            throw new InvalidOperationException("Không thể đăng nhập bằng tài khoản đang bị khóa.");
        if (!Enum.IsDefined(user.VaiTro))
            throw new InvalidOperationException("Không thể đăng nhập với vai trò không hợp lệ.");

        // Không giữ hash mật khẩu trong RAM sau khi xác thực xong.
        currentUser = user.WithoutPasswordHash();
    }

    public static void SignOut() => currentUser = null;
}