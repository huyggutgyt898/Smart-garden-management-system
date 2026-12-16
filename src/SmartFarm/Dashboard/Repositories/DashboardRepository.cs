using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Dashboard.Models;
using SmartFarm.Data;
using SmartFarm.Features.Auth.Models;

namespace SmartFarm.Dashboard.Repositories;

public sealed class DashboardRepository
{
    private const string GreenhouseQuery = """
        WITH scoped_greenhouses AS (
            SELECT nk.ma_nha_kinh, nk.ten_nha_kinh, nk.vi_tri
            FROM public.nha_kinh nk
            WHERE /*SCOPE_PREDICATE*/
        ),
        active_seasons AS (
            SELECT DISTINCT ON (mv.ma_nha_kinh)
                mv.ma_mua_vu,
                mv.ma_nha_kinh,
                mv.ma_cay_trong,
                mv.ngay_bat_dau,
                mv.ngay_ket_thuc,
                mv.gia_ban_trung_binh
            FROM public.mua_vu mv
            JOIN scoped_greenhouses sg ON sg.ma_nha_kinh = mv.ma_nha_kinh
            WHERE mv.trang_thai = 'dang_dien_ra'
            ORDER BY mv.ma_nha_kinh, mv.ngay_bat_dau DESC, mv.ma_mua_vu DESC
        )
        SELECT
            sg.ma_nha_kinh,
            sg.ten_nha_kinh,
            sg.vi_tri,
            mv.ma_mua_vu,
            mv.ngay_bat_dau,
            mv.ngay_ket_thuc,
            ct.ten_cay_trong,
            CASE
                WHEN mv.ma_mua_vu IS NULL OR mv.gia_ban_trung_binh IS NULL THEN NULL
                ELSE COALESCE(
                    (SELECT SUM(th.san_luong)
                     FROM public.thu_hoach th
                     WHERE th.ma_mua_vu = mv.ma_mua_vu),
                    0
                ) * mv.gia_ban_trung_binh
            END AS doanh_thu_uoc_tinh,
            cb.ma_cam_bien,
            cb.loai_cam_bien,
            cb.don_vi,
            cb.nguong_toi_thieu,
            cb.nguong_toi_da,
            cb.trang_thai_hoat_dong,
            tb.trang_thai_ket_noi,
            dl.gia_tri,
            dl.thoi_gian_ghi
        FROM scoped_greenhouses sg
        LEFT JOIN active_seasons mv ON mv.ma_nha_kinh = sg.ma_nha_kinh
        LEFT JOIN public.cay_trong ct ON ct.ma_cay_trong = mv.ma_cay_trong
        LEFT JOIN public.thiet_bi tb ON tb.ma_nha_kinh = sg.ma_nha_kinh
        LEFT JOIN public.cam_bien cb ON cb.ma_thiet_bi = tb.ma_thiet_bi
        LEFT JOIN LATERAL (
            SELECT d.gia_tri, d.thoi_gian_ghi
            FROM public.du_lieu_cam_bien d
            WHERE d.ma_cam_bien = cb.ma_cam_bien
            ORDER BY d.thoi_gian_ghi DESC
            LIMIT 1
        ) dl ON TRUE
        ORDER BY sg.ma_nha_kinh, cb.loai_cam_bien, dl.thoi_gian_ghi DESC NULLS LAST, cb.ma_cam_bien
        """;

    private const string SensorTrendQuery = """
        WITH selected_sensors AS (
            SELECT unnest(@sensorIds) AS sensor_id
        ),
        hourly_periods AS (
            SELECT @cutoff + bucket.bucket_number * INTERVAL '1 hour' AS period_start
            FROM generate_series(0, 23) AS bucket(bucket_number)
        )
        SELECT
            selected_sensors.sensor_id,
            hourly_periods.period_start,
            reading.gia_tri
        FROM selected_sensors
        CROSS JOIN hourly_periods
        LEFT JOIN LATERAL (
            SELECT d.gia_tri
            FROM public.du_lieu_cam_bien d
            WHERE d.ma_cam_bien = selected_sensors.sensor_id
              AND d.thoi_gian_ghi >= hourly_periods.period_start
              AND d.thoi_gian_ghi < hourly_periods.period_start + INTERVAL '1 hour'
              AND d.thoi_gian_ghi >= @cutoff
              AND d.thoi_gian_ghi < @now
            ORDER BY d.thoi_gian_ghi DESC
            LIMIT 1
        ) reading ON TRUE
        ORDER BY selected_sensors.sensor_id, hourly_periods.period_start
        """;

