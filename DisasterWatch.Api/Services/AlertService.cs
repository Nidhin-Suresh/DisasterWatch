
using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using DisasterWatch.Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Services;

public class AlertService : IAlertService
{
    private readonly DisasterWatchDbContext _context;
    private readonly IHubContext<NotificationHub> _hubContext;

    public AlertService(
        DisasterWatchDbContext context,
        IHubContext<NotificationHub> hubContext)
    {
        _context = context;
        _hubContext = hubContext;
    }

    public async Task<int> GenerateAlertsAsync()
    {
        var locations = await _context.SavedLocations
            .AsNoTracking()
            .ToListAsync();

        // Only canonical events generate alerts.
        var disasters = await _context.DisasterEvents
            .AsNoTracking()
            .Where(e => e.CanonicalEventId == null)
            .ToListAsync();

        var existingAlerts = await _context.Alerts
            .AsNoTracking()
            .Select(a => new
            {
                a.SavedLocationId,
                a.DisasterEventId
            })
            .ToListAsync();

        var existingAlertKeys = existingAlerts
            .Select(a => (a.SavedLocationId, a.DisasterEventId))
            .ToHashSet();

        var newAlerts = new List<Alert>();

        foreach (var location in locations)
        {
            foreach (var disaster in disasters)
            {
                var distance = DistanceCalculator.CalculateDistanceKm(
                    location.Latitude,
                    location.Longitude,
                    disaster.Latitude,
                    disaster.Longitude);

                if (distance > location.AlertRadiusKm)
                {
                    continue;
                }

                var alertKey = (location.Id, disaster.Id);

                if (existingAlertKeys.Contains(alertKey))
                {
                    continue;
                }

                newAlerts.Add(new Alert
                {
                    SavedLocationId = location.Id,
                    DisasterEventId = disaster.Id,
                    DistanceKm = Math.Round(distance, 2)
                });

                existingAlertKeys.Add(alertKey);
            }
        }

        if (newAlerts.Count == 0)
        {
            return 0;
        }

        await _context.Alerts.AddRangeAsync(newAlerts);
        await _context.SaveChangesAsync();

        foreach (var alert in newAlerts)
        {
            await _hubContext.Clients.All.SendAsync(
                "ReceiveAlert",
                new
                {
                    alert.Id,
                    alert.SavedLocationId,
                    alert.DisasterEventId,
                    alert.DistanceKm,
                    alert.CreatedAt
                });
        }

        return newAlerts.Count;
    }

    public async Task<List<Models.Alert>> GetAlertsByLocationAsync(
        int locationId)
    {
        return await _context.Alerts
            .AsNoTracking()
            .Include(a => a.DisasterEvent)
            .Where(a => a.SavedLocationId == locationId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();
    }

    public async Task<bool> MarkAsReadAsync(int alertId)
    {
        var alert = await _context.Alerts
            .FirstOrDefaultAsync(a => a.Id == alertId);

        if (alert == null)
        {
            return false;
        }

        alert.IsRead = true;

        await _context.SaveChangesAsync();

        return true;
    }
}
