using System;
using System.Threading;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;

namespace SmartFarm.Core.Common;

/// <summary>Người dùng đang đăng nhập. Chỉ SignIn/SignOut mới thay đổi được trạng thái.</summary>
public static class AppSession
{
    private static User? currentUser;

    public static event Action? CurrentUserChanged;

    public static User? CurrentUser => Volatile.Read(ref currentUser);
    public static bool IsLoggedIn => CurrentUser != null;

    /// <summary>Tên cũ của <see cref="IsLoggedIn"/>, giữ lại vì MainDashboardForm đang dùng.</summary>
    public static bool IsAuthenticated => IsLoggedIn;

    /// <summary>NguoiDungID của người đang đăng nhập; null nếu chưa đăng nhập.</summary>
    public static int? CurrentUserId => CurrentUser?.NguoiDungID;
    public static RoleEnum? CurrentRole => CurrentUser?.VaiTro;
    public static int? CurrentGreenhouseId => CurrentUser?.NhaKinhID;
    public static bool IsAdmin => CurrentUser?.VaiTro == RoleEnum.Admin;
    public static bool IsTechnician => CurrentUser?.VaiTro == RoleEnum.Technician;

    public static void SignIn(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.TrangThai)
            throw new InvalidOperationException("Không thể đăng nhập bằng tài khoản đang bị khóa.");
        if (!Enum.IsDefined(user.VaiTro))
            throw new InvalidOperationException("Không thể đăng nhập với vai trò không hợp lệ.");

        // Không giữ hash mật khẩu trong RAM sau khi xác thực xong.
        Interlocked.Exchange(ref currentUser, user.WithoutPasswordHash());
        CurrentUserChanged?.Invoke();
    }

    public static void SignOut()
    {
        Interlocked.Exchange(ref currentUser, null);
        CurrentUserChanged?.Invoke();
    }

    /// <summary>Kết quả kiểm tra phiên cũ không được đăng xuất một phiên mới vừa được tạo.</summary>
    public static bool TrySignOut(User expected)
    {
        bool signedOut = ReferenceEquals(
            Interlocked.CompareExchange(ref currentUser, null, expected), expected);
        if (signedOut) CurrentUserChanged?.Invoke();
        return signedOut;
    }
}