    private const string AlertsQuery = """
        SELECT
            ca.ma_canh_bao,
            tb.ma_nha_kinh,
            cb.loai_cam_bien,
            cb.don_vi,
            ca.gia_tri_do_duoc,
            ca.muc_do_nghiem_trong,
            cb.nguong_toi_thieu,
            cb.nguong_toi_da,
            ca.thoi_gian_tao,
            tb.ten_thiet_bi,
            tb.vi_tri_lap_dat
        FROM public.canh_bao ca
        JOIN public.cam_bien cb ON cb.ma_cam_bien = ca.ma_cam_bien
        JOIN public.thiet_bi tb ON tb.ma_thiet_bi = cb.ma_thiet_bi
        WHERE tb.ma_nha_kinh = ANY(@greenhouseIds)
          AND (
              ca.trang_thai_xu_ly IS NULL
              OR lower(btrim(ca.trang_thai_xu_ly)) NOT IN ('da_xu_ly', 'đã xử lý', 'resolved', 'closed', 'hoan_thanh')
          )
        ORDER BY ca.thoi_gian_tao DESC, ca.ma_canh_bao DESC
        """;

    private const string TechnicianWorkQuery = """
        WITH ranked_work AS (
            SELECT
                cv.ma_nha_kinh,
                cv.ma_cong_viec,
                cv.tieu_de,
                nd.ho_va_ten,
                cv.ngay_giao,
                cv.han_hoan_thanh,
                cv.trang_thai,
                ROW_NUMBER() OVER (
                    PARTITION BY cv.ma_nha_kinh
                    ORDER BY
                        CASE
                            WHEN lower(btrim(cv.trang_thai)) = 'dang_thuc_hien' THEN 0
                            WHEN cv.ngay_giao <= CURRENT_DATE
                                 AND (cv.han_hoan_thanh IS NULL OR cv.han_hoan_thanh >= CURRENT_DATE) THEN 1
                            ELSE 2
                        END,
                        CASE WHEN cv.ngay_giao >= CURRENT_DATE THEN cv.ngay_giao END ASC NULLS LAST,
                        cv.han_hoan_thanh ASC NULLS LAST,
                        cv.ma_cong_viec DESC
                ) AS work_rank
            FROM public.cong_viec cv
            JOIN public.nguoi_dung nd
              ON nd.ma_nguoi_dung = cv.ma_nguoi_thuc_hien
             AND nd.ma_nha_kinh = cv.ma_nha_kinh
             AND nd.vai_tro = 'ktv'
             AND nd.trang_thai = 'hoat_dong'
            WHERE cv.ma_nha_kinh = ANY(@greenhouseIds)
              AND lower(btrim(cv.trang_thai)) NOT IN ('hoan_thanh', 'da_huy', 'huy', 'completed', 'cancelled')
              AND (
                  lower(btrim(cv.trang_thai)) = 'dang_thuc_hien'
                  OR COALESCE(cv.han_hoan_thanh, cv.ngay_giao) >= CURRENT_DATE
              )
        )
        SELECT ma_nha_kinh, ma_cong_viec, tieu_de, ho_va_ten, ngay_giao, han_hoan_thanh, trang_thai
        FROM ranked_work
        WHERE work_rank <= 3
        ORDER BY ma_nha_kinh, work_rank
        """;

