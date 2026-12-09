namespace DisasterWatch.Api.Services.Interfaces;

public interface IAlertService
{
    Task<int> GenerateAlertsAsync();

    Task<int> GenerateAlertsForUserAsync(string userId);

    Task<List<Models.Alert>> GetAlertsByLocationAsync(
        int locationId,
        string userId);

    Task<int> GetUnreadCountAsync(string userId);

    Task<bool> MarkAsReadAsync(
        int alertId,
        string userId);
}