namespace SmartFarm.Dashboard.Services;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartFarm.Core.Common;
using SmartFarm.Dashboard.Models;
using SmartFarm.Dashboard.Repositories;
using SmartFarm.Data.Repositories;

public sealed class DashboardService
{
    private readonly DashboardRepository _repository = new();
    private readonly AlertRepository _alertRepository = new();
    private readonly WeatherForecastService _weatherForecastService = new();

    public async Task<DashboardSummary> LoadOverviewAsync(CancellationToken cancellationToken = default)
    {
        var user = AppSession.CurrentUser
            ?? throw new UnauthorizedAccessException("Không tìm thấy người dùng đang đăng nhập.");

        string? alertSyncWarning = null;
        if (user.NhaKinhID is int greenhouseId)
        {
            try
            {
                await _alertRepository.SyncThresholdAlertsAsync(greenhouseId, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                alertSyncWarning = exception.Message;
                Debug.WriteLine($"[Dashboard] Alert synchronization failed: {exception.GetType().Name}: {exception.Message}");
            }
        }

        var greenhouses = await _repository.GetOverviewAsync(user, cancellationToken);
        var locations = greenhouses
            .Select(greenhouse => greenhouse.Location)
            .OfType<string>()
            .Where(location => !string.IsNullOrWhiteSpace(location))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var weatherTasks = locations.Select(async location =>
            new
            {
                Location = location,
                Forecast = await _weatherForecastService.GetForecastAsync(location, cancellationToken)
            });
        var forecasts = await Task.WhenAll(weatherTasks);
        var forecastsByLocation = forecasts.ToDictionary(
            result => result.Location,
            result => result.Forecast,
            StringComparer.OrdinalIgnoreCase);

        var updatedGreenhouses = greenhouses
            .Select(greenhouse => greenhouse with
            {
                Weather = greenhouse.Location is not null &&
                          forecastsByLocation.TryGetValue(greenhouse.Location, out var forecast)
                    ? forecast
                    : new WeatherForecastResult(
                        WeatherForecastStatus.LocationUnavailable,
                        null,
                        "Không thể xác định địa phương gần đúng từ vị trí nhà kính.",
                        Array.Empty<WeatherForecastDay>())
            })
            .ToArray();

        return new DashboardSummary(updatedGreenhouses, DateTimeOffset.Now, alertSyncWarning);
    }
}
