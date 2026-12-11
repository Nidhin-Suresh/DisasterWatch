using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public record DisasterAlertEmailItem(
    Alert Alert,
    SavedLocation Location,
    DisasterEvent Disaster);

public interface IDisasterAlertEmailService
{
    Task SendAlertEmailAsync(
        ApplicationUser user,
        SavedLocation location,
        DisasterEvent disaster,
        Alert alert,
        CancellationToken cancellationToken = default);

    Task SendGroupedAlertEmailAsync(
        ApplicationUser user,
        IReadOnlyList<DisasterAlertEmailItem> alerts,
        CancellationToken cancellationToken = default);
}