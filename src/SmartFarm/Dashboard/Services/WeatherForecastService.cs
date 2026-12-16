using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SmartFarm.Dashboard.Models;

namespace SmartFarm.Dashboard.Services;

public sealed class WeatherForecastService
{
    private static readonly HttpClient HttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SmartFarm-Desktop/1.0");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("vi,en;q=0.8");
        return client;
    }

    private static readonly ConcurrentDictionary<string, CachedForecast> Cache =
        new(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] CountryNames = ["việt nam", "viet nam", "vietnam", "vn"];
    private static readonly string[] AddressPrefixes =
    [
        "đường ", "phường ", "xã ", "thôn ", "ấp ", "tổ ", "lô ", "số ",
        "ngõ ", "hẻm ", "quốc lộ ", "tỉnh lộ ", "khu phố ", "khu ",
        "nhà kính ", "greenhouse "
    ];

    public async Task<WeatherForecastResult> GetForecastAsync(
        string? address,
        CancellationToken cancellationToken = default)
    {
        var coarseLocation = GetCoarseLocation(address);
        if (coarseLocation is null)
        {
            return new WeatherForecastResult(
                WeatherForecastStatus.LocationUnavailable,
                null,
                "Không thể xác định địa phương gần đúng từ vị trí nhà kính.",
                Array.Empty<WeatherForecastDay>());
        }

        if (Cache.TryGetValue(coarseLocation, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cached.Result;
        }

        try
        {
            var result = await FetchForecastAsync(coarseLocation, cancellationToken).ConfigureAwait(false);
            var expiry = DateTimeOffset.UtcNow.AddMinutes(result.Status == WeatherForecastStatus.Available ? 30 : 5);
            Cache[coarseLocation] = new CachedForecast(result, expiry);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            Debug.WriteLine($"[WeatherForecast] {exception.GetType().Name}: {exception.Message}");
            return new WeatherForecastResult(
                WeatherForecastStatus.Failed,
                coarseLocation,
                "Không tải được dự báo từ Open-Meteo. Hãy thử cập nhật lại.",
                Array.Empty<WeatherForecastDay>());
        }
    }

    private static async Task<WeatherForecastResult> FetchForecastAsync(
        string coarseLocation,
        CancellationToken cancellationToken)
    {
        GeocodedPlace? place = null;
        string[] parts = coarseLocation
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length >= 2)
        {
            string locality = parts[0];
            string province = parts[^1];
            place = await FindPlaceViaNominatimAsync(coarseLocation, province, cancellationToken).ConfigureAwait(false)
                 ?? await FindPlaceViaNominatimAsync(province, province, cancellationToken).ConfigureAwait(false)
                 ?? await FindPlaceAsync(locality, province, cancellationToken).ConfigureAwait(false)
                 ?? await FindPlaceAsync(coarseLocation, province, cancellationToken).ConfigureAwait(false)
                 ?? await FindPlaceAsync(province, province, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            place = await FindPlaceViaNominatimAsync(coarseLocation, coarseLocation, cancellationToken).ConfigureAwait(false)
                 ?? await FindPlaceAsync(coarseLocation, coarseLocation, cancellationToken).ConfigureAwait(false);
        }

        if (place is null)
        {
            return new WeatherForecastResult(
                WeatherForecastStatus.LocationUnavailable,
                coarseLocation,
                "Open-Meteo không tìm thấy địa phương hoặc tỉnh/thành này.",
                Array.Empty<WeatherForecastDay>());
        }

        var forecastUrl =
            $"https://api.open-meteo.com/v1/forecast?latitude={place.Latitude.ToString(CultureInfo.InvariantCulture)}&longitude={place.Longitude.ToString(CultureInfo.InvariantCulture)}&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&forecast_days=4&timezone=auto";
        using var forecastResponse = await HttpClient.GetAsync(forecastUrl, cancellationToken).ConfigureAwait(false);
        forecastResponse.EnsureSuccessStatusCode();

        using var forecastJson = await JsonDocument.ParseAsync(
            await forecastResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false),
            cancellationToken: cancellationToken).ConfigureAwait(false);

        var days = ReadForecastDays(forecastJson.RootElement)
            .Skip(1)
            .Take(3)
            .ToArray();

        if (days.Length == 0)
        {
            return new WeatherForecastResult(
                WeatherForecastStatus.Failed,
                place.DisplayName,
                "Open-Meteo chưa trả về dự báo từ ngày mai.",
                Array.Empty<WeatherForecastDay>());
        }

        return new WeatherForecastResult(
            WeatherForecastStatus.Available,
            place.DisplayName,
            null,
            days);
    }

    private static async Task<GeocodedPlace?> FindPlaceViaNominatimAsync(
        string query,
        string requiredRegion,
        CancellationToken cancellationToken)
    {
        string url =
            $"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(query)}&format=jsonv2&addressdetails=1&limit=5&countrycodes=vn";
        try
        {
            using var response = await HttpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false),
                cancellationToken: cancellationToken).ConfigureAwait(false);

            if (json.RootElement.ValueKind != JsonValueKind.Array ||
                json.RootElement.GetArrayLength() == 0)
            {
                return null;
            }

            foreach (JsonElement item in json.RootElement.EnumerateArray())
            {
                if (!item.TryGetProperty("lat", out var latProp) ||
                    !item.TryGetProperty("lon", out var lonProp) ||
                    !double.TryParse(latProp.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) ||
                    !double.TryParse(lonProp.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double lon))
                {
                    continue;
                }

                string displayName = item.TryGetProperty("display_name", out var dn) && dn.ValueKind == JsonValueKind.String
                    ? dn.GetString() ?? query
                    : query;
                string name = item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                    ? n.GetString() ?? query
                    : query;

                bool regionMatched = MatchesLocation(requiredRegion, name) ||
                    displayName.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Any(part => MatchesLocation(requiredRegion, part));
                if (!regionMatched && item.TryGetProperty("address", out var addr) && addr.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty prop in addr.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String &&
                            MatchesLocation(requiredRegion, prop.Value.GetString()))
                        {
                            regionMatched = true;
                            break;
                        }
                    }
                }

                if (!regionMatched)
                {
                    continue;
                }

                return new GeocodedPlace(lat, lon, name, requiredRegion, displayName);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            Debug.WriteLine($"[WeatherForecast:Nominatim] {exception.GetType().Name}: {exception.Message}");
        }

        return null;
    }

    private static async Task<GeocodedPlace?> FindPlaceAsync(
        string query,
        string requiredRegion,
        CancellationToken cancellationToken)
    {
        var geocodingUrl =
            $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(query)}&count=10&language=vi&countryCode=VN&format=json";
        using var response = await HttpClient.GetAsync(geocodingUrl, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false),
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!json.RootElement.TryGetProperty("results", out var results) ||
            results.ValueKind != JsonValueKind.Array ||
            results.GetArrayLength() == 0)
        {
            return null;
        }

        foreach (JsonElement place in results.EnumerateArray())
        {
            string name = place.GetProperty("name").GetString() ?? query;
            string? admin1 = place.TryGetProperty("admin1", out var admin1Value) && admin1Value.ValueKind == JsonValueKind.String
                ? admin1Value.GetString()
                : null;
            string? admin2 = place.TryGetProperty("admin2", out var admin2Value) && admin2Value.ValueKind == JsonValueKind.String
                ? admin2Value.GetString()
                : null;

            bool matchesRegion = MatchesLocation(requiredRegion, admin1) ||
                                 MatchesLocation(requiredRegion, admin2) ||
                                 MatchesLocation(requiredRegion, name);
            if (!matchesRegion)
            {
                continue;
            }

            string displayName = string.IsNullOrWhiteSpace(admin1) ||
                                 string.Equals(name, admin1, StringComparison.OrdinalIgnoreCase)
                ? name
                : $"{name}, {admin1}";

            return new GeocodedPlace(
                place.GetProperty("latitude").GetDouble(),
                place.GetProperty("longitude").GetDouble(),
                name,
                admin1,
                displayName);
        }

        return null;
    }

    private static bool MatchesLocation(string requested, string? candidate)
        => LocationNameMatcher.Matches(requested, candidate);

    private static IEnumerable<WeatherForecastDay> ReadForecastDays(JsonElement root)
    {
        var daily = root.GetProperty("daily");
        var dates = daily.GetProperty("time");
        var codes = daily.GetProperty("weather_code");
        var maxTemps = daily.GetProperty("temperature_2m_max");
        var minTemps = daily.GetProperty("temperature_2m_min");
        var precipitation = daily.GetProperty("precipitation_probability_max");
        var count = new[]
        {
            dates.GetArrayLength(),
            codes.GetArrayLength(),
            maxTemps.GetArrayLength(),
            minTemps.GetArrayLength(),
            precipitation.GetArrayLength()
        }.Min();

        for (var index = 0; index < count; index++)
        {
            yield return new WeatherForecastDay(
                DateOnly.Parse(dates[index].GetString()!, CultureInfo.InvariantCulture),
                ReadDecimal(minTemps[index]),
                ReadDecimal(maxTemps[index]),
                ReadInteger(precipitation[index]),
                codes[index].GetInt32());
        }
    }

    private static decimal? ReadDecimal(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var result) ? result : null;

    private static int? ReadInteger(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var result) ? result : null;

    private static string? GetCoarseLocation(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        var components = address
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(component => !IsAddressDetail(component) && !IsCountryName(component))
            .ToArray();
        if (components.Length == 0)
        {
            return null;
        }

        if (components.Length == 1)
        {
            return IsLikelyLocality(components[0]) ? components[0] : null;
        }

        return string.Join(", ", components.Skip(Math.Max(0, components.Length - 2)));
    }

    private static bool IsLikelyLocality(string value)
    {
        if (value.Length > 30 || value.Any(char.IsDigit) ||
            value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 3)
        {
            return false;
        }

        return true;
    }

    private static bool IsCountryName(string component)
    {
        string normalized = component.Trim().ToLowerInvariant();
        return CountryNames.Any(country => string.Equals(normalized, country, StringComparison.Ordinal));
    }

    private static bool IsAddressDetail(string component)
    {
        string normalized = component.Trim().ToLowerInvariant();
        return normalized.Any(char.IsDigit) ||
               AddressPrefixes.Any(prefix => normalized.StartsWith(prefix, StringComparison.Ordinal));
    }

    private sealed record GeocodedPlace(
        double Latitude,
        double Longitude,
        string Name,
        string? Admin1,
        string DisplayName);

    private sealed record CachedForecast(WeatherForecastResult Result, DateTimeOffset ExpiresAt);
}
