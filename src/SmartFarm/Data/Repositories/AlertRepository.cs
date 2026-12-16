using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Features.IoT.Models;

namespace SmartFarm.Data.Repositories;

public sealed class AlertRepository
{
    public async Task<int> SyncThresholdAlertsAsync(
        long greenhouseId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO public.canh_bao
                (ma_canh_bao, ma_cam_bien, gia_tri_do_duoc, muc_do_nghiem_trong, thoi_gian_tao)
            SELECT
                nextval(pg_get_serial_sequence('public.canh_bao', 'ma_canh_bao')::regclass),
                cb.ma_cam_bien,
                dl.gia_tri,
                'nghiem_trong',
                NOW()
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
                    )
              )
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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
                ca.thoi_gian_tao
            FROM public.canh_bao ca
            JOIN public.cam_bien cb ON cb.ma_cam_bien = ca.ma_cam_bien
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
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
                reader.GetFieldValue<DateTimeOffset>(11)));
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
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE public.canh_bao ca
            SET ma_cam_bien = @sensorId,
                gia_tri_do_duoc = @measuredValue,
                muc_do_nghiem_trong = @severity,
                trang_thai_xu_ly = @status
            FROM public.cam_bien cb
            JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
            WHERE ca.ma_canh_bao = @alertId
              AND cb.ma_cam_bien = @sensorId
              AND tb.ma_nha_kinh = @greenhouseId
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);
        command.Parameters.AddWithValue("alertId", alertId);
        command.Parameters.AddWithValue("sensorId", sensorId);
        command.Parameters.AddWithValue("measuredValue", measuredValue);
        command.Parameters.AddWithValue("severity", severity);
        command.Parameters.AddWithValue("status", status);

        int updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (updated != 1)
            throw new InvalidOperationException("Không thể cập nhật cảnh báo này trong phạm vi nhà kính của bạn.");
    }
}
