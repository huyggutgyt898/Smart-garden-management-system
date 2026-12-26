using SmartFarm.Core.Enums;
using System;

namespace SmartFarm.Features.Garden.Models;

/// <summary>Thông tin nhà kính và tên người quản lý lấy từ quan hệ.</summary>
public sealed record GardenDto
{
    public int NhaKinhID { get; init; }
    public string TenNhaKinh { get; init; } = string.Empty;
    public string? ViTri { get; init; }
    public int? AdminID { get; init; }
    public string? TenNguoiQuanLy { get; init; }
    public string? EmailNguoiQuanLy { get; init; }
    public string? SoDienThoaiNguoiQuanLy { get; init; }
    public string? TenNhanVienDuocPhanCong { get; init; }
}

/// <summary>Chỉ chứa các cột được phép ghi; mã nhà kính do database sinh.</summary>
public sealed record GardenInput
{
    public string TenNhaKinh { get; init; } = string.Empty;
    public string? ViTri { get; init; }
    public int? AdminID { get; init; }
}

/// <summary>Người quản lý có thể chọn, không chứa mật khẩu hoặc thông tin liên hệ.</summary>
public sealed record ManagerOption
{
    public int NguoiDungID { get; init; }
    public string HoTen { get; init; } = string.Empty;
    public RoleEnum VaiTro { get; init; }
    public bool TrangThai { get; init; }
}

/// <summary>Lựa chọn kỹ thuật viên và nhà kính đang được phân công.</summary>
public sealed record TechnicianOption
{
    public int NguoiDungID { get; init; }
    public string HoTen { get; init; } = string.Empty;
    public RoleEnum VaiTro { get; init; }
    public bool TrangThai { get; init; }
    public int? NhaKinhID { get; init; }

    /// <summary>Tên từ quan hệ; NULL khi chưa được phân công hoặc không có tên trả về.</summary>
    public string? TenNhaKinh { get; init; }
}

/// <summary>
/// Dữ liệu nhân viên hiển thị trong nhà kính, không sử dụng model User chứa hash mật khẩu.
/// Email và số điện thoại chỉ được truy vấn riêng cho danh sách đồng nghiệp KTV cùng nhà kính.
/// </summary>
public sealed record GardenStaffItem
{
    public int NguoiDungID { get; init; }
    public string HoTen { get; init; } = string.Empty;
    public RoleEnum VaiTro { get; init; }
    public bool TrangThai { get; init; }

    /// <summary>Email NOT NULL trong DB, nhưng NULL trong DTO khi không được phép trả về.</summary>
    public string? Email { get; init; }

    /// <summary>NULL trong DB hoặc khi người xem không được phép nhận số điện thoại.</summary>
    public string? SoDienThoai { get; init; }
}

/// <summary>Các trường cần hiển thị của mùa vụ và tên cây lấy từ quan hệ.</summary>
public sealed record GardenSeasonItem
{
    public int MuaVuID { get; init; }
    public int NhaKinhID { get; init; }
    public int CayTrongID { get; init; }
    public string TenCay { get; init; } = string.Empty;

    /// <summary>PostgreSQL date, NOT NULL.</summary>
    public DateOnly NgayBatDau { get; init; }

    /// <summary>PostgreSQL date, cho phép NULL.</summary>
    public DateOnly? NgayKetThuc { get; init; }

    /// <summary>Nhãn gốc của season_status; giữ nguyên cả nhãn chưa được nhận diện.</summary>
    public string TrangThai { get; init; } = string.Empty;
}

/// <summary>Các trường cần hiển thị của thiết bị thuộc nhà kính.</summary>
public sealed record GardenDeviceItem
{
    public int ThietBiID { get; init; }
    public int NhaKinhID { get; init; }
    public string TenThietBi { get; init; } = string.Empty;

    /// <summary>Nhãn gốc của device_type.</summary>
    public string LoaiThietBi { get; init; } = string.Empty;

    public string? ViTriLapDat { get; init; }
    public string MaArduino { get; init; } = string.Empty;

    /// <summary>Nhãn gốc của connection_status.</summary>
    public string TrangThaiKetNoi { get; init; } = string.Empty;
}

/// <summary>Công việc thuộc nhà kính; tên người giao/nhận lấy từ quan hệ. Thời điểm là UTC.</summary>
public sealed record GardenTaskItem
{
    public int CongViecID { get; init; }
    public int NhaKinhID { get; init; }
    public string TieuDe { get; init; } = string.Empty;
    public int NguoiTaoID { get; init; }
    public string TenNguoiTao { get; init; } = string.Empty;
    public int NguoiNhanID { get; init; }
    public string TenNguoiNhan { get; init; } = string.Empty;
    public DateTime NgayGiao { get; init; }
    public DateTime HanHoanThanh { get; init; }

    /// <summary>Nhãn gốc của trạng thái công việc.</summary>
    public string TrangThai { get; init; } = string.Empty;

    /// <summary>Nhãn gốc của trạng thái duyệt.</summary>
    public string TrangThaiDuyet { get; init; } = string.Empty;
}

/// <summary>Kết quả của một thao tác phân công kỹ thuật viên.</summary>
public enum AssignmentOutcomeKind
{
    Assigned = 1,
    Transferred,
    Unassigned,
    AlreadyAssigned,
    /// <summary>Chưa ghi gì; cần người dùng xác nhận chuyển nhà kính.</summary>
    RequiresConfirmation
}

/// <summary>PreviousGreenhouseId là nhà kính trước đó (nếu có); OpenTaskCount là số việc đang dở đã đo được.</summary>
public sealed record AssignmentOutcome(AssignmentOutcomeKind Kind, int? PreviousGreenhouseId, int OpenTaskCount);

/// <summary>Vai trò, trạng thái và nhà kính hiện tại của một tài khoản, đọc lại từ database.</summary>
public sealed record UserAssignmentInfo
{
    public int NguoiDungID { get; init; }
    public RoleEnum VaiTro { get; init; }
    public bool TrangThai { get; init; }
    public int? NhaKinhID { get; init; }
}