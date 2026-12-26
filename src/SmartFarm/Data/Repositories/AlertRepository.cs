using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Features.IoT.Models;

namespace SmartFarm.Data.Repositories;

public sealed record AlertReportRow(
    long Id,
    long SensorId,
    long? ProcessorId,
    string SensorType,
    string? Unit,
    decimal MeasuredValue,
    string Severity,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ProcessedAt,
    string ProcessorName,
    string ProcessorPhone,
    string DeviceName,
    string? DeviceLocation);

public sealed class AlertRepository
{
    public List<AlertReportRow> GetAlertReportRows()
    {
        var scope = AuthorizationService.GetGreenhouseScope();
        string scopePredicate = scope.IsUnrestricted ? "" : "AND tb.ma_nha_kinh = @greenhouseId";
        var rows = new List<AlertReportRow>();

        using NpgsqlConnection connection = DbConnection.CreateConnection();
        connection.Open();
        using var command = new NpgsqlCommand($"""
            SELECT
                ca.ma_canh_bao,
                ca.ma_cam_bien,
                ca.ma_nguoi_xu_ly,
                cb.loai_cam_bien,
                cb.don_vi,
                ca.gia_tri_do_duoc,
                COALESCE(ca.muc_do_nghiem_trong, 'trung_binh'),
                COALESCE(ca.trang_thai_xu_ly, 'chua_xu_ly'),
                ca.thoi_gian_tao,
                ca.thoi_gian_xu_ly,
                COALESCE(nd.ho_va_ten, ''),
                COALESCE(nd.so_dien_thoai, ''),
                COALESCE(tb.ten_thiet_bi, ''),
                COALESCE(tb.vi_tri_lap_dat, '')
            FROM public.canh_bao ca
            JOIN public.cam_bien cb ON cb.ma_cam_bien = ca.ma_cam_bien
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
            LEFT JOIN public.nguoi_dung nd ON nd.ma_nguoi_dung = ca.ma_nguoi_xu_ly
            WHERE 1 = 1 {scopePredicate}
            ORDER BY ca.thoi_gian_tao DESC, ca.ma_canh_bao DESC
            """, connection);
        if (!scope.IsUnrestricted)
            command.Parameters.AddWithValue("@greenhouseId", scope.GreenhouseId ?? 0);

        using NpgsqlDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new AlertReportRow(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.IsDBNull(2) ? null : reader.GetInt64(2),
                reader.IsDBNull(3) ? "" : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? 0m : reader.GetDecimal(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.GetFieldValue<DateTimeOffset>(8),
                reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9),
                reader.GetString(10),
                reader.GetString(11),
                reader.GetString(12),
                reader.GetString(13)));
        }
        return rows;
    }

    public async Task<int> SyncThresholdAlertsAsync(
        long greenhouseId,
        CancellationToken cancellationToken = default)
    {
        if (SmartFarm.Features.IoT.Services.IoTService.IsInConnectAlertGracePeriod)
            return 0;

        (IReadOnlyList<string> severities, IReadOnlyList<string> statuses) =
            await GetAllowedChoicesAsync(cancellationToken).ConfigureAwait(false);
        string status = PickDefaultStatus(statuses);

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var candidates = new List<(long SensorId, decimal Value, decimal? Min, decimal? Max)>();
        await using (var selectCommand = new NpgsqlCommand(
            """
            SELECT cb.ma_cam_bien, dl.gia_tri, cb.nguong_toi_thieu, cb.nguong_toi_da
            FROM public.cam_bien cb
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
            JOIN LATERAL (
                SELECT d.gia_tri
                FROM public.du_lieu_cam_bien d
                WHERE d.ma_cam_bien = cb.ma_cam_bien
                ORDER BY d.thoi_gian_ghi DESC
                LIMIT 1
            ) dl ON TRUE
            WHERE tb.ma_nha_kinh = @greenhouseId
              AND (
                  (cb.nguong_toi_thieu IS NOT NULL AND dl.gia_tri < cb.nguong_toi_thieu)
                  OR (cb.nguong_toi_da IS NOT NULL AND dl.gia_tri > cb.nguong_toi_da)
              )
              AND NOT EXISTS (
                  SELECT 1
                  FROM public.canh_bao ca
                  WHERE ca.ma_cam_bien = cb.ma_cam_bien
                    AND (
                        ca.trang_thai_xu_ly IS NULL
                        OR lower(btrim(ca.trang_thai_xu_ly)) NOT IN
                           ('da_xu_ly', 'đã xử lý', 'resolved', 'closed', 'hoan_thanh')
                        OR ca.thoi_gian_tao >= NOW() - INTERVAL '5 minutes'
                    )
              )
            """,
            connection))
        {
            selectCommand.Parameters.AddWithValue("greenhouseId", greenhouseId);
            await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                candidates.Add((
                    reader.GetInt64(0),
                    reader.GetDecimal(1),
                    reader.IsDBNull(2) ? null : reader.GetDecimal(2),
                    reader.IsDBNull(3) ? null : reader.GetDecimal(3)));
            }
        }

        int inserted = 0;
        foreach (var candidate in candidates)
        {
            string severity = EvaluateSeverity(candidate.Value, candidate.Min, candidate.Max, severities);
            await using var insertCommand = new NpgsqlCommand(
                """
                INSERT INTO public.canh_bao
                    (ma_canh_bao, ma_cam_bien, gia_tri_do_duoc, muc_do_nghiem_trong, trang_thai_xu_ly, thoi_gian_tao)
                VALUES (
                    nextval(pg_get_serial_sequence('public.canh_bao', 'ma_canh_bao')::regclass),
                    @sensorId,
                    @value,
                    @severity,
                    @status,
                    NOW()
                )
                """,
                connection);
            insertCommand.Parameters.AddWithValue("sensorId", candidate.SensorId);
            insertCommand.Parameters.AddWithValue("value", candidate.Value);
            insertCommand.Parameters.AddWithValue("severity", severity);
            insertCommand.Parameters.AddWithValue("status", status);
            inserted += await insertCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        return inserted;
    }

    internal static string EvaluateSeverity(
        decimal value,
        decimal? minimum,
        decimal? maximum,
        IReadOnlyList<string> allowed)
    {
        decimal ratio = 0m;
        if (minimum is decimal min && value < min)
        {
            decimal span = maximum is decimal max && max > min
                ? max - min
                : Math.Max(Math.Abs(min), 1m);
            ratio = (min - value) / span;
        }
        else if (maximum is decimal max && value > max)
        {
            decimal span = minimum is decimal lower && max > lower
                ? max - lower
                : Math.Max(Math.Abs(max), 1m);
            ratio = (value - max) / span;
        }

        string[] preferred = ratio switch
        {
            >= 0.40m => new[] { "khan_cap", "nghiem_trong", "critical", "nguy_hiem", "cao", "high", "trung_binh", "medium", "thap", "low" },
            >= 0.20m => new[] { "cao", "high", "nghiem_trong", "khan_cap", "critical", "trung_binh", "medium", "thap", "low" },
            >= 0.08m => new[] { "trung_binh", "medium", "canh_bao", "warning", "cao", "high", "thap", "low" },
            _ => new[] { "thap", "low", "trung_binh", "medium", "canh_bao", "warning", "cao", "high" }
        };

        return PickFirstMatch(allowed, preferred, "nghiem_trong");
    }

    internal static string PickDefaultSeverity(IReadOnlyList<string> allowed)
    {
        string[] preferred =
        {
            "khan_cap", "nghiem_trong", "critical", "nguy_hiem",
            "cao", "high", "trung_binh", "medium", "thap", "low"
        };
        return PickFirstMatch(allowed, preferred, "nghiem_trong");
    }

    internal static string PickDefaultStatus(IReadOnlyList<string> allowed)
    {
        string[] preferred =
        {
            "chua_xu_ly", "chưa xử lý", "pending", "open", "new", "moi"
        };
        return PickFirstMatch(allowed, preferred, "chua_xu_ly");
    }

    internal static int GetStatusRank(string? status) =>
        (status ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "da_xu_ly" or "đã xử lý" or "resolved" or "closed" or "hoan_thanh" => 2,
            "dang_xu_ly" or "đang xử lý" or "in_progress" => 1,
            _ => 0
        };

    private static string PickFirstMatch(IReadOnlyList<string> allowed, string[] preferred, string fallback)
    {
        foreach (string candidate in preferred)
        {
            string? match = allowed.FirstOrDefault(v =>
                string.Equals(v, candidate, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }
        return allowed.Count > 0 ? allowed[0] : fallback;
    }

    public async Task<(IReadOnlyList<string> Severities, IReadOnlyList<string> Statuses)> GetAllowedChoicesAsync(
        CancellationToken cancellationToken = default)
    {
        var severities = new List<string>();
        var statuses = new List<string>();

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT pg_get_constraintdef(c.oid)
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = 'public'
              AND t.relname = 'canh_bao'
              AND c.contype = 'c'
            """,
            connection);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string def = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            if (def.Contains("muc_do_nghiem_trong", StringComparison.OrdinalIgnoreCase))
            {
                ExtractQuotedValues(def, severities);
            }
            if (def.Contains("trang_thai_xu_ly", StringComparison.OrdinalIgnoreCase))
            {
                ExtractQuotedValues(def, statuses);
            }
        }

        if (severities.Count == 0)
            severities.AddRange(new[] { "nghiem_trong", "cao", "trung_binh", "thap" });
        if (statuses.Count == 0)
            statuses.AddRange(new[] { "chua_xu_ly", "dang_xu_ly", "da_xu_ly" });

        return (severities, statuses);
    }

    private static void ExtractQuotedValues(string constraintDef, List<string> target)
    {
        foreach (Match match in Regex.Matches(constraintDef, @"'([^']+)'"))
        {
            string val = match.Groups[1].Value;
            if (!target.Contains(val, StringComparer.OrdinalIgnoreCase))
                target.Add(val);
        }
    }

    public async Task<IReadOnlyList<AlertRecord>> GetAlertsAsync(
        long greenhouseId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT
                ca.ma_canh_bao,
                ca.ma_cam_bien,
                cb.loai_cam_bien,
                tb.ten_thiet_bi,
                tb.vi_tri_lap_dat,
                cb.don_vi,
                ca.gia_tri_do_duoc,
                cb.nguong_toi_thieu,
                cb.nguong_toi_da,
                COALESCE(ca.muc_do_nghiem_trong, 'trung_binh'),
                COALESCE(ca.trang_thai_xu_ly, 'chua_xu_ly'),
                ca.thoi_gian_tao,
                ca.ma_nguoi_xu_ly,
                ca.thoi_gian_xu_ly,
                COALESCE(nd.ho_va_ten, '')
            FROM public.canh_bao ca
            JOIN public.cam_bien cb ON cb.ma_cam_bien = ca.ma_cam_bien
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
            LEFT JOIN public.nguoi_dung nd ON nd.ma_nguoi_dung = ca.ma_nguoi_xu_ly
            WHERE tb.ma_nha_kinh = @greenhouseId
            ORDER BY ca.thoi_gian_tao DESC, ca.ma_canh_bao DESC
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);

        var items = new List<AlertRecord>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            items.Add(new AlertRecord(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? 0m : reader.GetDecimal(6),
                reader.IsDBNull(7) ? null : reader.GetDecimal(7),
                reader.IsDBNull(8) ? null : reader.GetDecimal(8),
                reader.IsDBNull(9) ? "trung_binh" : reader.GetString(9),
                reader.IsDBNull(10) ? "chua_xu_ly" : reader.GetString(10),
                reader.GetFieldValue<DateTimeOffset>(11),
                reader.IsDBNull(12) ? null : reader.GetInt64(12),
                reader.IsDBNull(13) ? null : reader.GetFieldValue<DateTimeOffset>(13),
                reader.IsDBNull(14) ? null : reader.GetString(14)));
        }

        return items;
    }

    public async Task<IReadOnlyList<AlertSensorOption>> GetSensorsAsync(
        long greenhouseId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT
                cb.ma_cam_bien,
                cb.loai_cam_bien,
                tb.ten_thiet_bi,
                tb.vi_tri_lap_dat,
                cb.don_vi,
                cb.nguong_toi_thieu,
                cb.nguong_toi_da,
                dl.gia_tri
            FROM public.cam_bien cb
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
            LEFT JOIN LATERAL (
                SELECT d.gia_tri
                FROM public.du_lieu_cam_bien d
                WHERE d.ma_cam_bien = cb.ma_cam_bien
                ORDER BY d.thoi_gian_ghi DESC
                LIMIT 1
            ) dl ON TRUE
            WHERE tb.ma_nha_kinh = @greenhouseId
            ORDER BY cb.loai_cam_bien, cb.ma_cam_bien
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);

        var items = new List<AlertSensorOption>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            items.Add(new AlertSensorOption(
                reader.GetInt64(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetDecimal(5),
                reader.IsDBNull(6) ? null : reader.GetDecimal(6),
                reader.IsDBNull(7) ? null : reader.GetDecimal(7)));
        }

        return items;
    }

    public async Task<long> CreateAlertAsync(
        long greenhouseId,
        long sensorId,
        decimal measuredValue,
        string severity,
        string status,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO public.canh_bao
                (ma_canh_bao, ma_cam_bien, gia_tri_do_duoc, muc_do_nghiem_trong, thoi_gian_tao, trang_thai_xu_ly)
            SELECT
                nextval(pg_get_serial_sequence('public.canh_bao', 'ma_canh_bao')::regclass),
                cb.ma_cam_bien,
                @measuredValue,
                @severity,
                NOW(),
                @status
            FROM public.cam_bien cb
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
            WHERE cb.ma_cam_bien = @sensorId
              AND tb.ma_nha_kinh = @greenhouseId
            RETURNING ma_canh_bao
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);
        command.Parameters.AddWithValue("sensorId", sensorId);
        command.Parameters.AddWithValue("measuredValue", measuredValue);
        command.Parameters.AddWithValue("severity", severity);
        command.Parameters.AddWithValue("status", status);

        object? insertedId = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (insertedId is null)
            throw new InvalidOperationException("Cảm biến được chọn không thuộc nhà kính của bạn.");

        return Convert.ToInt64(insertedId);
    }

    public async Task UpdateAlertAsync(
        long greenhouseId,
        long alertId,
        long sensorId,
        decimal measuredValue,
        string severity,
        string status,
        long processorId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        string? currentStatus;
        await using (var checkCommand = new NpgsqlCommand(
            """
            SELECT COALESCE(ca.trang_thai_xu_ly, 'chua_xu_ly')
            FROM public.canh_bao ca
            JOIN public.cam_bien cb ON cb.ma_cam_bien = ca.ma_cam_bien
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
            WHERE ca.ma_canh_bao = @alertId
              AND tb.ma_nha_kinh = @greenhouseId
            FOR UPDATE OF ca
            """,
            connection,
            transaction))
        {
            checkCommand.Parameters.AddWithValue("alertId", alertId);
            checkCommand.Parameters.AddWithValue("greenhouseId", greenhouseId);
            currentStatus = await checkCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
        }

        if (currentStatus is null)
            throw new InvalidOperationException("Không tìm thấy cảnh báo này trong phạm vi nhà kính của bạn.");

        int currentRank = GetStatusRank(currentStatus);
        if (currentRank >= 2)
            throw new InvalidOperationException("Cảnh báo đã xử lý không thể chỉnh sửa.");

        int nextRank = GetStatusRank(status);
        if (nextRank < currentRank)
            throw new InvalidOperationException("Không thể đảo ngược trạng thái xử lý cảnh báo.");

        await using var command = new NpgsqlCommand(
            """
            UPDATE public.canh_bao ca
            SET muc_do_nghiem_trong = @severity,
                trang_thai_xu_ly = @status,
                ma_nguoi_xu_ly = CASE WHEN @nextRank = 0 THEN NULL ELSE @processorId END,
                thoi_gian_xu_ly = CASE
                    WHEN @nextRank = 0 THEN NULL
                    ELSE GREATEST(ca.thoi_gian_tao, NOW())
                END
            WHERE ca.ma_canh_bao = @alertId
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("alertId", alertId);
        command.Parameters.AddWithValue("severity", severity);
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue("nextRank", nextRank);
        command.Parameters.AddWithValue("processorId", processorId);

        int updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (updated != 1)
            throw new InvalidOperationException("Không thể cập nhật cảnh báo này trong phạm vi nhà kính của bạn.");

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }
}
