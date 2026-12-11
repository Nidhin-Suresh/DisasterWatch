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

    private readonly IDisasterAlertEmailService _alertEmailService;

    private readonly IConfiguration _configuration;

    private readonly ILogger<AlertService> _logger;

    public AlertService(
        DisasterWatchDbContext context,
        IHubContext<NotificationHub> hubContext,
        IDisasterAlertEmailService alertEmailService,
        IConfiguration configuration,
        ILogger<AlertService> logger)
    {
        _context = context;
        _hubContext = hubContext;
        _alertEmailService = alertEmailService;
        _configuration = configuration;
        _logger = logger;
    }

    // Generate alerts for all saved locations.
    // Used by the disaster import background services.

    public async Task<int> GenerateAlertsAsync()
    {
        return await GenerateAlertsInternalAsync(null);
    }

    // Generate alerts only for a specific authenticated user.

    public async Task<int> GenerateAlertsForUserAsync(
        string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException(
                "Invalid user ID.");
        }

        return await GenerateAlertsInternalAsync(userId);
    }

    // Shared alert generation logic.

    private async Task<int> GenerateAlertsInternalAsync(
        string? userId)
    {
        var locationsQuery = _context.SavedLocations
            .AsNoTracking()
            .AsQueryable();

        if (userId != null)
        {
            locationsQuery = locationsQuery
                .Where(location =>
                    location.UserId == userId);
        }

        var locations =
            await locationsQuery.ToListAsync();

        // Use only canonical disaster events.

        var disasters = await _context.DisasterEvents
            .AsNoTracking()
            .Where(disaster =>
                disaster.CanonicalEventId == null)
            .ToListAsync();

        if (locations.Count == 0 ||
            disasters.Count == 0)
        {
            return 0;
        }

        // Load existing alert combinations
        // to prevent duplicate alerts.

        var existingAlerts = await _context.Alerts
            .AsNoTracking()
            .Select(alert => new
            {
                alert.SavedLocationId,
                alert.DisasterEventId
            })
            .ToListAsync();

        var existingAlertKeys = existingAlerts
            .Select(alert => (
                alert.SavedLocationId,
                alert.DisasterEventId
            ))
            .ToHashSet();

        var newAlerts = new List<Alert>();

        foreach (var location in locations)
        {
            foreach (var disaster in disasters)
            {
                var distance = DistanceCalculator
                    .CalculateDistanceKm(
                        location.Latitude,
                        location.Longitude,
                        disaster.Latitude,
                        disaster.Longitude);

                if (distance > location.AlertRadiusKm)
                {
                    continue;
                }

                var alertKey = (
                    location.Id,
                    disaster.Id
                );

                if (existingAlertKeys.Contains(alertKey))
                {
                    continue;
                }

                var alert = new Alert
                {
                    SavedLocationId = location.Id,

                    DisasterEventId = disaster.Id,

                    DistanceKm = Math.Round(
                        distance,
                        2),

                    IsRead = false,

                    CreatedAt = DateTime.UtcNow
                };

                newAlerts.Add(alert);

                existingAlertKeys.Add(alertKey);
            }
        }

        if (newAlerts.Count == 0)
        {
            return 0;
        }

        // Save alerts before sending notifications.

        await _context.Alerts.AddRangeAsync(
            newAlerts);

        await _context.SaveChangesAsync();

        // Prepare location and disaster lookups.

        var locationLookup = locations.ToDictionary(
            location => location.Id);

        var disasterLookup = disasters.ToDictionary(
            disaster => disaster.Id);

        // Send individual real-time notifications first.

        foreach (var alert in newAlerts)
        {
            if (!locationLookup.TryGetValue(
                    alert.SavedLocationId,
                    out var location) ||
                string.IsNullOrWhiteSpace(
                    location.UserId))
            {
                continue;
            }

            try
            {
                await _hubContext.Clients
                    .User(location.UserId)
                    .SendAsync(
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
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Alert {AlertId} was saved, but its SignalR notification could not be sent to its owner.",
                    alert.Id);
            }
        }

        // Send grouped email notifications
        // for newly generated alerts.

        try
        {
            await SendEmailNotificationsAsync(
                newAlerts,
                locationLookup,
                disasterLookup);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Alerts were saved, but disaster alert email processing could not be completed.");
        }

        return newAlerts.Count;
    }

    // Group newly generated alerts by user
    // and send one email per eligible recipient.

    private async Task SendEmailNotificationsAsync(
        List<Alert> newAlerts,
        Dictionary<int, SavedLocation> locationLookup,
        Dictionary<int, DisasterEvent> disasterLookup)
    {
        var emailNotificationsEnabled =
            _configuration.GetValue<bool>(
                "DisasterAlerts:EmailNotificationsEnabled",
                true);

        if (!emailNotificationsEnabled)
        {
            return;
        }

        // Group alert information by location owner.

        var groupedAlerts =
            new Dictionary<
                string,
                List<DisasterAlertEmailItem>>();

        foreach (var alert in newAlerts)
        {
            if (!locationLookup.TryGetValue(
                    alert.SavedLocationId,
                    out var location))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(
                    location.UserId))
            {
                continue;
            }

            if (!disasterLookup.TryGetValue(
                    alert.DisasterEventId,
                    out var disaster))
            {
                continue;
            }

            var ownerId = location.UserId;

            if (!groupedAlerts.TryGetValue(
                    ownerId,
                    out var userAlerts))
            {
                userAlerts =
                    new List<DisasterAlertEmailItem>();

                groupedAlerts.Add(
                    ownerId,
                    userAlerts);
            }

            userAlerts.Add(
                new DisasterAlertEmailItem(
                    alert,
                    location,
                    disaster));
        }

        if (groupedAlerts.Count == 0)
        {
            return;
        }

        // Load eligible recipients in one query.

        var ownerIds = groupedAlerts.Keys.ToList();

        var recipients = await _context.Users
            .AsNoTracking()
            .Where(user =>
                ownerIds.Contains(user.Id) &&
                user.IsActive &&
                user.EmailConfirmed &&
                user.Email != null &&
                user.Email != "")
            .ToListAsync();

        // Send one email per recipient.

        foreach (var recipient in recipients)
        {
            if (!groupedAlerts.TryGetValue(
                    recipient.Id,
                    out var userAlerts) ||
                userAlerts.Count == 0)
            {
                continue;
            }

            try
            {
                using var timeout =
                    new CancellationTokenSource(
                        TimeSpan.FromSeconds(15));

                if (userAlerts.Count == 1)
                {
                    // Preserve the individual email
                    // format for a single alert.

                    var item = userAlerts[0];

                    await _alertEmailService
                        .SendAlertEmailAsync(
                            recipient,
                            item.Location,
                            item.Disaster,
                            item.Alert,
                            timeout.Token);
                }
                else
                {
                    // Send a single summary email
                    // containing multiple alerts.

                    await _alertEmailService
                        .SendGroupedAlertEmailAsync(
                            recipient,
                            userAlerts,
                            timeout.Token);
                }

                _logger.LogInformation(
                    "Disaster alert email accepted for user {UserId}, containing {AlertCount} new alert(s).",
                    recipient.Id,
                    userAlerts.Count);
            }
            catch (Exception exception)
            {
                // Email failures must not remove saved
                // alerts or affect other recipients.

                _logger.LogWarning(
                    exception,
                    "Disaster alerts were saved, but the email containing {AlertCount} alert(s) could not be sent to user {UserId}.",
                    userAlerts.Count,
                    recipient.Id);
            }
        }
    }

    // Get alerts belonging to a specific saved location
    // owned by the authenticated user.

    public async Task<List<Alert>> GetAlertsByLocationAsync(
        int locationId,
        string userId)
    {
        return await _context.Alerts
            .AsNoTracking()
            .Include(alert => alert.DisasterEvent)
            .Where(alert =>
                alert.SavedLocationId == locationId &&
                alert.SavedLocation != null &&
                alert.SavedLocation.UserId == userId)
            .OrderByDescending(alert =>
                alert.CreatedAt)
            .ToListAsync();
    }

    // Get the total number of unread alerts across
    // all saved locations belonging to the user.

    public async Task<int> GetUnreadCountAsync(
        string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException(
                "Invalid user ID.");
        }

        return await _context.Alerts
            .AsNoTracking()
            .CountAsync(alert =>
                !alert.IsRead &&
                alert.SavedLocation != null &&
                alert.SavedLocation.UserId == userId);
    }

    // Mark an alert as read and notify all active
    // connections belonging to the same user.

    public async Task<bool> MarkAsReadAsync(
        int alertId,
        string userId)
    {
        var alert = await _context.Alerts
            .Include(item => item.SavedLocation)
            .FirstOrDefaultAsync(item =>
                item.Id == alertId &&
                item.SavedLocation != null &&
                item.SavedLocation.UserId == userId);

        if (alert == null)
        {
            return false;
        }

        // Avoid unnecessary database updates.

        if (alert.IsRead)
        {
            return true;
        }

        alert.IsRead = true;

        await _context.SaveChangesAsync();

        // Notify the user's active browser sessions
        // that their unread alert count has changed.

        try
        {
            await _hubContext.Clients
                .User(userId)
                .SendAsync("UnreadAlertsChanged");
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Alert {AlertId} was marked as read, but the unread-count notification could not be sent.",
                alert.Id);
        }

        return true;
    }
}