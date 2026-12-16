namespace SmartFarm.Features.IoT.Models;

using System;

public sealed record SensorData(
    long SensorId,
    long DeviceId,
    string? DeviceName,
    string? DeviceType,
    string? DeviceLocation,
    string? GreenhouseName,
    string? GreenhouseLocation,
    string? SensorType,
    string? Unit,
    decimal? MinimumThreshold,
    decimal? MaximumThreshold,
    bool IsActive,
    bool IsConnected,
    bool IsOn,
    decimal? LatestValue,
    DateTime? LastUpdated);
