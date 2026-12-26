using System;
using System.Collections.Generic;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Data;

namespace SmartFarm.Data.Repositories;

public sealed record CostReportRow(long MaChiPhi, long MaNhaKinh, string TenNhaKinh, long MaMuaVu,
    string LoaiChiPhi, decimal SoTien, DateTime NgayPhatSinh);

public sealed record CostSeasonChoice(long MaMuaVu, long MaNhaKinh, string TenNhaKinh);

public sealed record SeasonSummaryRow(long MaNhaKinh, string TenNhaKinh, long MaMuaVu,
    string TenCay, decimal TongSanLuong, decimal TongChiPhi, decimal? GiaBanTrungBinh,
    decimal? DoanhThuUocTinh, decimal? LoiNhuanUocTinh);

public sealed record HarvestRow(long MaThuHoach, long MaMuaVu, DateTime NgayThuHoach,
    decimal SanLuong, string? GhiChu);

public sealed class CostReportRepository
{
    public List<HarvestRow> GetHarvests(long seasonId)
    {
        var rows = new List<HarvestRow>();
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(@"
            SELECT ma_thu_hoach, ma_mua_vu, ngay_thu_hoach, san_luong, ghi_chu
            FROM public.thu_hoach
            WHERE ma_mua_vu = @season
            ORDER BY ngay_thu_hoach DESC, ma_thu_hoach DESC", conn);
        cmd.Parameters.AddWithValue("@season", seasonId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new HarvestRow(
                Convert.ToInt64(reader["ma_thu_hoach"]),
                Convert.ToInt64(reader["ma_mua_vu"]),
                ToDateTime(reader["ngay_thu_hoach"]),
                Convert.ToDecimal(reader["san_luong"]),
                reader["ghi_chu"] is DBNull ? null : reader["ghi_chu"].ToString()));
        }
        return rows;
    }