    public async Task<IReadOnlyList<GreenhouseOverview>> GetOverviewAsync(
        User user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        var (scopePredicate, scopeId) = GetScope(user);
        var builders = new Dictionary<long, GreenhouseBuilder>();

        await using var connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using (var command = new NpgsqlCommand(
            GreenhouseQuery.Replace("/*SCOPE_PREDICATE*/", scopePredicate, StringComparison.Ordinal),
            connection))
        {
            command.Parameters.Add(new NpgsqlParameter("scopeId", NpgsqlDbType.Bigint) { Value = scopeId });

            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var greenhouseId = reader.GetInt64(0);
                if (!builders.TryGetValue(greenhouseId, out var builder))
                {
                    builder = new GreenhouseBuilder
                    {
                        Id = greenhouseId,
                        Name = reader.GetString(1),
                        Location = reader.IsDBNull(2) ? null : reader.GetString(2),
                        HasActiveSeason = !reader.IsDBNull(3),
                        CropName = reader.IsDBNull(6) ? null : reader.GetString(6),
                        SeasonStart = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                        SeasonEnd = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                        EstimatedRevenue = reader.IsDBNull(7) ? null : reader.GetDecimal(7)
                    };
                    builders.Add(greenhouseId, builder);
                }

                if (reader.IsDBNull(8))
                {
                    continue;
                }

                var sensorType = reader.GetString(9);
                if (!IsOverviewSensorType(sensorType) || !builder.SensorTypes.Add(sensorType))
                {
                    continue;
                }

                builder.Sensors.Add(new SensorSnapshot(
                    reader.GetInt64(8),
                    sensorType,
                    reader.IsDBNull(10) ? null : reader.GetString(10),
                    reader.IsDBNull(11) ? null : reader.GetDecimal(11),
                    reader.IsDBNull(12) ? null : reader.GetDecimal(12),
                    !reader.IsDBNull(13) && IsSensorActive(reader.GetString(13)),
                    !reader.IsDBNull(14) && IsDeviceConnected(reader.GetString(14)),
                    reader.IsDBNull(15) ? null : reader.GetDecimal(15),
                    reader.IsDBNull(16) ? null : reader.GetFieldValue<DateTimeOffset>(16),
                    Array.Empty<SensorHistoryPoint>()));
            }
        }

        if (builders.Count == 0)
        {
            return Array.Empty<GreenhouseOverview>();
        }

        long[] sensorIds = builders.Values
            .SelectMany(builder => builder.Sensors)
            .Select(sensor => sensor.SensorId)
            .Distinct()
            .ToArray();
        if (sensorIds.Length > 0)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            DateTimeOffset cutoff = now.AddHours(-24);
            var trendBySensor = sensorIds.ToDictionary(
                sensorId => sensorId,
                _ => new List<SensorHistoryPoint>(24));

