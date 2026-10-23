namespace SmartFarm.Core.Models;

/// <summary>
/// Lớp nền TÙY CHỌN cho các model có khóa chính kiểu int (hầu hết bảng trong database:
/// NhaKinh, CayTrong, MuaVu, ThietBi, CongViec, ...).
/// KHÔNG kế thừa nếu bảng có khóa khác kiểu (ví dụ DuLieuCamBien dùng bigint).
///
/// Cố ý KHÔNG có CreatedAt/UpdatedAt: database không có cột chung này. Chỉ một vài bảng có cột
/// thời gian riêng với ý nghĩa khác nhau (NgayGiao, ThoiGianPhatSinh, ThoiGianTao...), nên model
/// nào cần thì tự khai báo thuộc tính đó. Thêm vào đây chỉ khiến hầu hết model có trường luôn null.
///
/// Model chỉ chứa dữ liệu: không viết SQL, không viết logic nghiệp vụ ở đây.
/// </summary>
public abstract class ModelBase
{
    /// <summary>
    /// Khóa chính. Repository tự ánh xạ cột khóa của từng bảng (ví dụ "CongViecID") vào đây.
    /// 0 nghĩa là chưa được lưu vào database (cột identity do database tự sinh).
    /// </summary>
    public int Id { get; init; }

    /// <summary>True khi bản ghi chưa có trong database (Id = 0).</summary>
    public bool IsNew => Id == 0;
}