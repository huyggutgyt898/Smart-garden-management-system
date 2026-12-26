using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Core.Common;
using SmartFarm.Features.Planting.Models;

namespace SmartFarm.Data.Repositories;

public sealed class GrowthLogRepository
{
    public async Task<IReadOnlyList<GrowthLogSeasonOption>> GetSeasonsAsync(
        CancellationToken cancellationToken = default)
    {
        GreenhouseScope scope = AuthorizationService.GetGreenhouseScope();
        string where = scope.IsUnrestricted ? string.Empty : "WHERE mv.ma_nha_kinh = @greenhouseId";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            $"""
            SELECT mv.ma_mua_vu,
                   COALESCE(ct.ten_cay_trong, 'Chưa gán'),
                   COALESCE(nk.ten_nha_kinh, 'Chưa gán'),
                   COALESCE(mv.trang_thai::text, ''),
                   mv.ngay_bat_dau,
                   mv.ngay_ket_thuc
            FROM public.mua_vu mv
            LEFT JOIN public.cay_trong ct ON ct.ma_cay_trong = mv.ma_cay_trong
            LEFT JOIN public.nha_kinh nk ON nk.ma_nha_kinh = mv.ma_nha_kinh
            {where}
            ORDER BY (mv.trang_thai::text = 'dang_dien_ra') DESC, mv.ngay_bat_dau DESC, mv.ma_mua_vu DESC
            """,
            connection);
        if (!scope.IsUnrestricted)
            command.Parameters.AddWithValue("greenhouseId", scope.GreenhouseId ?? 0);

