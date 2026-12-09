using SmartFarm.Core.Enums;

namespace SmartFarm.Features.Auth.Models;

/// <summary>Thông tin tài khoản từ public.nguoi_dung. Model không chứa logic truy cập database.</summary>
public class User
{
    public int NguoiDungID { get; init; }
    public string HoTen { get; init; } = string.Empty;
    public string TenDangNhap { get; init; } = string.Empty;
    public string MatKhauHash { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public RoleEnum VaiTro { get; init; }
    public int? NhaKinhID { get; init; }
    public string? TenNhaKinh { get; init; }
    public bool TrangThai { get; init; }

    public string RoleDisplayName => VaiTro.ToDisplayName();
    public bool IsAdmin => VaiTro == RoleEnum.Admin;
    public bool IsTechnician => VaiTro == RoleEnum.Technician;

    /// <summary>Bản sao không chứa hash mật khẩu - dùng để lưu trong AppSession.</summary>
    public User WithoutPasswordHash() => new()
    {
        NguoiDungID = NguoiDungID,
        HoTen = HoTen,
        TenDangNhap = TenDangNhap,
        MatKhauHash = string.Empty,
        Email = Email,
        VaiTro = VaiTro,
        NhaKinhID = NhaKinhID,
        TenNhaKinh = TenNhaKinh,
        TrangThai = TrangThai
    };
}
