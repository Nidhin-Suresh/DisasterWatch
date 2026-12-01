
using System.Globalization;
using System.Text.Json;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.Services;

public class GdacsDisasterService : IGdacsDisasterService
{
    private readonly HttpClient _httpClient;

    public GdacsDisasterService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<DisasterEvent>> GetRecentDisastersAsync(
        CancellationToken cancellationToken = default)
    {
        var fromDate = DateTime.UtcNow.AddDays(-4)
            .ToString("yyyy-MM-dd");

        var toDate = DateTime.UtcNow
            .ToString("yyyy-MM-dd");

        var url =
            "https://www.gdacs.org/gdacsapi/api/events/geteventlist/SEARCH" +
            "?eventlist=EQ%3BTC%3BFL%3BVO%3BWF%3BDR" +
            $"&fromdate={fromDate}" +
            $"&todate={toDate}" +
            "&alertlevel=red%3Borange%3Bgreen";

        using var response = await _httpClient.GetAsync(
            url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(
                cancellationToken);

            throw new HttpRequestException(
                $"GDACS API returned {(int)response.StatusCode}: {errorBody}");
        }

        await using var stream =
            await response.Content.ReadAsStreamAsync(cancellationToken);

        using var document = await JsonDocument.ParseAsync(
            stream, cancellationToken: cancellationToken);

        var disasters = new List<DisasterEvent>();

        var features = document.RootElement.GetProperty("features");

        foreach (var feature in features.EnumerateArray())
        {
            var properties = feature.GetProperty("properties");

            if (!feature.TryGetProperty("geometry", out var geometry) ||
                geometry.ValueKind != JsonValueKind.Object ||
                !geometry.TryGetProperty("coordinates", out var coordinates) ||
                coordinates.ValueKind != JsonValueKind.Array ||
                coordinates.GetArrayLength() < 2)
            {
                continue;
            }

            var eventType = GetString(properties, "eventtype");
            var eventId = GetString(properties, "eventid");
            var episodeId = GetString(properties, "episodeid");

            if (string.IsNullOrWhiteSpace(eventType) ||
                string.IsNullOrWhiteSpace(eventId))
            {
                continue;
            }

            var disaster = new DisasterEvent
            {
                Source = "GDACS",
                ExternalId = $"{eventType}-{eventId}-{episodeId}",
                Type = MapDisasterType(eventType),
                Title = GetString(properties, "name")
                    ?? "Unknown disaster",

                Longitude = coordinates[0].GetDouble(),
                Latitude = coordinates[1].GetDouble(),

                OccurredAt = ParseDate(
                    GetString(properties, "fromdate")),

                Url =
                    $"https://www.gdacs.org/report.aspx?eventtype={eventType}&eventid={eventId}"
            };

            if (eventType == "EQ" &&
                properties.TryGetProperty("severitydata", out var severityData) &&
                severityData.ValueKind == JsonValueKind.Object &&
                severityData.TryGetProperty("severity", out var severity) &&
                severity.ValueKind == JsonValueKind.Number)
            {
                disaster.Magnitude = severity.GetDouble();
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

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.ToString(),
            _ => null
        };
    }

    private static string MapDisasterType(string eventType)
    {
        return eventType switch
        {
            "EQ" => "Earthquake",
            "TC" => "Cyclone",
            "FL" => "Flood",
            "VO" => "Volcano",
            "WF" => "Wildfire",
            "DR" => "Drought",
            _ => "Other"
        };
    }

    private static DateTimeOffset ParseDate(string? date)
    {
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
}
