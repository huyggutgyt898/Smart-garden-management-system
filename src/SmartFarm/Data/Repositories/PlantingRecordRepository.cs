using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Data;
using SmartFarm.Features.Planting.Models;

namespace SmartFarm.Data.Repositories;

public class PlantingRecordRepository
{
    private NpgsqlConnection CreateConnection()
    {
        return DbConnection.CreateConnection();
    }

    public static string MapStatusToDisplay(string? dbStatus)
    {
        return (dbStatus?.Trim()) switch
        {
            "ke_hoach" => "Kế hoạch",
            "dang_dien_ra" => "Đang diễn ra",
            "da_hoan_thanh" => "Đã hoàn thành",
            "huy_bo" => "Hủy bỏ",
            _ => dbStatus ?? "dang_dien_ra"
        };
    }

    public static string MapDisplayToStatus(string displayStatus)
    {
        return displayStatus.Trim() switch
        {
            "Kế hoạch" => "ke_hoach",
            "Đang diễn ra" => "dang_dien_ra",
            "Đã hoàn thành" => "da_hoan_thanh",
            "Hủy bỏ" => "huy_bo",
            "ke_hoach" => "ke_hoach",
            "dang_dien_ra" => "dang_dien_ra",
            "da_hoan_thanh" => "da_hoan_thanh",
            "huy_bo" => "huy_bo",
            _ => displayStatus.Trim()
        };
    }

