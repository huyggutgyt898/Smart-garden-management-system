using System;

namespace SmartFarm.Features.Planting.Models;

public sealed record GrowthLogRecord(
    long MaNhatKy,
    long MaMuaVu,
    string TenCayTrong,
    string TenNhaKinh,
    long MaNguoiGhi,
    string TenNguoiGhi,
    DateTime NgayGhi,
    string NoiDung,
    string? DuongDanAnh)
{
    public string TenMuaVu => $"#{MaMuaVu} · {TenCayTrong}";
}

public sealed record GrowthLogSeasonOption(
    long MaMuaVu,
    string TenCayTrong,
    string TenNhaKinh,
    string TrangThai,
    DateTime NgayBatDau,
    DateTime? NgayKetThuc)
{
    public bool IsActive => string.Equals(TrangThai, "dang_dien_ra", StringComparison.OrdinalIgnoreCase);

    public string DisplayName => IsActive
        ? $"#{MaMuaVu} · {TenCayTrong} ({TenNhaKinh}) — Đang diễn ra"
        : $"#{MaMuaVu} · {TenCayTrong} ({TenNhaKinh})";

    public override string ToString() => DisplayName;
}
