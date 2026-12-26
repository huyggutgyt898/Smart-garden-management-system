using System;

namespace SmartFarm.Features.Tasks.Models;

public class FarmTask
{
    public int MaCongViec { get; set; }
    public int? MaNhaKinh { get; set; }
    public string TenNhaKinh { get; set; } = string.Empty;
    public string TieuDe { get; set; } = string.Empty;
    public string? MoTa { get; set; }
    public int MaNguoiTao { get; set; }
    public string TenNguoiTao { get; set; } = string.Empty;
    public int? MaNguoiThucHien { get; set; }
    public string TenNguoiThucHien { get; set; } = string.Empty;
    public DateTime NgayGiao { get; set; } = DateTime.Now;
    public DateTime HanHoanThanh { get; set; } = DateTime.Now.AddDays(1);
    public string TrangThai { get; set; } = "moi_tao"; // moi_tao | dang_thuc_hien | hoan_thanh
    public string TrangThaiPheDuyet { get; set; } = "chua_duyet"; // chua_duyet | da_duyet | yeu_cau_bo_sung | tu_choi
    public string? TaiLieuDinhKem { get; set; }

    // Các thuộc tính bóc tách tự động từ dữ liệu hiện có (không cần thêm cột DB)
    public string LoaiCongViec { get; set; } = "giao_viec"; // giao_viec | de_xuat
    public string? LoaiBaoCao { get; set; } // ket_qua | su_co
    public string? KetQuaBaoCao { get; set; }
    public DateTime? ThoiGianNop { get; set; }
}

public record LookupItem(int Id, string Name, int? GreenhouseId = null);