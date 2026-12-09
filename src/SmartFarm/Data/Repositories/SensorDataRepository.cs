namespace SmartFarm.Data.Repositories;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Features.IoT.Models;

public sealed class SensorDataRepository
{
    public async Task<IReadOnlyList<SensorData>> GetSensorDataAsync(
        long greenhouseId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT COALESCE(cb.ma_cam_bien, 0),
                   COALESCE(tb.ma_thiet_bi, 0),
                   tb.ten_thiet_bi,
                   tb.loai_thiet_bi,
                   COALESCE(
                       (SELECT tb_sensor.vi_tri_lap_dat
                        FROM public.thiet_bi tb_sensor
                        WHERE tb_sensor.ma_nha_kinh = nk.ma_nha_kinh
                          AND tb_sensor.loai_thiet_bi = 'cam_bien'
                          AND (
                              (cb.loai_cam_bien = 'do_am_dat'
                               AND tb_sensor.ten_thiet_bi ILIKE '%độ ẩm đất%')
                              OR (cb.loai_cam_bien IN ('nhiet_do', 'do_am_khong_khi')
                                  AND tb_sensor.ten_thiet_bi ILIKE '%nhiệt độ%')
                              OR (cb.loai_cam_bien IN ('cuong_do_anh_sang', 'anh_sang')
                                  AND tb_sensor.ten_thiet_bi ILIKE '%ánh sáng%')
                          )
                        ORDER BY tb_sensor.ma_thiet_bi
                        LIMIT 1),
                       tb.vi_tri_lap_dat
                   ),
                   nk.ten_nha_kinh,
                   nk.vi_tri,
                   cb.loai_cam_bien,
                   cb.don_vi,
                   cb.nguong_toi_thieu,
                   cb.nguong_toi_da,
                   cb.trang_thai_hoat_dong,
                   tb.trang_thai_ket_noi,
                   CASE
                       WHEN cb.ma_cam_bien IS NOT NULL
                           THEN COALESCE(cb.trang_thai_hoat_dong = 'binh_thuong', FALSE)
                       ELSE COALESCE(tb.dang_bat, FALSE)
                   END,
                   dl.gia_tri,
                   dl.thoi_gian_ghi
            FROM public.nha_kinh nk
            LEFT JOIN public.thiet_bi tb ON tb.ma_nha_kinh = nk.ma_nha_kinh
            LEFT JOIN public.cam_bien cb ON cb.ma_thiet_bi = tb.ma_thiet_bi
            LEFT JOIN LATERAL (
                SELECT gia_tri, thoi_gian_ghi
                FROM public.du_lieu_cam_bien
                WHERE ma_cam_bien = cb.ma_cam_bien
                ORDER BY thoi_gian_ghi DESC
                LIMIT 1
            ) dl ON true
            WHERE nk.ma_nha_kinh = @greenhouseId
            ORDER BY tb.ma_thiet_bi, cb.ma_cam_bien
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var items = new List<SensorData>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            items.Add(new SensorData(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetDecimal(9),
                reader.IsDBNull(10) ? null : reader.GetDecimal(10),
                !reader.IsDBNull(11) && IsSensorActive(reader.GetString(11)),
                !reader.IsDBNull(12) && IsDeviceConnected(reader.GetString(12)),
                !reader.IsDBNull(13) && reader.GetBoolean(13),
                reader.IsDBNull(14) ? null : reader.GetDecimal(14),
                reader.IsDBNull(15) ? null : reader.GetDateTime(15)));
        }
        return items;
    }

    public async Task InsertReadingAsync(
        long sensorId,
        decimal value,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO public.du_lieu_cam_bien (ma_cam_bien, gia_tri, thoi_gian_ghi)
            SELECT cb.ma_cam_bien, @value, NOW()
            FROM public.cam_bien cb
            WHERE cb.ma_cam_bien = @sensorId
              AND cb.trang_thai_hoat_dong = 'binh_thuong'
            """,
            connection);
        command.Parameters.AddWithValue("sensorId", sensorId);
        command.Parameters.AddWithValue("value", value);
        int inserted = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (inserted != 1)
            throw new InvalidOperationException(
                $"Không lưu được dữ liệu cảm biến {sensorId}; cảm biến không tồn tại hoặc đang tạm dừng.");
    }

    public async Task UpdateSensorThresholdAsync(
        long greenhouseId,
        long sensorId,
        decimal minimum,
        decimal maximum,
        CancellationToken cancellationToken = default)
    {
        if (minimum > maximum)
            throw new ArgumentOutOfRangeException(nameof(minimum), "Ngưỡng dưới phải nhỏ hơn hoặc bằng ngưỡng trên.");

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE public.cam_bien cb
            SET nguong_toi_thieu = @minimum,
                nguong_toi_da = @maximum
            FROM public.thiet_bi tb
            WHERE cb.ma_thiet_bi = tb.ma_thiet_bi
              AND cb.ma_cam_bien = @sensorId
              AND tb.ma_nha_kinh = @greenhouseId
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);
        command.Parameters.AddWithValue("sensorId", sensorId);
        command.Parameters.AddWithValue("minimum", minimum);
        command.Parameters.AddWithValue("maximum", maximum);

        int updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (updated != 1)
            throw new InvalidOperationException(
                $"Không tìm thấy cảm biến {sensorId} trong nhà kính {greenhouseId}; ngưỡng chưa được lưu.");
    }

    public async Task UpdateSensorPowerStatusAsync(
        long greenhouseId,
        long[] sensorIds,
        bool isOn,
        CancellationToken cancellationToken = default)
    {
        if (sensorIds.Length == 0)
            throw new ArgumentException("Cần ít nhất một cảm biến để cập nhật trạng thái.", nameof(sensorIds));

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE public.cam_bien cb
            SET trang_thai_hoat_dong = @status
            FROM public.thiet_bi tb
            WHERE cb.ma_thiet_bi = tb.ma_thiet_bi
              AND tb.ma_nha_kinh = @greenhouseId
              AND cb.ma_cam_bien = ANY(@sensorIds)
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);
        command.Parameters.AddWithValue("sensorIds", sensorIds);
        command.Parameters.AddWithValue("status", isOn ? "binh_thuong" : "tam_dung");

        int updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (updated != sensorIds.Length)
            throw new InvalidOperationException(
                $"Chỉ cập nhật được {updated} trên {sensorIds.Length} cảm biến thuộc nhà kính {greenhouseId}.");
    }

    public async Task UpdateDevicePowerStatusAsync(
        long greenhouseId,
        long[] deviceIds,
        bool isOn,
        CancellationToken cancellationToken = default)
    {
        if (deviceIds.Length == 0)
            throw new ArgumentException("Cần ít nhất một thiết bị để cập nhật trạng thái.", nameof(deviceIds));

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE public.thiet_bi
            SET dang_bat = @isOn
            WHERE ma_nha_kinh = @greenhouseId
              AND ma_thiet_bi = ANY(@deviceIds)
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);
        command.Parameters.AddWithValue("deviceIds", deviceIds);
        command.Parameters.AddWithValue("isOn", isOn);

        int updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (updated != deviceIds.Length)
            throw new InvalidOperationException(
                $"Chỉ cập nhật được {updated} trên {deviceIds.Length} thiết bị thuộc nhà kính {greenhouseId}.");
    }

    public async Task UpdateDeviceStatusAsync(
        long greenhouseId,
        long deviceId,
        bool isOn,
        bool isConnected,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE public.thiet_bi
            SET dang_bat = @isOn,
                trang_thai_ket_noi = @status,
                lan_cuoi_ket_noi = NOW()
            WHERE ma_nha_kinh = @greenhouseId
              AND ma_thiet_bi = @deviceId
            """,
            connection);
        command.Parameters.AddWithValue("greenhouseId", greenhouseId);
        command.Parameters.AddWithValue("deviceId", deviceId);
        command.Parameters.AddWithValue("isOn", isOn);
        command.Parameters.AddWithValue("status", isConnected ? "truc_tuyen" : "ngoai_tuyen");
        int updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (updated != 1)
            throw new InvalidOperationException(
                $"Không tìm thấy thiết bị {deviceId} trong nhà kính {greenhouseId}.");
    }

    private static bool IsSensorActive(string status) =>
        string.Equals(status, "binh_thuong", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "hoat_dong", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "active", StringComparison.OrdinalIgnoreCase);

    private static bool IsDeviceConnected(string status) =>
        string.Equals(status, "truc_tuyen", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "ket_noi", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "online", StringComparison.OrdinalIgnoreCase);
}
