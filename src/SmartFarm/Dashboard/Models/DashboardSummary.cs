using System;
using System.Collections.Generic;

namespace SmartFarm.Dashboard.Models;

public sealed record DashboardSummary(
    IReadOnlyList<GreenhouseOverview> Greenhouses,
    DateTimeOffset LoadedAt,
    string? AlertSyncWarning = null);

public sealed record GreenhouseOverview(
    long GreenhouseId,
    string Name,
    string? Location,
    bool HasActiveSeason,
    string? CropName,
    DateTime? SeasonStart,
    DateTime? SeasonEnd,
    decimal? EstimatedRevenue,
    IReadOnlyList<DashboardAlert> Alerts,
    IReadOnlyList<SensorSnapshot> Sensors,
    IReadOnlyList<TechnicianWorkItem> TechnicianWork,
    WeatherForecastResult Weather);

public sealed record TechnicianWorkItem(
    long Id,
    string Title,
    string TechnicianName,
    DateTime? AssignedDate,
    DateTime? DueDate,
    string Status);

public sealed record DashboardAlert(
    long Id,
    string SensorType,
    string? Unit,
    decimal? MeasuredValue,
    decimal? MinimumThreshold,
    decimal? MaximumThreshold,
    string Severity,
    DateTimeOffset CreatedAt,
    string? DeviceName,
    string? DeviceLocation);

public sealed record SensorHistoryPoint(
    DateTimeOffset PeriodStart,
    decimal? Value);

public sealed record SensorSnapshot(
    long SensorId,
    string Type,
    string? Unit,
    decimal? MinimumThreshold,
    decimal? MaximumThreshold,
    bool IsActive,
    bool IsConnected,
    decimal? LatestValue,
    DateTimeOffset? RecordedAt,
    IReadOnlyList<SensorHistoryPoint> Trend);

public enum WeatherForecastStatus
{
    Available,
    LocationUnavailable,
    Failed
}

public sealed record WeatherForecastResult(
    WeatherForecastStatus Status,
    string? Location,
    string? Message,
    IReadOnlyList<WeatherForecastDay> Days)
{
    public static WeatherForecastResult NotLoaded { get; } =
        new(WeatherForecastStatus.Failed, null, "Dự báo thời tiết chưa được tải.", Array.Empty<WeatherForecastDay>());
}

public sealed record WeatherForecastDay(
    DateOnly Date,
    decimal? MinimumTemperature,
    decimal? MaximumTemperature,
    int? PrecipitationProbability,
    int WeatherCode);
