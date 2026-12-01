namespace DisasterWatch.Api.Models;

public class Alert
{
    public int Id { get; set; }

    public int SavedLocationId { get; set; }
    public int DisasterEventId { get; set; }

    public double DistanceKm { get; set; }

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public SavedLocation? SavedLocation { get; set; }
    public DisasterEvent? DisasterEvent { get; set; }
}