using System.Globalization;
using System.Text.Json;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.Services;

public class NasaEonetService : INasaEonetService
{
    private readonly HttpClient _httpClient;

    public NasaEonetService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<DisasterEvent>> GetRecentDisastersAsync(
        CancellationToken cancellationToken = default)
    {
        const string url =
            "https://eonet.gsfc.nasa.gov/api/v3/events" +
            "?status=open&days=30&limit=500";

        using var response = await _httpClient.GetAsync(
            url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(
                cancellationToken);

            throw new HttpRequestException(
                $"NASA EONET API returned {(int)response.StatusCode}: {errorBody}");
        }

        await using var stream =
            await response.Content.ReadAsStreamAsync(cancellationToken);

        using var document = await JsonDocument.ParseAsync(
            stream, cancellationToken: cancellationToken);

        var disasters = new List<DisasterEvent>();

        if (!document.RootElement.TryGetProperty(
            "events", out var eventsElement) ||
            eventsElement.ValueKind != JsonValueKind.Array)
        {
            return disasters;
        }

        foreach (var eventElement in eventsElement.EnumerateArray())
        {
            var externalId = GetString(eventElement, "id");

            if (string.IsNullOrWhiteSpace(externalId))
                continue;

            var title = GetString(eventElement, "title")
                ?? "Unknown natural event";

            var category = GetFirstCategory(eventElement);

            if (!eventElement.TryGetProperty(
                "geometry", out var geometries) ||
                geometries.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var latestGeometry = GetLatestGeometry(geometries);

            if (latestGeometry is null)
                continue;

            if (!TryGetCoordinates(
                latestGeometry.Value, out var latitude, out var longitude))
            {
                continue;
            }

            var disaster = new DisasterEvent
            {
                Source = "NASA EONET",
                ExternalId = externalId,
                Type = MapDisasterType(category),
                Title = title,
                Latitude = latitude,
                Longitude = longitude,
                OccurredAt = GetGeometryDate(latestGeometry.Value),
                Url = GetString(eventElement, "link")
            };

            if (latestGeometry.Value.TryGetProperty(
                "magnitudeValue", out var magnitude) &&
                magnitude.ValueKind == JsonValueKind.Number)
            {
                disaster.Magnitude = magnitude.GetDouble();
            }

            disasters.Add(disaster);
        }

        return disasters;
    }

    private static string? GetString(
        JsonElement element,
        string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
            return null;

        return property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static string GetFirstCategory(JsonElement eventElement)
    {
        if (!eventElement.TryGetProperty(
            "categories", out var categories) ||
            categories.ValueKind != JsonValueKind.Array)
        {
            return "Other";
        }

        foreach (var category in categories.EnumerateArray())
        {
            var title = GetString(category, "title");

            if (!string.IsNullOrWhiteSpace(title))
                return title;
        }

        return "Other";
    }

    private static JsonElement? GetLatestGeometry(
        JsonElement geometries)
    {
        JsonElement? latest = null;
        DateTimeOffset latestDate = DateTimeOffset.MinValue;

        foreach (var geometry in geometries.EnumerateArray())
        {
            if (!TryGetCoordinates(
                geometry, out _, out _))
            {
                continue;
            }

            var date = GetGeometryDate(geometry);

            if (latest is null || date >= latestDate)
            {
                latest = geometry;
                latestDate = date;
            }
        }

        return latest;
    }

    private static DateTimeOffset GetGeometryDate(
        JsonElement geometry)
    {
        var date = GetString(geometry, "date");

        if (DateTimeOffset.TryParse(
            date,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var result))
        {
            return result;
        }

        return DateTimeOffset.UtcNow;
    }

    private static bool TryGetCoordinates(
        JsonElement geometry,
        out double latitude,
        out double longitude)
    {
        latitude = 0;
        longitude = 0;

        if (!geometry.TryGetProperty(
            "coordinates", out var coordinates))
        {
            return false;
        }

        var points = new List<(double Longitude, double Latitude)>();

        CollectCoordinatePairs(coordinates, points);

        if (points.Count == 0)
            return false;

        // For polygons and tracks, use the average
        // of their coordinate points as a representative location.
        longitude = points.Average(p => p.Longitude);
        latitude = points.Average(p => p.Latitude);

        return latitude >= -90 && latitude <= 90 &&
               longitude >= -180 && longitude <= 180;
    }

    private static void CollectCoordinatePairs(
        JsonElement element,
        List<(double Longitude, double Latitude)> points)
    {
        if (element.ValueKind != JsonValueKind.Array)
            return;

        // A coordinate pair is [longitude, latitude].
        if (element.GetArrayLength() >= 2)
        {
            var first = element[0];
            var second = element[1];

            if (first.ValueKind == JsonValueKind.Number &&
                second.ValueKind == JsonValueKind.Number)
            {
                var longitude = first.GetDouble();
                var latitude = second.GetDouble();

                if (longitude >= -180 && longitude <= 180 &&
                    latitude >= -90 && latitude <= 90)
                {
                    points.Add((longitude, latitude));
                }

                return;
            }
        }

        // Recursively inspect nested polygon or track coordinates.
        foreach (var child in element.EnumerateArray())
        {
            CollectCoordinatePairs(child, points);
        }
    }

    private static string MapDisasterType(string category)
    {
        return category.Trim().ToLowerInvariant() switch
        {
            "wildfires" => "Wildfire",
            "severe storms" => "Severe Storm",
            "volcanoes" => "Volcano",
            "floods" => "Flood",
            "drought" => "Drought",
            "landslides" => "Landslide",
            "dust and haze" => "Dust and Haze",
            "sea and lake ice" => "Sea and Lake Ice",
            "snow" => "Snow",
            _ => category
        };
    }
}
