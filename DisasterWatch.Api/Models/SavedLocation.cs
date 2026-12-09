
namespace DisasterWatch.Api.Models;

public class SavedLocation
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    public double AlertRadiusKm { get; set; } = 50;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Nullable temporarily to preserve existing saved locations.
    public string? UserId { get; set; }
}