            await using (var command = new NpgsqlCommand(SensorTrendQuery, connection))
            {
                command.Parameters.Add(new NpgsqlParameter("sensorIds", NpgsqlDbType.Array | NpgsqlDbType.Bigint)
                {
                    Value = sensorIds
                });
                command.Parameters.Add(new NpgsqlParameter("cutoff", NpgsqlDbType.TimestampTz)
                {
                    Value = cutoff
                });
                command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz)
                {
                    Value = now
                });

                await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    long sensorId = reader.GetInt64(0);
                    if (trendBySensor.TryGetValue(sensorId, out var trend))
                    {
                        trend.Add(new SensorHistoryPoint(
                            reader.GetFieldValue<DateTimeOffset>(1),
                            reader.IsDBNull(2) ? null : reader.GetDecimal(2)));
                    }
                }
            }

            foreach (var builder in builders.Values)
            {
                for (int index = 0; index < builder.Sensors.Count; index++)
                {
                    SensorSnapshot sensor = builder.Sensors[index];
                    builder.Sensors[index] = sensor with { Trend = trendBySensor[sensor.SensorId] };
                }
            }
        }

        var alertsByGreenhouse = builders.Keys.ToDictionary(id => id, _ => new List<DashboardAlert>());
        var technicianWorkByGreenhouse = builders.Keys.ToDictionary(id => id, _ => new List<TechnicianWorkItem>());
        await using (var command = new NpgsqlCommand(AlertsQuery, connection))
        {
            command.Parameters.Add(new NpgsqlParameter("greenhouseIds", NpgsqlDbType.Array | NpgsqlDbType.Bigint)
            {
                Value = builders.Keys.ToArray()
            });

            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var greenhouseId = reader.GetInt64(1);
                if (!alertsByGreenhouse.TryGetValue(greenhouseId, out var alerts))
                {
                    continue;
                }

                alerts.Add(new DashboardAlert(
                    reader.GetInt64(0),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetDecimal(4),
                    reader.IsDBNull(6) ? null : reader.GetDecimal(6),
                    reader.IsDBNull(7) ? null : reader.GetDecimal(7),
                    reader.IsDBNull(5) ? "Chưa phân loại" : reader.GetString(5),
                    reader.GetFieldValue<DateTimeOffset>(8),
                    reader.IsDBNull(9) ? null : reader.GetString(9),
                    reader.IsDBNull(10) ? null : reader.GetString(10)));
            }
        }

        await using (var command = new NpgsqlCommand(TechnicianWorkQuery, connection))
        {
            command.Parameters.Add(new NpgsqlParameter("greenhouseIds", NpgsqlDbType.Array | NpgsqlDbType.Bigint)
            {
                Value = builders.Keys.ToArray()
            });

            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var greenhouseId = reader.GetInt64(0);
                if (!technicianWorkByGreenhouse.TryGetValue(greenhouseId, out var workItems))
                {
                    continue;
                }

                workItems.Add(new TechnicianWorkItem(
                    reader.GetInt64(1),
                    reader.IsDBNull(2) ? "Công việc" : reader.GetString(2),
                    reader.IsDBNull(3) ? "Kỹ thuật viên" : reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                    reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                    reader.IsDBNull(6) ? "Chưa phân loại" : reader.GetString(6)));
            }
        }

        return builders.Values
            .OrderBy(builder => builder.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(builder => new GreenhouseOverview(
                builder.Id,
                builder.Name,
                builder.Location,
                builder.HasActiveSeason,
                builder.CropName,
                builder.SeasonStart,
                builder.SeasonEnd,
                builder.EstimatedRevenue,
                alertsByGreenhouse[builder.Id],
                builder.Sensors,
                technicianWorkByGreenhouse[builder.Id],
                WeatherForecastResult.NotLoaded))
            .ToArray();
    }

    private static (string Predicate, long ScopeId) GetScope(User user)
    {
        if (user.IsAdmin)
        {
            return (
                """
                EXISTS (
                    SELECT 1
                    FROM public.nguoi_dung nd
                    WHERE nd.ma_nguoi_dung = @scopeId
                      AND nd.vai_tro = 'admin'
                      AND nd.trang_thai = 'hoat_dong'
                      AND nd.ma_nha_kinh = nk.ma_nha_kinh
                )
                """,
                user.NguoiDungID);
        }

        if (user.IsTechnician)
        {
            return (
                """
                EXISTS (
                    SELECT 1
                    FROM public.nguoi_dung nd
                    WHERE nd.ma_nguoi_dung = @scopeId
                      AND nd.vai_tro = 'ktv'
                      AND nd.trang_thai = 'hoat_dong'
                      AND nd.ma_nha_kinh = nk.ma_nha_kinh
                )
                """,
                user.NguoiDungID);
        }

        throw new UnauthorizedAccessException("Tài khoản không có phạm vi nhà kính hợp lệ.");
    }

    private static bool IsOverviewSensorType(string type) =>
        type is "nhiet_do" or "do_am_khong_khi" or "do_am_dat" or "cuong_do_anh_sang";

    private static bool IsSensorActive(string status) =>
        string.Equals(status, "dang_hoat_dong", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "hoat_dong", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "active", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "binh_thuong", StringComparison.OrdinalIgnoreCase);

    private static bool IsDeviceConnected(string status) =>
        string.Equals(status, "truc_tuyen", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "dang_ket_noi", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "ket_noi", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "connected", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "online", StringComparison.OrdinalIgnoreCase);

    private sealed class GreenhouseBuilder
    {
        public long Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Location { get; init; }
        public bool HasActiveSeason { get; init; }
        public string? CropName { get; init; }
        public DateTime? SeasonStart { get; init; }
        public DateTime? SeasonEnd { get; init; }
        public decimal? EstimatedRevenue { get; init; }
        public List<SensorSnapshot> Sensors { get; } = [];
        public HashSet<string> SensorTypes { get; } = new(StringComparer.Ordinal);
    }
}
