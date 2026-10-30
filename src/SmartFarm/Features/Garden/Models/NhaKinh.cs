using SmartFarm.Core.Models;

namespace SmartFarm.Features.Garden.Models;

/// <summary>
/// Dữ liệu của bảng public."NhaKinh".
/// Repository ánh xạ dữ liệu; model không truy cập database.
/// </summary>
public class NhaKinh : ModelBase
{
    /// <summary>
    /// Khóa chính kiểu integer, do database tự sinh.
    /// Dùng chung giá trị với Id của ModelBase, không lưu hai khóa riêng biệt.
    /// </summary>
    public int NhaKinhID
    {
        get => Id;
        init => Id = value;
    }

    /// <summary>Tên nhà kính: varchar, NOT NULL, UNIQUE.</summary>
    public string TenNhaKinh { get; init; } = string.Empty;

    /// <summary>Vị trí: varchar, cho phép NULL.</summary>
    public string? ViTri { get; init; }

    /// <summary>
    /// ID người quản lý: integer, cho phép NULL,
    /// tham chiếu NguoiDung.NguoiDungID. Tên người quản lý lấy từ quan hệ.
    /// </summary>
    public int? AdminID { get; init; }
}
