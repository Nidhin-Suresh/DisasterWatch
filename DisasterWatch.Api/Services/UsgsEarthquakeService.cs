
using System.Text.Json;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.Services;

public class UsgsEarthquakeService : IUsgsEarthquakeService
{
    private readonly HttpClient _httpClient;

    public UsgsEarthquakeService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<DisasterEvent>> GetRecentEarthquakesAsync(
        CancellationToken cancellationToken = default)
    {
        const string url =
            "https://earthquake.usgs.gov/earthquakes/feed/v1.0/summary/all_day.geojson";

        using var response = await _httpClient.GetAsync(
            url, cancellationToken);

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(
            cancellationToken);

        using var document = await JsonDocument.ParseAsync(
            stream, cancellationToken: cancellationToken);

        var earthquakes = new List<DisasterEvent>();

        var features = document.RootElement.GetProperty("features");

        foreach (var feature in features.EnumerateArray())
        {
            var properties = feature.GetProperty("properties");
            var coordinates = feature
                .GetProperty("geometry")
                .GetProperty("coordinates");

            var magnitudeElement = properties.GetProperty("mag");

            var earthquake = new DisasterEvent
            {
                Source = "USGS",
                ExternalId = feature.GetProperty("id").GetString()
                    ?? string.Empty,
                Type = "Earthquake",
                Title = properties.GetProperty("place").GetString()
                    ?? "Unknown location",
                Magnitude = magnitudeElement.ValueKind == JsonValueKind.Number
                    ? magnitudeElement.GetDouble()
                    : null,
                Longitude = coordinates[0].GetDouble(),
                Latitude = coordinates[1].GetDouble(),
                OccurredAt = DateTimeOffset.FromUnixTimeMilliseconds(
                    properties.GetProperty("time").GetInt64()),
                Url = properties.GetProperty("url").GetString()
            };

            earthquakes.Add(earthquake);
        }

        return earthquakes;
    }
}