    public void InsertHarvest(long seasonId, DateTime date, decimal yield, string? note)
    {
        if (seasonId <= 0) throw new ArgumentException("Vui lòng chọn mùa vụ hợp lệ.");
        if (yield < 0) throw new ArgumentException("Sản lượng phải lớn hơn hoặc bằng 0.");
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.thu_hoach (ma_mua_vu, ngay_thu_hoach, san_luong, ghi_chu)
            VALUES (@season, @date, @yield, @note)", conn);
        cmd.Parameters.AddWithValue("@season", seasonId);
        cmd.Parameters.AddWithValue("@date", date.Date);
        cmd.Parameters.AddWithValue("@yield", yield);
        cmd.Parameters.AddWithValue("@note", (object?)note ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public void UpdateHarvest(long harvestId, long seasonId, DateTime date, decimal yield, string? note)
    {
        if (yield < 0) throw new ArgumentException("Sản lượng phải lớn hơn hoặc bằng 0.");
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(@"
            UPDATE public.thu_hoach
            SET ma_mua_vu = @season, ngay_thu_hoach = @date, san_luong = @yield, ghi_chu = @note
            WHERE ma_thu_hoach = @id", conn);
        cmd.Parameters.AddWithValue("@id", harvestId);
        cmd.Parameters.AddWithValue("@season", seasonId);
        cmd.Parameters.AddWithValue("@date", date.Date);
        cmd.Parameters.AddWithValue("@yield", yield);
        cmd.Parameters.AddWithValue("@note", (object?)note ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public void DeleteHarvest(long harvestId)
    {
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand("DELETE FROM public.thu_hoach WHERE ma_thu_hoach = @id", conn);
        cmd.Parameters.AddWithValue("@id", harvestId);
        cmd.ExecuteNonQuery();
    }

    public List<SeasonSummaryRow> GetSeasonSummaries()
    {
        var rows = new List<SeasonSummaryRow>();
        var scope = AuthorizationService.GetGreenhouseScope();
        string scopePredicate = scope.IsUnrestricted
            ? ""
            : "AND mv.ma_nha_kinh = @ma_nha_kinh";

        string query = $@"
            SELECT mv.ma_nha_kinh,
                   COALESCE(nk.ten_nha_kinh, 'Nhà kính #' || mv.ma_nha_kinh::text) AS ten_nha_kinh,
                   mv.ma_mua_vu,
                   COALESCE(ct.ten_cay_trong, 'Chưa gán') AS ten_cay,
                   COALESCE(h.tong_san_luong, 0) AS tong_san_luong,
                   COALESCE(cp.tong_chi_phi, 0) AS tong_chi_phi,
                   mv.gia_ban_trung_binh
            FROM public.mua_vu mv
            LEFT JOIN public.nha_kinh nk ON nk.ma_nha_kinh = mv.ma_nha_kinh
            LEFT JOIN public.cay_trong ct ON ct.ma_cay_trong = mv.ma_cay_trong
            LEFT JOIN (
                SELECT ma_mua_vu, SUM(san_luong) AS tong_san_luong
                FROM public.thu_hoach
                GROUP BY ma_mua_vu
            ) h ON h.ma_mua_vu = mv.ma_mua_vu
            LEFT JOIN (
                SELECT ma_mua_vu, SUM(so_tien) AS tong_chi_phi
                FROM public.chi_phi
                GROUP BY ma_mua_vu
            ) cp ON cp.ma_mua_vu = mv.ma_mua_vu
            WHERE 1 = 1 {scopePredicate}
            ORDER BY mv.ngay_bat_dau DESC, mv.ma_mua_vu DESC";

        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(query, conn);
        if (!scope.IsUnrestricted)
            cmd.Parameters.AddWithValue("@ma_nha_kinh", scope.GreenhouseId ?? 0);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            decimal yield = Convert.ToDecimal(reader["tong_san_luong"]);
            decimal cost = Convert.ToDecimal(reader["tong_chi_phi"]);
            decimal? averagePrice = reader["gia_ban_trung_binh"] is DBNull
                ? null
                : Convert.ToDecimal(reader["gia_ban_trung_binh"]);
            decimal? revenue = averagePrice.HasValue ? yield * averagePrice.Value : null;
            decimal? profit = revenue.HasValue ? revenue.Value - cost : null;

            rows.Add(new SeasonSummaryRow(
                Convert.ToInt64(reader["ma_nha_kinh"]),
                reader["ten_nha_kinh"].ToString() ?? "",
                Convert.ToInt64(reader["ma_mua_vu"]),
                reader["ten_cay"].ToString() ?? "",
                yield,
                cost,
                averagePrice,
                revenue,
                profit));
        }
        return rows;
    }

    public List<CostReportRow> GetCosts()
    {
        var rows = new List<CostReportRow>();
        var scope = AuthorizationService.GetGreenhouseScope();
        string scopePredicate = scope.IsUnrestricted
            ? ""
            : "AND mv.ma_nha_kinh = @ma_nha_kinh";

        string query = $@"
            SELECT cp.ma_chi_phi, mv.ma_nha_kinh, COALESCE(nk.ten_nha_kinh, 'Nhà kính #' || mv.ma_nha_kinh::text) AS ten_nha_kinh,
                   cp.ma_mua_vu, cp.loai_chi_phi, cp.so_tien, cp.ngay_phat_sinh
            FROM public.chi_phi cp
            JOIN public.mua_vu mv ON mv.ma_mua_vu = cp.ma_mua_vu
            LEFT JOIN public.nha_kinh nk ON nk.ma_nha_kinh = mv.ma_nha_kinh
            WHERE 1 = 1 {scopePredicate}
              AND (cp.ma_nha_kinh IS NULL OR cp.ma_nha_kinh = mv.ma_nha_kinh)
            ORDER BY cp.ngay_phat_sinh DESC, cp.ma_chi_phi DESC";

        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(query, conn);
        if (!scope.IsUnrestricted)
            cmd.Parameters.AddWithValue("@ma_nha_kinh", scope.GreenhouseId ?? 0);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new CostReportRow(
                Convert.ToInt64(reader["ma_chi_phi"]),
                Convert.ToInt64(reader["ma_nha_kinh"]),
                reader["ten_nha_kinh"].ToString() ?? "",
                Convert.ToInt64(reader["ma_mua_vu"]),
                reader["loai_chi_phi"].ToString() ?? "",
                Convert.ToDecimal(reader["so_tien"]),
                ToDateTime(reader["ngay_phat_sinh"])));
        }
        return rows;
    }

    public List<CostSeasonChoice> GetSeasonChoices()
    {
        var result = new List<CostSeasonChoice>();
        var scope = AuthorizationService.GetGreenhouseScope();
        string predicate = scope.IsUnrestricted ? "" : "WHERE mv.ma_nha_kinh = @ma_nha_kinh";
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand($@"
            SELECT mv.ma_mua_vu, mv.ma_nha_kinh, COALESCE(nk.ten_nha_kinh, 'Nhà kính #' || mv.ma_nha_kinh::text)
            FROM public.mua_vu mv
            LEFT JOIN public.nha_kinh nk ON nk.ma_nha_kinh = mv.ma_nha_kinh
            {predicate}
            ORDER BY mv.ngay_bat_dau DESC, mv.ma_mua_vu DESC", conn);
        if (!scope.IsUnrestricted)
            cmd.Parameters.AddWithValue("@ma_nha_kinh", scope.GreenhouseId ?? 0);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            result.Add(new CostSeasonChoice(Convert.ToInt64(reader[0]), Convert.ToInt64(reader[1]), reader[2].ToString() ?? ""));
        return result;
    }

    public void Insert(long seasonId, long greenhouseId, string costType, decimal amount, DateTime date)
    {
        ValidateCost(seasonId, greenhouseId, costType, amount);
        ValidateSeasonScope(seasonId, greenhouseId);
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.chi_phi (ma_mua_vu, loai_chi_phi, so_tien, ngay_phat_sinh, ma_nha_kinh)
            VALUES (@season, @type, @amount, @date, @greenhouse)", conn);
        cmd.Parameters.AddWithValue("@season", seasonId);
        cmd.Parameters.AddWithValue("@type", costType);
        cmd.Parameters.AddWithValue("@amount", amount);
        cmd.Parameters.AddWithValue("@date", date.Date);
        cmd.Parameters.AddWithValue("@greenhouse", greenhouseId);
        cmd.ExecuteNonQuery();
    }

    public void Update(long costId, long seasonId, long greenhouseId, string costType, decimal amount, DateTime date)
    {
        ValidateCost(seasonId, greenhouseId, costType, amount);
        ValidateSeasonScope(seasonId, greenhouseId);
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(@"
            UPDATE public.chi_phi
            SET ma_mua_vu = @season, loai_chi_phi = @type, so_tien = @amount,
                ngay_phat_sinh = @date, ma_nha_kinh = @greenhouse
            WHERE ma_chi_phi = @id", conn);
        cmd.Parameters.AddWithValue("@id", costId);
        cmd.Parameters.AddWithValue("@season", seasonId);
        cmd.Parameters.AddWithValue("@type", costType);
        cmd.Parameters.AddWithValue("@amount", amount);
        cmd.Parameters.AddWithValue("@date", date.Date);
        cmd.Parameters.AddWithValue("@greenhouse", greenhouseId);
        cmd.ExecuteNonQuery();
    }

    private static void ValidateCost(long seasonId, long greenhouseId, string costType, decimal amount)
    {
        if (seasonId <= 0 || greenhouseId <= 0) throw new ArgumentException("Vui lòng chọn mùa vụ hợp lệ.");
        if (amount < 0) throw new ArgumentException("Số tiền không được âm.");
        if (Array.IndexOf(CostTypes, costType) < 0) throw new ArgumentException("Loại chi phí không hợp lệ.");
    }

    private static void ValidateSeasonScope(long seasonId, long greenhouseId)
    {
        using var conn = DbConnection.CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(
            "SELECT ma_nha_kinh FROM public.mua_vu WHERE ma_mua_vu = @season", conn);
        cmd.Parameters.AddWithValue("@season", seasonId);
        object? value = cmd.ExecuteScalar();
        if (value is null || Convert.ToInt64(value) != greenhouseId)
            throw new ArgumentException("Mùa vụ không thuộc nhà kính đã chọn.");

        var scope = AuthorizationService.GetGreenhouseScope();
        if (!scope.IsUnrestricted && scope.GreenhouseId != greenhouseId)
            throw new UnauthorizedAccessException("Nhà kính không thuộc phạm vi quản lý của tài khoản.");
    }

    public static readonly string[] CostTypes =
    {
        "hat_giong", "phan_bon", "thuoc_bvtv", "dien_nuoc",
        "nhan_cong", "bao_tri_thiet_bi", "khac"
    };

    private static DateTime ToDateTime(object value) => value switch
    {
        DateTime dateTime => dateTime,
        DateOnly dateOnly => dateOnly.ToDateTime(TimeOnly.MinValue),
        _ => Convert.ToDateTime(value)
    };
}