    public List<PlantingRecord> GetAll()
    {
        var list = new List<PlantingRecord>();
        var scope = AuthorizationService.GetGreenhouseScope();
        string scopePredicate = scope.IsUnrestricted ? "" : "WHERE mv.ma_nha_kinh = @ma_nha_kinh";
        string query = $@"
            SELECT mv.ma_mua_vu, mv.ma_nha_kinh, COALESCE(nk.ten_nha_kinh, 'Chưa gán') AS ten_nha_kinh,
                   mv.ma_cay_trong, COALESCE(ct.ten_cay_trong, 'Chưa gán') AS ten_cay,
                   mv.ngay_bat_dau, mv.ngay_ket_thuc, mv.ly_do_ket_thuc,
                   mv.gia_ban_trung_binh, mv.trang_thai
            FROM public.mua_vu mv
            LEFT JOIN public.nha_kinh nk ON nk.ma_nha_kinh = mv.ma_nha_kinh
            LEFT JOIN public.cay_trong ct ON ct.ma_cay_trong = mv.ma_cay_trong
            {scopePredicate}
            ORDER BY mv.ngay_bat_dau DESC, mv.ma_mua_vu DESC";

        using var conn = CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(query, conn);
        if (!scope.IsUnrestricted)
            cmd.Parameters.AddWithValue("@ma_nha_kinh", scope.GreenhouseId ?? 0);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new PlantingRecord
            {
                MuaVuID = Convert.ToInt32(reader["ma_mua_vu"]),
                NhaKinhID = Convert.ToInt32(reader["ma_nha_kinh"]),
                TenNhaKinh = reader["ten_nha_kinh"].ToString() ?? "Chưa gán",
                CayTrongID = Convert.ToInt32(reader["ma_cay_trong"]),
                TenCay = reader["ten_cay"].ToString() ?? "Chưa gán",
                NgayBatDau = ToDateTime(reader["ngay_bat_dau"]),
                NgayKetThuc = reader["ngay_ket_thuc"] is DBNull ? null : ToDateTime(reader["ngay_ket_thuc"]),
                LyDoKetThuc = reader["ly_do_ket_thuc"] is DBNull ? null : reader["ly_do_ket_thuc"].ToString(),
                GiaBanTrungBinh = reader["gia_ban_trung_binh"] is DBNull ? null : Convert.ToDecimal(reader["gia_ban_trung_binh"]),
                TrangThai = MapStatusToDisplay(reader["trang_thai"].ToString())
            });
        }
        return list;
    }

    private static DateTime ToDateTime(object value)
    {
        return value switch
        {
            DateTime dateTime => dateTime,
            DateOnly dateOnly => dateOnly.ToDateTime(TimeOnly.MinValue),
            _ => Convert.ToDateTime(value)
        };
    }

    public bool Insert(PlantingRecord record)
    {
        ValidateRecord(record);
        if (!string.Equals(MapDisplayToStatus(record.TrangThai), "ke_hoach", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Mùa vụ mới chỉ được tạo ở trạng thái Kế hoạch.");

        var scope = AuthorizationService.GetGreenhouseScope();
        if (!scope.IsUnrestricted && record.NhaKinhID != scope.GreenhouseId)
            throw new UnauthorizedAccessException("Nhà kính không thuộc phạm vi quản lý của tài khoản.");

        EnsureOnlyActiveSeason(record.NhaKinhID, null, record.TrangThai);

        const string query = @"
            INSERT INTO public.mua_vu
                (ma_nha_kinh, ma_cay_trong, ngay_bat_dau, ngay_ket_thuc, ly_do_ket_thuc, gia_ban_trung_binh, trang_thai)
            VALUES
                (@ma_nha_kinh, @ma_cay_trong, @ngay_bat_dau, @ngay_ket_thuc, @ly_do_ket_thuc, @gia_ban_trung_binh, @trang_thai)";

        using var conn = CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(query, conn);
        cmd.Parameters.AddWithValue("@ma_nha_kinh", record.NhaKinhID);
        cmd.Parameters.AddWithValue("@ma_cay_trong", record.CayTrongID);
        cmd.Parameters.AddWithValue("@ngay_bat_dau", record.NgayBatDau);
        cmd.Parameters.AddWithValue("@ngay_ket_thuc", (object?)record.NgayKetThuc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ly_do_ket_thuc", (object?)record.LyDoKetThuc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@gia_ban_trung_binh", (object?)record.GiaBanTrungBinh ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@trang_thai", MapDisplayToStatus(record.TrangThai));
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool Update(PlantingRecord record)
    {
        ValidateRecord(record);
        var scope = AuthorizationService.GetGreenhouseScope();
        if (!scope.IsUnrestricted && record.NhaKinhID != scope.GreenhouseId)
            throw new UnauthorizedAccessException("Nhà kính không thuộc phạm vi quản lý của tài khoản.");
        const string query = @"
            UPDATE public.mua_vu
            SET ma_nha_kinh = @ma_nha_kinh,
                ma_cay_trong = @ma_cay_trong,
                ngay_bat_dau = @ngay_bat_dau,
                ngay_ket_thuc = @ngay_ket_thuc,
                ly_do_ket_thuc = @ly_do_ket_thuc,
                gia_ban_trung_binh = @gia_ban_trung_binh,
                trang_thai = @trang_thai
            WHERE ma_mua_vu = @ma_mua_vu";

        using var conn = CreateConnection();
        conn.Open();
        string? currentStatus;
        using (var statusCommand = new NpgsqlCommand(
            @"SELECT trang_thai, ma_nha_kinh, ma_cay_trong, ngay_bat_dau,
                     ngay_ket_thuc, gia_ban_trung_binh
              FROM public.mua_vu WHERE ma_mua_vu = @ma_mua_vu", conn))
        {
            statusCommand.Parameters.AddWithValue("@ma_mua_vu", record.MuaVuID);
            using var reader = statusCommand.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("Không tìm thấy mùa vụ cần cập nhật.");

            currentStatus = reader["trang_thai"]?.ToString();
            if (string.Equals(currentStatus, "huy_bo", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Mùa vụ đã hủy bỏ không thể cập nhật.");

            if (string.Equals(currentStatus, "da_hoan_thanh", StringComparison.OrdinalIgnoreCase))
            {
                decimal? currentPrice = reader["gia_ban_trung_binh"] is DBNull
                    ? null
                    : Convert.ToDecimal(reader["gia_ban_trung_binh"]);
                DateTime? currentEnd = reader["ngay_ket_thuc"] is DBNull
                    ? null
                    : ToDateTime(reader["ngay_ket_thuc"]);
                bool unchanged = Convert.ToInt32(reader["ma_nha_kinh"]) == record.NhaKinhID &&
                                 Convert.ToInt32(reader["ma_cay_trong"]) == record.CayTrongID &&
                                 ToDateTime(reader["ngay_bat_dau"]).Date == record.NgayBatDau.Date &&
                                 (!currentEnd.HasValue && !record.NgayKetThuc.HasValue ||
                                  currentEnd.HasValue && record.NgayKetThuc.HasValue &&
                                  currentEnd.Value.Date == record.NgayKetThuc.Value.Date) &&
                                 currentPrice == record.GiaBanTrungBinh;

                if (!unchanged)
                    throw new InvalidOperationException(
                        "Mùa vụ đã hoàn thành chỉ được sửa lý do kết thúc.");
            }
        }

        string requestedStatus = MapDisplayToStatus(record.TrangThai);
        ValidateStatusTransition(currentStatus, requestedStatus);
        EnsureOnlyActiveSeason(record.NhaKinhID, record.MuaVuID, record.TrangThai);
        using var cmd = new NpgsqlCommand(query, conn);
        cmd.Parameters.AddWithValue("@ma_mua_vu", record.MuaVuID);
        cmd.Parameters.AddWithValue("@ma_nha_kinh", record.NhaKinhID);
        cmd.Parameters.AddWithValue("@ma_cay_trong", record.CayTrongID);
        cmd.Parameters.AddWithValue("@ngay_bat_dau", record.NgayBatDau);
        cmd.Parameters.AddWithValue("@ngay_ket_thuc", (object?)record.NgayKetThuc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ly_do_ket_thuc", (object?)record.LyDoKetThuc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@gia_ban_trung_binh", (object?)record.GiaBanTrungBinh ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@trang_thai", MapDisplayToStatus(record.TrangThai));
        return cmd.ExecuteNonQuery() > 0;
    }

    private static void ValidateStatusTransition(string? currentStatus, string requestedStatus)
    {
        if (string.IsNullOrWhiteSpace(currentStatus))
            throw new InvalidOperationException("Không tìm thấy mùa vụ cần cập nhật.");

        bool isAllowed = (currentStatus, requestedStatus) switch
        {
            ("ke_hoach", "ke_hoach") => true,
            ("ke_hoach", "dang_dien_ra") => true,
            ("dang_dien_ra", "dang_dien_ra") => true,
            ("dang_dien_ra", "da_hoan_thanh") => true,
            ("da_hoan_thanh", "da_hoan_thanh") => true,
            _ => false
        };

        if (!isAllowed)
            throw new InvalidOperationException(
                "Trạng thái mùa vụ chỉ được thay đổi một bước: Kế hoạch → Đang diễn ra → Đã hoàn thành.");
    }

    private void EnsureOnlyActiveSeason(int greenhouseId, int? excludedSeasonId, string requestedStatus)
    {
        if (!string.Equals(MapDisplayToStatus(requestedStatus), "dang_dien_ra", StringComparison.OrdinalIgnoreCase))
            return;

        bool hasActiveSeason = GetAll().Any(season =>
            season.NhaKinhID == greenhouseId &&
            (!excludedSeasonId.HasValue || season.MuaVuID != excludedSeasonId.Value) &&
            string.Equals(MapDisplayToStatus(season.TrangThai), "dang_dien_ra", StringComparison.OrdinalIgnoreCase));

        if (hasActiveSeason)
        {
            throw new InvalidOperationException(
                "Nhà kính này hiện đã có một mùa vụ đang diễn ra. " +
                "Mỗi nhà kính chỉ được có một mùa vụ đang diễn ra tại một thời điểm.");
        }
    }

    private void ValidateRecord(PlantingRecord record)
    {
        string status = MapDisplayToStatus(record.TrangThai);
        if (record.NhaKinhID <= 0) throw new ArgumentException("Vui lòng chọn nhà kính.");
        if (record.CayTrongID <= 0) throw new ArgumentException("Vui lòng chọn cây trồng.");
        if (record.NgayKetThuc.HasValue && record.NgayKetThuc.Value.Date < record.NgayBatDau.Date)
            throw new ArgumentException("Ngày kết thúc không thể nhỏ hơn ngày bắt đầu.");
        if (record.GiaBanTrungBinh.HasValue && record.GiaBanTrungBinh.Value < 0)
            throw new ArgumentException("Giá bán trung bình phải lớn hơn hoặc bằng 0.");
        if (status == "da_hoan_thanh" && string.IsNullOrWhiteSpace(record.LyDoKetThuc))
            throw new ArgumentException("Mùa vụ kết thúc bắt buộc phải nhập lý do kết thúc.");
        if (status is not ("ke_hoach" or "dang_dien_ra" or "da_hoan_thanh" or "huy_bo"))
            throw new ArgumentException("Trạng thái mùa vụ không hợp lệ.");
    }

    public DataTable GetGardensLookup()
    {
        var dt = new DataTable();
        var scope = AuthorizationService.GetGreenhouseScope();
        using var conn = CreateConnection();
        string sql = scope.IsUnrestricted
            ? "SELECT ma_nha_kinh AS \"NhaKinhID\", ten_nha_kinh AS \"TenNhaKinh\" FROM public.nha_kinh ORDER BY ten_nha_kinh"
            : "SELECT ma_nha_kinh AS \"NhaKinhID\", ten_nha_kinh AS \"TenNhaKinh\" FROM public.nha_kinh WHERE ma_nha_kinh = @ma_nha_kinh";
        using var da = new NpgsqlDataAdapter(sql, conn);
        if (!scope.IsUnrestricted)
            da.SelectCommand!.Parameters.AddWithValue("@ma_nha_kinh", scope.GreenhouseId ?? 0);
        da.Fill(dt);
        return dt;
    }

    public DataTable GetPlantsLookup()
    {
        var dt = new DataTable();
        using var conn = CreateConnection();
        using var da = new NpgsqlDataAdapter(
            "SELECT ma_cay_trong AS \"CayTrongID\", ten_cay_trong AS \"TenCay\" FROM public.cay_trong ORDER BY ten_cay_trong",
            conn);
        da.Fill(dt);
        return dt;
    }
}
