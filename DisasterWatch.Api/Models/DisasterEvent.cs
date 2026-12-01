namespace DisasterWatch.Api.Models;

public class DisasterEvent
{
    public int Id { get; set; }

    public string Source { get; set; } = string.Empty;

    public string ExternalId { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public double? Magnitude { get; set; }

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public string? Url { get; set; }
}
