using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Garden.Models;

namespace SmartFarm.Data.Repositories;

/// <summary>
/// Dựng đoạn văn bản tóm tắt dữ liệu nhà kính để gửi kèm cho AI, phục vụ 5 chức năng:
/// nhà kính/môi trường, cây trồng/nhật ký, thiết bị/cảm biến, công việc/nhân sự, mùa vụ/thu hoạch/chi phí.
/// Phạm vi theo quyền: Kỹ thuật viên chỉ thấy nhà kính được phân công;
/// Admin thấy các nhà kính mình quản lý (tối đa 3 nhà kính gần nhất có dữ liệu).
/// Chỉ đọc; không đưa mật khẩu, email hay số điện thoại vào ngữ cảnh.
/// </summary>
public sealed class FarmContextRepository
{
    private const int MaxGreenhouses = 3;
    private const int MaxTasks = 10;
    private const int MaxAlerts = 8;
    private const int MaxLogs = 6;
    private const int MaxSeasons = 6;

    public async Task<string> BuildContextAsync(int actingUserId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);

        // Kiểm tra lại quyền và phân công từ database, không tin dữ liệu từ giao diện.
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(
            connection, transaction, actingUserId, Permission.UseAi, null, cancellationToken).ConfigureAwait(false);

        List<long> greenhouseIds = await GetGreenhouseIdsAsync(connection, transaction, actor, cancellationToken).ConfigureAwait(false);

        var sb = new StringBuilder();
        sb.AppendLine("Thời điểm lấy dữ liệu: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
        sb.AppendLine("Vai trò người hỏi: " + (actor.VaiTro == RoleEnum.Admin ? "Quản trị viên" : "Kỹ thuật viên"));

        if (greenhouseIds.Count == 0)
        {
            sb.AppendLine("Người hỏi chưa được gán nhà kính nào, hệ thống không có dữ liệu nhà kính để cung cấp.");
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return sb.ToString();
        }

        foreach (long id in greenhouseIds)
        {
            await AppendGreenhouseAsync(sb, connection, transaction, id, cancellationToken).ConfigureAwait(false);
        }

        await AppendPlantCatalogSummaryAsync(sb, connection, transaction, cancellationToken).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return sb.ToString();
    }

