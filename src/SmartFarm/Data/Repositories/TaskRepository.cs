using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Features.Tasks.Models;

namespace SmartFarm.Data.Repositories;

public class TaskRepository
{
    public const string ReportSeparator = "\n--- BÁO CÁO ";

    public async Task<List<FarmTask>> GetTasksAsync()
    {
        var list = new List<FarmTask>();
        var scope = AuthorizationService.GetGreenhouseScope();
        int currentUserId = AppSession.CurrentUserId ?? 0;

        const string sql = @"
            SELECT cv.ma_cong_viec,
                   cv.ma_nha_kinh,
                   COALESCE(nk.ten_nha_kinh, 'Nhà kính #' || cv.ma_nha_kinh::text, 'Chung') AS ten_nha_kinh,
                   cv.tieu_de,
                   cv.mo_ta,
                   cv.ma_nguoi_tao,
                   COALESCE(ut.ho_va_ten, 'Admin') AS ten_nguoi_tao,
                   cv.ma_nguoi_thuc_hien,
                   COALESCE(uth.ho_va_ten, 'Chưa phân công') AS ten_nguoi_thuc_hien,
                   cv.ngay_giao,
                   cv.han_hoan_thanh,
                   cv.trang_thai,
                   cv.trang_thai_phe_duyet,
                   cv.tai_lieu_dinh_kem
            FROM public.cong_viec cv
            LEFT JOIN public.nha_kinh nk ON cv.ma_nha_kinh = nk.ma_nha_kinh
            LEFT JOIN public.nguoi_dung ut ON cv.ma_nguoi_tao = ut.ma_nguoi_dung
            LEFT JOIN public.nguoi_dung uth ON cv.ma_nguoi_thuc_hien = uth.ma_nguoi_dung
            WHERE (@isAdmin = TRUE
                   OR cv.ma_nguoi_thuc_hien = @userId
                   OR cv.ma_nguoi_tao = @userId
                   OR cv.ma_nha_kinh = @ghId)
            ORDER BY cv.ma_cong_viec DESC;";

        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("isAdmin", scope.IsUnrestricted);
        cmd.Parameters.AddWithValue("userId", currentUserId);
        cmd.Parameters.AddWithValue("ghId", (object?)scope.GreenhouseId ?? DBNull.Value);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            string tieuDe = r.GetString(3);
            string rawMoTa = r.IsDBNull(4) ? "" : r.GetString(4);
            int maNguoiTao = r.GetInt32(5);
            int? maNguoiThucHien = r.IsDBNull(7) ? null : r.GetInt32(7);

            // Bóc tách mô tả gốc và phần báo cáo kết quả / sự cố (nếu KTV đã nộp)
            string baseDesc = rawMoTa;
            string? reportType = null;
            string? reportContent = null;
            DateTime? reportTime = null;

            int sepIdx = rawMoTa.IndexOf(ReportSeparator, StringComparison.Ordinal);
            if (sepIdx >= 0)
            {
                baseDesc = rawMoTa[..sepIdx].Trim();
                string reportBlock = rawMoTa[(sepIdx + ReportSeparator.Length)..];
                reportType = reportBlock.StartsWith("SỰ CỐ", StringComparison.OrdinalIgnoreCase) ? "su_co" : "ket_qua";

                var lines = reportBlock.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length > 0)
                {
                    int openP = lines[0].IndexOf('(');
                    int closeP = lines[0].IndexOf(')');
                    if (openP >= 0 && closeP > openP &&
                        DateTime.TryParseExact(lines[0][(openP + 1)..closeP], "dd/MM/yyyy HH:mm",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    {
                        reportTime = dt;
                    }
                }
                foreach (var line in lines)
                {
                    if (line.StartsWith("Nội dung: "))
                        reportContent = line["Nội dung: ".Length..].Trim();
                }
                reportContent ??= reportBlock.Trim();
            }

            bool isProposal = (maNguoiThucHien.HasValue && maNguoiTao == maNguoiThucHien.Value)
                              || tieuDe.StartsWith("[Đề xuất]", StringComparison.OrdinalIgnoreCase);

            list.Add(new FarmTask
            {
                MaCongViec = r.GetInt32(0),
                MaNhaKinh = r.IsDBNull(1) ? null : r.GetInt32(1),
                TenNhaKinh = r.GetString(2),
                TieuDe = tieuDe,
                MoTa = baseDesc,
                MaNguoiTao = maNguoiTao,
                TenNguoiTao = r.GetString(6),
                MaNguoiThucHien = maNguoiThucHien,
                TenNguoiThucHien = r.GetString(8),
                NgayGiao = r.GetDateTime(9),
                HanHoanThanh = r.GetDateTime(10),
                TrangThai = r.GetString(11),
                TrangThaiPheDuyet = r.GetString(12),
                TaiLieuDinhKem = r.IsDBNull(13) ? null : r.GetString(13),
                LoaiCongViec = isProposal ? "de_xuat" : "giao_viec",
                LoaiBaoCao = reportType,
                KetQuaBaoCao = reportContent,
                ThoiGianNop = reportTime
            });
        }
        return list;
    }

