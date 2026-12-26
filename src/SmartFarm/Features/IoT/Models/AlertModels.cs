using System;

namespace SmartFarm.Features.IoT.Models;

public sealed record AlertRecord(
    long Id,
    long SensorId,
    string SensorType,
    string? DeviceName,
    string? DeviceLocation,
    string? Unit,
    decimal MeasuredValue,
    decimal? MinimumThreshold,
    decimal? MaximumThreshold,
    string Severity,
    string Status,
    DateTimeOffset CreatedAt,
    long? ProcessorId,
    DateTimeOffset? ProcessedAt,
    string? ProcessorName);

public sealed record AlertSensorOption(
    long SensorId,
    string SensorType,
    string? DeviceName,
    string? DeviceLocation,
    string? Unit,
    decimal? MinimumThreshold,
    decimal? MaximumThreshold,
    decimal? LatestValue)
{
    public string DisplayName
    {
        get
        {
            string label = SensorType switch
            {
                "nhiet_do" => "Nhiệt độ không khí",
                "do_am_khong_khi" => "Độ ẩm không khí",
                "do_am_dat" => "Độ ẩm đất",
                "cuong_do_anh_sang" or "anh_sang" => "Ánh sáng",
                _ => SensorType
            };
            return string.IsNullOrWhiteSpace(DeviceName) ? label : $"{label} ({DeviceName})";
        }
    }

    public override string ToString() => DisplayName;
}