    private static async Task<List<long>> GetGreenhouseIdsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, UserAssignmentInfo actor, CancellationToken ct)
    {
        var ids = new List<long>();
        if (actor.VaiTro == RoleEnum.Technician)
        {
            if (actor.NhaKinhID.HasValue) ids.Add(actor.NhaKinhID.Value);
            return ids;
        }

        const string managed = @"
            SELECT ma_nha_kinh FROM public.nha_kinh
            WHERE ma_quan_tri_vien = @id
            ORDER BY ma_nha_kinh LIMIT @limit;";
        await using (var cmd = new NpgsqlCommand(managed, connection, transaction))
        {
            cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = (long)actor.NguoiDungID });
            cmd.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = MaxGreenhouses });
            await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false)) ids.Add(reader.GetInt64(0));
        }
        if (ids.Count > 0) return ids;

        const string any = "SELECT ma_nha_kinh FROM public.nha_kinh ORDER BY ma_nha_kinh LIMIT @limit;";
        await using (var cmd = new NpgsqlCommand(any, connection, transaction))
        {
            cmd.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = MaxGreenhouses });
            await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false)) ids.Add(reader.GetInt64(0));
        }
        return ids;
    }

    private static async Task AppendGreenhouseAsync(
        StringBuilder sb, NpgsqlConnection connection, NpgsqlTransaction transaction, long greenhouseId, CancellationToken ct)
    {
        const string headSql = @"
            SELECT g.ten_nha_kinh, g.vi_tri, m.ho_va_ten
            FROM public.nha_kinh AS g
            LEFT JOIN public.nguoi_dung AS m ON m.ma_nguoi_dung = g.ma_quan_tri_vien
            WHERE g.ma_nha_kinh = @gid;";
        string name = "?", location = "?", manager = "?";
        await using (var cmd = Cmd(headSql, connection, transaction, greenhouseId))
        await using (NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            if (!await r.ReadAsync(ct).ConfigureAwait(false)) return;
            name = Str(r, 0); location = Str(r, 1); manager = Str(r, 2);
        }
        sb.AppendLine();
        sb.AppendLine($"## Nhà kính #{greenhouseId}: {name} (vị trí: {location}; quản lý: {manager})");

        // 1 & 3. Cảm biến: số đo mới nhất + thống kê min/max/trung bình trong 24h gần nhất tính từ lần đo cuối
        const string sensorSql = @"
            SELECT d.ten_thiet_bi, cb.loai_cam_bien, cb.don_vi, cb.nguong_toi_thieu, cb.nguong_toi_da,
                   cb.trang_thai_hoat_dong, last.gia_tri, last.thoi_gian_ghi,
                   stat.min_val, stat.max_val, stat.avg_val, stat.sample_count
            FROM public.thiet_bi AS d
            JOIN public.cam_bien AS cb ON cb.ma_thiet_bi = d.ma_thiet_bi
            LEFT JOIN LATERAL (
                SELECT x.gia_tri, x.thoi_gian_ghi FROM public.du_lieu_cam_bien AS x
                WHERE x.ma_cam_bien = cb.ma_cam_bien
                ORDER BY x.thoi_gian_ghi DESC LIMIT 1) AS last ON TRUE
            LEFT JOIN LATERAL (
                SELECT MIN(x.gia_tri) AS min_val, MAX(x.gia_tri) AS max_val,
                       AVG(x.gia_tri) AS avg_val, COUNT(*) AS sample_count
                FROM public.du_lieu_cam_bien AS x
                WHERE x.ma_cam_bien = cb.ma_cam_bien
                  AND last.thoi_gian_ghi IS NOT NULL
                  AND x.thoi_gian_ghi >= last.thoi_gian_ghi - INTERVAL '24 hours') AS stat ON TRUE
            WHERE d.ma_nha_kinh = @gid
            ORDER BY cb.loai_cam_bien, cb.ma_cam_bien LIMIT 20;";
        sb.AppendLine("Cảm biến & Môi trường:");
        int count = 0;
        await using (var cmd = Cmd(sensorSql, connection, transaction, greenhouseId))
        await using (NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                count++;
                string value = r.IsDBNull(6)
                    ? "chưa có số đo"
                    : $"{Num(r, 6)} {Str(r, 2)} lúc {Time(r, 7)}";
                string trend = !r.IsDBNull(11) && r.GetInt64(11) > 0
                    ? $" | 24h gần nhất ({r.GetInt64(11)} mẫu): min {Num(r, 8)}, max {Num(r, 9)}, TB {Num(r, 10)} {Str(r, 2)}"
                    : "";
                string status = IsOutOfRange(r) ? " [NGOÀI NGƯỠNG]" : "";
                sb.AppendLine($"- {Str(r, 1)} ({Str(r, 0)}, {Str(r, 5)}): {value}; ngưỡng {Num(r, 3)}–{Num(r, 4)} {Str(r, 2)}{status}{trend}");
            }
        }
        if (count == 0) sb.AppendLine("- (chưa có cảm biến)");

        // 3. Thiết bị (kèm thời điểm kết nối cuối)
        const string deviceSql = @"
            SELECT ten_thiet_bi, loai_thiet_bi, trang_thai_ket_noi, dang_bat, che_do, lan_cuoi_ket_noi
            FROM public.thiet_bi WHERE ma_nha_kinh = @gid
            ORDER BY ten_thiet_bi LIMIT 15;";
        sb.AppendLine("Thiết bị:");
        count = 0;
        await using (var cmd = Cmd(deviceSql, connection, transaction, greenhouseId))
        await using (NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                count++;
                string on = !r.IsDBNull(3) && r.GetBoolean(3) ? "đang bật" : "đang tắt";
                string lastSeen = r.IsDBNull(5) ? "" : $", kết nối cuối {Time(r, 5)}";
                sb.AppendLine($"- {Str(r, 0)} ({Str(r, 1)}): {Str(r, 2)}, {on}, chế độ {Str(r, 4)}{lastSeen}");
            }
        }
        if (count == 0) sb.AppendLine("- (chưa có thiết bị)");

        // 3. Cảnh báo chưa xử lý
        const string alertSql = @"
            SELECT cb.loai_cam_bien, w.gia_tri_do_duoc, cb.don_vi, w.muc_do_nghiem_trong,
                   w.trang_thai_xu_ly, w.thoi_gian_tao
            FROM public.canh_bao AS w
            JOIN public.cam_bien AS cb ON cb.ma_cam_bien = w.ma_cam_bien
            JOIN public.thiet_bi AS d ON d.ma_thiet_bi = cb.ma_thiet_bi
            WHERE d.ma_nha_kinh = @gid AND w.thoi_gian_xu_ly IS NULL
            ORDER BY w.thoi_gian_tao DESC LIMIT @limit;";
        sb.AppendLine("Cảnh báo chưa xử lý:");
        count = 0;
        await using (var cmd = Cmd(alertSql, connection, transaction, greenhouseId))
        {
            cmd.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = MaxAlerts });
            await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                count++;
                sb.AppendLine($"- {Str(r, 0)}: đo được {Num(r, 1)} {Str(r, 2)} | mức {Str(r, 3)} | {Str(r, 4)} | lúc {Time(r, 5)}");
            }
        }
        if (count == 0) sb.AppendLine("- (không có)");

        // 5. Mùa vụ (đang diễn ra, kế hoạch và đã hoàn thành), kèm thu hoạch & chi phí
        const string seasonSql = @"
            SELECT s.ma_mua_vu, c.ten_cay_trong, s.trang_thai, s.ngay_bat_dau, s.ngay_ket_thuc, s.gia_ban_trung_binh,
                   COALESCE(h.tong_sl, 0) AS tong_thu_hoach, h.lan_thu_cuoi,
                   COALESCE(cp.tong_cp, 0) AS tong_chi_phi
            FROM public.mua_vu AS s
            JOIN public.cay_trong AS c ON c.ma_cay_trong = s.ma_cay_trong
            LEFT JOIN LATERAL (
                SELECT SUM(th.san_luong) AS tong_sl, MAX(th.ngay_thu_hoach) AS lan_thu_cuoi
                FROM public.thu_hoach AS th WHERE th.ma_mua_vu = s.ma_mua_vu) AS h ON TRUE
            LEFT JOIN LATERAL (
                SELECT SUM(x.so_tien) AS tong_cp
                FROM public.chi_phi AS x WHERE x.ma_mua_vu = s.ma_mua_vu) AS cp ON TRUE
            WHERE s.ma_nha_kinh = @gid
            ORDER BY (s.trang_thai = 'dang_dien_ra') DESC, s.ngay_bat_dau DESC
            LIMIT @limit;";
        sb.AppendLine("Mùa vụ, Thu hoạch & Chi phí:");
        count = 0;
        await using (var cmd = Cmd(seasonSql, connection, transaction, greenhouseId))
        {
            cmd.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = MaxSeasons });
            await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                count++;
                string price = r.IsDBNull(5) ? "—" : Num(r, 5) + " đ/kg";
                string harvest = $"{Num(r, 6)} kg" + (r.IsDBNull(7) ? "" : $" (gần nhất {Date(r, 7)})");
                string cost = $"{Num(r, 8)} đ";
                sb.AppendLine($"- Vụ #{r.GetInt64(0)} ({Str(r, 1)}) | {Str(r, 2)} | {Date(r, 3)} -> {Date(r, 4)} | giá bán TB: {price} | thu hoạch: {harvest} | chi phí: {cost}");
            }
        }
        if (count == 0) sb.AppendLine("- (chưa có mùa vụ)");

        // Chi tiết chi phí theo loại của các mùa vụ thuộc nhà kính này
        const string costBreakdownSql = @"
            SELECT cp.loai_chi_phi, COUNT(*), SUM(cp.so_tien)
            FROM public.chi_phi AS cp
            JOIN public.mua_vu AS s ON s.ma_mua_vu = cp.ma_mua_vu
            WHERE s.ma_nha_kinh = @gid
            GROUP BY cp.loai_chi_phi
            ORDER BY SUM(cp.so_tien) DESC;";
        var costParts = new List<string>();
        await using (var cmd = Cmd(costBreakdownSql, connection, transaction, greenhouseId))
        await using (NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                costParts.Add($"{Str(r, 0)}: {Num(r, 2)} đ ({r.GetInt64(1)} khoản)");
            }
        }
        if (costParts.Count > 0)
            sb.AppendLine("Cơ cấu chi phí nhà kính: " + string.Join("; ", costParts));

        // 2. Nhật ký sinh trưởng gần nhất
        const string logSql = @"
            SELECT nk.ngay_ghi, c.ten_cay_trong, LEFT(nk.noi_dung, 180)
            FROM public.nhat_ky_sinh_truong AS nk
            JOIN public.mua_vu AS s ON s.ma_mua_vu = nk.ma_mua_vu
            JOIN public.cay_trong AS c ON c.ma_cay_trong = s.ma_cay_trong
            WHERE s.ma_nha_kinh = @gid
            ORDER BY nk.ngay_ghi DESC, nk.ma_nhat_ky DESC LIMIT @limit;";
        sb.AppendLine("Nhật ký sinh trưởng gần đây:");
        count = 0;
        await using (var cmd = Cmd(logSql, connection, transaction, greenhouseId))
        {
            cmd.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = MaxLogs });
            await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                count++;
                sb.AppendLine($"- [{Date(r, 0)} - {Str(r, 1)}] {Str(r, 2)}");
            }
        }
        if (count == 0) sb.AppendLine("- (chưa có nhật ký)");

        // 4. Công việc chưa hoàn thành & Nhân sự kỹ thuật phụ trách
        const string taskSql = @"
            SELECT t.tieu_de, t.trang_thai, t.trang_thai_phe_duyet, t.han_hoan_thanh, u.ho_va_ten
            FROM public.cong_viec AS t
            LEFT JOIN public.nguoi_dung AS u ON u.ma_nguoi_dung = t.ma_nguoi_thuc_hien
            WHERE t.ma_nha_kinh = @gid AND t.trang_thai <> 'hoan_thanh'
            ORDER BY t.han_hoan_thanh LIMIT @limit;";
        sb.AppendLine("Công việc chưa hoàn thành:");
        count = 0;
        await using (var cmd = Cmd(taskSql, connection, transaction, greenhouseId))
        {
            cmd.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = MaxTasks });
            await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                count++;
                sb.AppendLine($"- {Str(r, 0)} | {Str(r, 1)} ({Str(r, 2)}) | hạn: {Date(r, 3)} | người thực hiện: {Str(r, 4)}");
            }
        }
        if (count == 0) sb.AppendLine("- (không có)");

        const string staffSql = @"
            SELECT u.ho_va_ten,
                   COUNT(t.ma_cong_viec) FILTER (WHERE t.trang_thai <> 'hoan_thanh') AS viec_chua_xong
            FROM public.nguoi_dung AS u
            LEFT JOIN public.cong_viec AS t ON t.ma_nguoi_thuc_hien = u.ma_nguoi_dung
            WHERE u.ma_nha_kinh = @gid AND u.vai_tro = 'ktv' AND u.trang_thai = 'hoat_dong'
            GROUP BY u.ma_nguoi_dung, u.ho_va_ten
            ORDER BY viec_chua_xong, u.ho_va_ten;";
        var staffParts = new List<string>();
        await using (var cmd = Cmd(staffSql, connection, transaction, greenhouseId))
        await using (NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            while (await r.ReadAsync(ct).ConfigureAwait(false))
            {
                staffParts.Add($"{Str(r, 0)} ({r.GetInt64(1)} việc đang mở)");
            }
        }
        sb.AppendLine("Kỹ thuật viên phụ trách: " + (staffParts.Count > 0 ? string.Join(", ", staffParts) : "(chưa phân công)"));
    }

    private static async Task AppendPlantCatalogSummaryAsync(
        StringBuilder sb, NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct)
    {
        const string sql = "SELECT ten_cay_trong FROM public.cay_trong ORDER BY ma_cay_trong LIMIT 30;";
        var plants = new List<string>();
        await using var cmd = new NpgsqlCommand(sql, connection, transaction);
        await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false)) plants.Add(Str(r, 0));
        if (plants.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Danh mục cây trồng trong hệ thống: " + string.Join(", ", plants));
        }
    }

    private static NpgsqlCommand Cmd(string sql, NpgsqlConnection connection, NpgsqlTransaction transaction, long greenhouseId)
    {
        var cmd = new NpgsqlCommand(sql, connection, transaction);
        cmd.Parameters.Add(new NpgsqlParameter("gid", NpgsqlDbType.Bigint) { Value = greenhouseId });
        return cmd;
    }

    private static bool IsOutOfRange(NpgsqlDataReader r)
    {
        if (r.IsDBNull(6) || r.IsDBNull(3) || r.IsDBNull(4)) return false;
        decimal v = r.GetDecimal(6);
        return v < r.GetDecimal(3) || v > r.GetDecimal(4);
    }

    private static string Str(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? "—" : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? "—";
    private static string Num(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? "—" : r.GetDecimal(i).ToString("0.##", CultureInfo.InvariantCulture);
    private static string Date(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? "—" : r.GetFieldValue<DateTime>(i).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    private static string Time(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? "—" : r.GetFieldValue<DateTime>(i).ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
}