        var items = new List<GrowthLogSeasonOption>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            DateTime startDate = reader.GetFieldValue<DateOnly>(4).ToDateTime(TimeOnly.MinValue);
            DateTime? endDate = reader.IsDBNull(5)
                ? null
                : reader.GetFieldValue<DateOnly>(5).ToDateTime(TimeOnly.MinValue);
            items.Add(new GrowthLogSeasonOption(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                startDate,
                endDate));
        }

        return items;
    }

    public async Task<IReadOnlyList<GrowthLogRecord>> GetAllAsync(
        long? seasonId = null,
        string? keyword = null,
        CancellationToken cancellationToken = default)
    {
        GreenhouseScope scope = AuthorizationService.GetGreenhouseScope();

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT nk_st.ma_nhat_ky,
                   nk_st.ma_mua_vu,
                   COALESCE(ct.ten_cay_trong, 'Chưa gán'),
                   COALESCE(nha.ten_nha_kinh, 'Chưa gán'),
                   nk_st.ma_nguoi_ghi,
                   COALESCE(nd.ho_va_ten, 'Không rõ'),
                   nk_st.ngay_ghi,
                   nk_st.noi_dung,
                   nk_st.duong_dan_anh
            FROM public.nhat_ky_sinh_truong nk_st
            JOIN public.mua_vu mv ON mv.ma_mua_vu = nk_st.ma_mua_vu
            LEFT JOIN public.cay_trong ct ON ct.ma_cay_trong = mv.ma_cay_trong
            LEFT JOIN public.nha_kinh nha ON nha.ma_nha_kinh = mv.ma_nha_kinh
            LEFT JOIN public.nguoi_dung nd ON nd.ma_nguoi_dung = nk_st.ma_nguoi_ghi
            WHERE (@isUnrestricted OR mv.ma_nha_kinh = @greenhouseId)
              AND (@seasonId IS NULL OR nk_st.ma_mua_vu = @seasonId)
              AND (
                  @keyword IS NULL
                  OR nk_st.noi_dung ILIKE @keyword
                  OR COALESCE(nd.ho_va_ten, '') ILIKE @keyword
                  OR COALESCE(ct.ten_cay_trong, '') ILIKE @keyword
                  OR COALESCE(nha.ten_nha_kinh, '') ILIKE @keyword
              )
            ORDER BY nk_st.ngay_ghi DESC, nk_st.ma_nhat_ky DESC
            """,
            connection);
        command.Parameters.AddWithValue("isUnrestricted", scope.IsUnrestricted);
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Bigint)
        {
            Value = scope.GreenhouseId.HasValue ? scope.GreenhouseId.Value : DBNull.Value
        });
        command.Parameters.Add(new NpgsqlParameter("seasonId", NpgsqlDbType.Bigint)
        {
            Value = seasonId.HasValue ? seasonId.Value : DBNull.Value
        });
        command.Parameters.Add(new NpgsqlParameter("keyword", NpgsqlDbType.Text)
        {
            Value = string.IsNullOrWhiteSpace(keyword)
                ? DBNull.Value
                : "%" + keyword.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%"
        });

        var items = new List<GrowthLogRecord>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            DateTime ngayGhi = reader.GetFieldValue<DateOnly>(6).ToDateTime(TimeOnly.MinValue);
            items.Add(new GrowthLogRecord(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt64(4),
                reader.GetString(5),
                ngayGhi,
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }

        return items;
    }

    public async Task<long> CreateAsync(
        long seasonId,
        long authorId,
        DateTime recordDate,
        string content,
        string? imagePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Nội dung nhật ký không được để trống.", nameof(content));

        GreenhouseScope scope = AuthorizationService.GetGreenhouseScope();
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await EnsureDateAfterSeasonStartAsync(connection, seasonId, recordDate, scope, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO public.nhat_ky_sinh_truong
                (ma_mua_vu, ma_nguoi_ghi, ngay_ghi, noi_dung, duong_dan_anh)
            SELECT mv.ma_mua_vu, @authorId, @recordDate, @content, @imagePath
            FROM public.mua_vu mv
            WHERE mv.ma_mua_vu = @seasonId
              AND (@isUnrestricted OR mv.ma_nha_kinh = @greenhouseId)
            RETURNING ma_nhat_ky
            """,
            connection);
        command.Parameters.AddWithValue("seasonId", seasonId);
        command.Parameters.AddWithValue("authorId", authorId);
        command.Parameters.Add(new NpgsqlParameter("recordDate", NpgsqlDbType.Date)
        {
            Value = DateOnly.FromDateTime(recordDate.Date)
        });
        command.Parameters.AddWithValue("content", content.Trim());
        command.Parameters.Add(new NpgsqlParameter("imagePath", NpgsqlDbType.Text)
        {
            Value = string.IsNullOrWhiteSpace(imagePath) ? DBNull.Value : imagePath.Trim()
        });
        command.Parameters.AddWithValue("isUnrestricted", scope.IsUnrestricted);
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Bigint)
        {
            Value = scope.GreenhouseId.HasValue ? scope.GreenhouseId.Value : DBNull.Value
        });

        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (result is null)
            throw new InvalidOperationException("Mùa vụ được chọn không tồn tại hoặc nằm ngoài phạm vi nhà kính của bạn.");

        return Convert.ToInt64(result);
    }

    public async Task UpdateAsync(
        long logId,
        long seasonId,
        DateTime recordDate,
        string content,
        string? imagePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Nội dung nhật ký không được để trống.", nameof(content));

        GreenhouseScope scope = AuthorizationService.GetGreenhouseScope();
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await EnsureDateAfterSeasonStartAsync(connection, seasonId, recordDate, scope, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE public.nhat_ky_sinh_truong nk_st
            SET ma_mua_vu = @seasonId,
                ngay_ghi = @recordDate,
                noi_dung = @content,
                duong_dan_anh = @imagePath
            FROM public.mua_vu target_mv
            WHERE nk_st.ma_nhat_ky = @logId
              AND target_mv.ma_mua_vu = @seasonId
              AND (@isUnrestricted OR target_mv.ma_nha_kinh = @greenhouseId)
              AND EXISTS (
                  SELECT 1
                  FROM public.mua_vu current_mv
                  WHERE current_mv.ma_mua_vu = nk_st.ma_mua_vu
                    AND (@isUnrestricted OR current_mv.ma_nha_kinh = @greenhouseId)
              )
            """,
            connection);
        command.Parameters.AddWithValue("logId", logId);
        command.Parameters.AddWithValue("seasonId", seasonId);
        command.Parameters.Add(new NpgsqlParameter("recordDate", NpgsqlDbType.Date)
        {
            Value = DateOnly.FromDateTime(recordDate.Date)
        });
        command.Parameters.AddWithValue("content", content.Trim());
        command.Parameters.Add(new NpgsqlParameter("imagePath", NpgsqlDbType.Text)
        {
            Value = string.IsNullOrWhiteSpace(imagePath) ? DBNull.Value : imagePath.Trim()
        });
        command.Parameters.AddWithValue("isUnrestricted", scope.IsUnrestricted);
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Bigint)
        {
            Value = scope.GreenhouseId.HasValue ? scope.GreenhouseId.Value : DBNull.Value
        });

        int updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (updated != 1)
            throw new InvalidOperationException("Không thể cập nhật nhật ký này trong phạm vi nhà kính của bạn.");
    }

    private static async Task EnsureDateAfterSeasonStartAsync(
        NpgsqlConnection connection,
        long seasonId,
        DateTime recordDate,
        GreenhouseScope scope,
        CancellationToken cancellationToken)
    {
        await using var checkCommand = new NpgsqlCommand(
            """
            SELECT mv.ngay_bat_dau
            FROM public.mua_vu mv
            WHERE mv.ma_mua_vu = @seasonId
              AND (@isUnrestricted OR mv.ma_nha_kinh = @greenhouseId)
            """,
            connection);
        checkCommand.Parameters.AddWithValue("seasonId", seasonId);
        checkCommand.Parameters.AddWithValue("isUnrestricted", scope.IsUnrestricted);
        checkCommand.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Bigint)
        {
            Value = scope.GreenhouseId.HasValue ? scope.GreenhouseId.Value : DBNull.Value
        });

        object? scalar = await checkCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (scalar is null)
            throw new InvalidOperationException("Mùa vụ được chọn không tồn tại hoặc nằm ngoài phạm vi nhà kính của bạn.");

        DateOnly startDate = scalar is DateOnly d ? d : DateOnly.FromDateTime(Convert.ToDateTime(scalar));
        DateOnly chosenDate = DateOnly.FromDateTime(recordDate.Date);
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        if (chosenDate < startDate)
            throw new InvalidOperationException($"Ngày ghi phải từ ngày bắt đầu mùa vụ ({startDate:dd/MM/yyyy}) trở đi.");
        if (chosenDate > today)
            throw new InvalidOperationException($"Ngày ghi không được vượt quá hôm nay ({today:dd/MM/yyyy}).");
    }
}
