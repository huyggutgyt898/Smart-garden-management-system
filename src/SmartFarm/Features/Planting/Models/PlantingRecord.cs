using System;

namespace SmartFarm.Features.Planting.Models;

public class PlantingRecord
{
    public int MuaVuID { get; set; }
    public int NhaKinhID { get; set; }
    public string TenNhaKinh { get; set; } = string.Empty;
    public int CayTrongID { get; set; }
    public string TenCay { get; set; } = string.Empty;
    public DateTime NgayBatDau { get; set; }
    public DateTime? NgayKetThuc { get; set; }
    public string? LyDoKetThuc { get; set; }
    public decimal? GiaBanTrungBinh { get; set; }
    public string TrangThai { get; set; } = string.Empty;
    public string? DonViSanLuong { get; set; }
}