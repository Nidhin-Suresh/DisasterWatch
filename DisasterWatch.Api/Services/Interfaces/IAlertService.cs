namespace DisasterWatch.Api.Services.Interfaces;

public interface IAlertService
{
    Task<int> GenerateAlertsAsync();

    Task<List<Models.Alert>> GetAlertsByLocationAsync(int locationId);

    Task<bool> MarkAsReadAsync(int alertId);
}