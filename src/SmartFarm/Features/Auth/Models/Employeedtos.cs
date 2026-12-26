using System;
using System.Collections.Generic;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Garden.Models;

namespace SmartFarm.Features.Auth.Models;

/// <summary>
/// Bộ lọc danh sách nhân viên. Chỉ mang dữ liệu; Service kiểm tra và chuẩn hóa đầu vào.
/// </summary>
public sealed record EmployeeQuery
{
    /// <summary>NULL hoặc rỗng: không lọc từ khóa.</summary>
    public string? Keyword { get; init; }

    /// <summary>NULL: tất cả vai trò. Dùng RoleEnum hiện có, không tạo enum vai trò khác.</summary>
    public RoleEnum? VaiTro { get; init; }

    /// <summary>NULL: tất cả; true: hoạt động; false: bị khóa.</summary>
    public bool? TrangThai { get; init; }

    /// <summary>NULL: không giới hạn nhà kính; giá trị cụ thể: nhà kính cần lọc.</summary>
    public int? NhaKinhID { get; init; }

    /// <summary>
    /// Lọc phân công KTV qua NguoiDung.NhaKinhID: NULL là tất cả,
    /// true là đã phân công, false là chưa phân công.
    /// Service xử lý trường hợp bộ lọc này mâu thuẫn với NhaKinhID.
    /// </summary>
    public bool? DaPhanCong { get; init; }

    /// <summary>
    /// Chỉ dành cho danh sách KTV có thể thêm: chỉ trả về KTV chưa có nhà kính.
    /// </summary>
    public bool OnlyUnassignedTechnicians { get; init; }

    /// <summary>Số trang bắt đầu từ 1, cùng quy ước với GardenService.</summary>
    public int PageNumber { get; init; } = 1;

    /// <summary>Mặc định 50; Service kiểm tra giới hạn như hợp đồng phân trang hiện có.</summary>
    public int PageSize { get; init; } = 50;
}

/// <summary>
/// Dòng dữ liệu an toàn của danh sách nhân viên, dùng chung định danh với <see cref="User"/>.
/// Đây là DTO hiển thị, không phải model người dùng thứ hai ánh xạ bảng NguoiDung.
/// </summary>
public sealed record EmployeeListItem
{
    public int NguoiDungID { get; init; }
    public string HoTen { get; init; } = string.Empty;
    public string TenDangNhap { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? SoDienThoai { get; init; }
    public RoleEnum VaiTro { get; init; }
    public bool TrangThai { get; init; }

    /// <summary>Phân công qua NguoiDung.NhaKinhID; NULL khi chưa được giao.</summary>
    public int? NhaKinhID { get; init; }

    /// <summary>Tên lấy từ quan hệ NhaKinh; không phải cột của NguoiDung.</summary>
    public string? TenNhaKinh { get; init; }
}

/// <summary>Kết quả một trang nhân viên. TotalCount là tổng số bản ghi thỏa bộ lọc.</summary>
public sealed record EmployeePage
{
    public IReadOnlyList<EmployeeListItem> Items { get; init; } = Array.Empty<EmployeeListItem>();
    public long TotalCount { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
}

/// <summary>
/// Yêu cầu tạo nhân viên kèm tài khoản; ID do database tự sinh.
/// Mật khẩu chỉ tồn tại trong yêu cầu này. Không log hoặc lưu nguyên request;
/// Service sử dụng PasswordHasher hiện có trước khi chuyển dữ liệu ghi cho Repository.
/// Phân công nhà kính là thao tác riêng qua GardenService.
/// Tài khoản tạo từ màn hình này luôn là KTV; request không có vai trò để chọn.
/// </summary>
public sealed record EmployeeCreateRequest
{
    public string HoTen { get; init; } = string.Empty;

    /// <summary>
    /// Tên đăng nhập dùng với Login hiện có. Service áp dụng cùng cơ chế Trim
    /// và so sánh không phân biệt hoa/thường của Auth; DTO không tự chuẩn hóa.
    /// </summary>
    public string TenDangNhap { get; init; } = string.Empty;