    public async Task CreateTaskAsync(FarmTask task)
    {
        const string sql = @"
            INSERT INTO public.cong_viec
                (ma_nha_kinh, tieu_de, mo_ta, ma_nguoi_tao, ma_nguoi_thuc_hien,
                 ngay_giao, han_hoan_thanh, trang_thai, trang_thai_phe_duyet, tai_lieu_dinh_kem)
            VALUES
                (@maNhaKinh, @tieuDe, @moTa, @nguoiTao, @nguoiThucHien,
                 CURRENT_DATE, @hanHoanThanh, @trangThai, @trangThaiDuyet, @taiLieu);";

        string titleToSave = task.LoaiCongViec == "de_xuat" && !task.TieuDe.StartsWith("[Đề xuất]")
            ? "[Đề xuất] " + task.TieuDe
            : task.TieuDe;

        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("maNhaKinh", (object?)task.MaNhaKinh ?? DBNull.Value);
        cmd.Parameters.AddWithValue("tieuDe", titleToSave);
        cmd.Parameters.AddWithValue("moTa", (object?)task.MoTa ?? DBNull.Value);
        cmd.Parameters.AddWithValue("nguoiTao", task.MaNguoiTao);
        cmd.Parameters.AddWithValue("nguoiThucHien", (object?)task.MaNguoiThucHien ?? DBNull.Value);
        cmd.Parameters.AddWithValue("hanHoanThanh", task.HanHoanThanh.Date);
        cmd.Parameters.AddWithValue("trangThai", task.TrangThai);
        cmd.Parameters.AddWithValue("trangThaiDuyet", task.TrangThaiPheDuyet);
        cmd.Parameters.AddWithValue("taiLieu", (object?)task.TaiLieuDinhKem ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpdateTaskAsync(FarmTask task)
    {
        // Bảo toàn nội dung báo cáo của KTV (nếu đã nộp) khi Admin sửa thông tin công việc
        string fullDesc = task.MoTa ?? "";
        if (!string.IsNullOrWhiteSpace(task.KetQuaBaoCao))
        {
            string header = task.LoaiBaoCao == "su_co" ? "SỰ CỐ" : "KẾT QUẢ";
            string timeStr = (task.ThoiGianNop ?? DateTime.Now).ToString("dd/MM/yyyy HH:mm");
            fullDesc += $"{ReportSeparator}{header} ({timeStr}) ---\nNội dung: {task.KetQuaBaoCao}";
        }

        const string sql = @"
            UPDATE public.cong_viec
            SET ma_nha_kinh = @maNhaKinh,
                tieu_de = @tieuDe,
                mo_ta = @moTa,
                ma_nguoi_thuc_hien = @nguoiThucHien,
                han_hoan_thanh = @hanHoanThanh,
                trang_thai = @trangThai
            WHERE ma_cong_viec = @id;";

        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", task.MaCongViec);
        cmd.Parameters.AddWithValue("maNhaKinh", (object?)task.MaNhaKinh ?? DBNull.Value);
        cmd.Parameters.AddWithValue("tieuDe", task.TieuDe);
        cmd.Parameters.AddWithValue("moTa", string.IsNullOrWhiteSpace(fullDesc) ? DBNull.Value : fullDesc);
        cmd.Parameters.AddWithValue("nguoiThucHien", (object?)task.MaNguoiThucHien ?? DBNull.Value);
        cmd.Parameters.AddWithValue("hanHoanThanh", task.HanHoanThanh.Date);
        cmd.Parameters.AddWithValue("trangThai", task.TrangThai);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task DeleteTaskAsync(int taskId)
    {
        const string sql = "DELETE FROM public.cong_viec WHERE ma_cong_viec = @id;";
        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", taskId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpdateStatusAsync(int taskId, string trangThai)
    {
        const string sql = "UPDATE public.cong_viec SET trang_thai = @st WHERE ma_cong_viec = @id;";
        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", taskId);
        cmd.Parameters.AddWithValue("st", trangThai);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task SubmitReportAsync(FarmTask task, string loaiBaoCao, string noiDung, string? tepDinhKem)
    {
        string header = loaiBaoCao == "su_co" ? "SỰ CỐ" : "KẾT QUẢ";
        string timeStr = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        string reportBlock = $"{ReportSeparator}{header} ({timeStr}) ---\nNội dung: {noiDung}";
        string updatedMoTa = (task.MoTa ?? "") + reportBlock;

        const string sql = @"
            UPDATE public.cong_viec
            SET mo_ta = @moTa,
                tai_lieu_dinh_kem = COALESCE(@tep, tai_lieu_dinh_kem),
                trang_thai = CASE WHEN @loai = 'ket_qua' THEN 'hoan_thanh' ELSE trang_thai END,
                trang_thai_phe_duyet = 'chua_duyet'
            WHERE ma_cong_viec = @id;";

        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", task.MaCongViec);
        cmd.Parameters.AddWithValue("moTa", updatedMoTa);
        cmd.Parameters.AddWithValue("tep", (object?)tepDinhKem ?? DBNull.Value);
        cmd.Parameters.AddWithValue("loai", loaiBaoCao);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ApproveAsync(int taskId, string trangThaiPheDuyet, string? trangThaiMoi)
    {
        const string sql = @"
            UPDATE public.cong_viec
            SET trang_thai_phe_duyet = @duyet,
                trang_thai = COALESCE(@stMoi, trang_thai)
            WHERE ma_cong_viec = @id;";

        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", taskId);
        cmd.Parameters.AddWithValue("duyet", trangThaiPheDuyet);
        cmd.Parameters.AddWithValue("stMoi", (object?)trangThaiMoi ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<LookupItem>> GetTechniciansAsync()
    {
        var list = new List<LookupItem>();
        const string sql = @"
            SELECT ma_nguoi_dung, ho_va_ten || ' (' || ten_dang_nhap || ')'
            FROM public.nguoi_dung
            WHERE vai_tro = 'ktv' AND trang_thai = 'hoat_dong'
            ORDER BY ho_va_ten;";

        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(new LookupItem(r.GetInt32(0), r.GetString(1)));
        return list;
    }

    public async Task<List<LookupItem>> GetGreenhousesAsync()
    {
        var list = new List<LookupItem>();
        const string sql = "SELECT ma_nha_kinh, ten_nha_kinh FROM public.nha_kinh ORDER BY ma_nha_kinh;";
        await using var conn = await DbConnection.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(new LookupItem(r.GetInt32(0), r.GetString(1)));
        return list;
    }
}