    /// <summary>Email liên hệ/tài khoản; Login hiện tại vẫn tìm theo TenDangNhap.</summary>
    public string Email { get; init; } = string.Empty;

    public string? SoDienThoai { get; init; }
    public bool TrangThai { get; init; } = true;
    public string MatKhauBanDau { get; init; } = string.Empty;
    public string XacNhanMatKhau { get; init; } = string.Empty;

    /// <summary>Không để ToString tự sinh của record đưa mật khẩu vào chuỗi chẩn đoán.</summary>
    public override string ToString() => nameof(EmployeeCreateRequest);
}

/// <summary>
/// Các trường hồ sơ được phép thay đổi. ID truyền riêng cho Service;
/// tên đăng nhập giữ ổn định, trạng thái và phân công dùng nghiệp vụ riêng.
/// NULL SoDienThoai biểu thị bỏ số điện thoại; đây là yêu cầu cập nhật toàn bộ hồ sơ,
/// không phải bản vá từng trường.
/// </summary>
public sealed record EmployeeUpdateRequest
{
    public string HoTen { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? SoDienThoai { get; init; }
}

/// <summary>
/// Chi tiết hồ sơ an toàn. Không đưa model User chứa dữ liệu xác thực vào DTO trả về.
/// Quan hệ KTV được giao và quan hệ Admin quản lý được biểu diễn riêng bằng DTO Garden hiện có.
/// </summary>
public sealed record EmployeeDetail
{
    public int NguoiDungID { get; init; }
    public string HoTen { get; init; } = string.Empty;
    public string TenDangNhap { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? SoDienThoai { get; init; }
    public RoleEnum VaiTro { get; init; }
    public bool TrangThai { get; init; }

    /// <summary>Phạm vi nhà kính trong NguoiDung; Admin NULL là Admin tổng.</summary>
    public int? NhaKinhID { get; init; }

    /// <summary>Tên nhà kính được nối từ NguoiDung.NhaKinhID.</summary>
    public string? TenNhaKinh { get; init; }

    /// <summary>
    /// Phân công KTV qua NguoiDung.NhaKinhID; NULL khi chưa phân công hoặc không áp dụng.
    /// Dùng TechnicianOption hiện có để mang ID và tên nhà kính được giao.
    /// </summary>
    public TechnicianOption? PhanCongNhaKinh { get; init; }

    /// <summary>Nhà kính có NhaKinh.AdminID tham chiếu nhân viên; rỗng khi không có.</summary>
    public IReadOnlyList<GardenDto> NhaKinhQuanLy { get; init; } = Array.Empty<GardenDto>();
}

/// <summary>
/// Snapshot dữ liệu đã hiển thị để Service/Repository phát hiện thay đổi đồng thời.
/// Không phải quyền được tin cậy từ UI, không phải model ánh xạ database,
/// không bổ sung cột version và không mang dữ liệu xác thực.
/// </summary>
public sealed record EmployeeSnapshot
{
    /// <summary>Tái sử dụng ID, vai trò, trạng thái và phân công trong UserAssignmentInfo.</summary>
    public UserAssignmentInfo TaiKhoan { get; init; } = new();

    public string HoTen { get; init; } = string.Empty;
    public string TenDangNhap { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? SoDienThoai { get; init; }
}

/// <summary>Mã kết quả ghi dữ liệu; không chứa kiểm tra quyền hoặc thông báo UI.</summary>
public enum EmployeeWriteStatus
{
    None = 0,
    Success = 1,
    NotFound = 2,
    DuplicateUsername = 3,
    DuplicateEmail = 4,
    Conflict = 5,
    ProtectedAdmin = 6,
    ManagerHandoverRequired = 7,
    AssignmentHandoverRequired = 8,
    OpenTasksPending = 9,
    ReferencedData = 10
}

/// <summary>
/// Kết quả Repository để Service ánh xạ sang Result/Result&lt;T&gt; hiện có.
/// NguoiDungID có thể NULL khi thao tác thất bại hoặc không tìm thấy nhân viên.
/// </summary>
public sealed record EmployeeWriteResult(EmployeeWriteStatus Status, int? NguoiDungID = null);