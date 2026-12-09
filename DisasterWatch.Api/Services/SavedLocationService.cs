using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using DisasterWatch.Api.Hubs;

namespace DisasterWatch.Api.Services;

public class SavedLocationService : ISavedLocationService
{
    private readonly DisasterWatchDbContext _context;

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly IHubContext<NotificationHub> _hubContext;

    private readonly ILogger<SavedLocationService> _logger;

    public SavedLocationService(
        DisasterWatchDbContext context,
        IServiceScopeFactory scopeFactory,
        IHubContext<NotificationHub> hubContext,
        ILogger<SavedLocationService> logger)
    {
        _context = context;
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _logger = logger;
    }

    // Get all saved locations belonging to the user.
    public async Task<List<SavedLocation>> GetAllAsync(
        string userId)
    {
        return await _context.SavedLocations
            .AsNoTracking()
            .Where(l => l.UserId == userId)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();
    }

    // Get a specific saved location.
    public async Task<SavedLocation?> GetByIdAsync(
        int id,
        string userId)
    {
        if (id <= 0)
        {
            return null;
        }

        return await _context.SavedLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                l => l.Id == id && l.UserId == userId);
    }

    // Add a new saved location.
    public async Task<SavedLocation> AddAsync(
        SavedLocation location,
        string userId)
    {
        ArgumentNullException.ThrowIfNull(location);

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("Invalid user ID.");
        }

        ValidateLocation(location);

        location.Name = location.Name.Trim();

        // Always assign ownership from the authenticated user.
        location.UserId = userId;

        await _context.SavedLocations.AddAsync(location);

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Saved location {LocationId} created.",
            location.Id);

        // Immediately check existing disaster events.
        await GenerateLocationAlertsAsync(
            userId,
            location.Id);

        return location;
    }

    // Update an existing saved location.
    public async Task<SavedLocation?> UpdateAsync(
        int id,
        SavedLocation updatedLocation,
        string userId)
    {
        if (id <= 0)
        {
            return null;
        }

        ArgumentNullException.ThrowIfNull(updatedLocation);

        ValidateLocation(updatedLocation);

        var location = await _context.SavedLocations
            .FirstOrDefaultAsync(
                l => l.Id == id && l.UserId == userId);

        if (location == null)
        {
            return null;
        }

        location.Name = updatedLocation.Name.Trim();

        location.Latitude = updatedLocation.Latitude;

        location.Longitude = updatedLocation.Longitude;

        location.AlertRadiusKm =
            updatedLocation.AlertRadiusKm;

        // Do not allow ownership to be changed.

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Saved location {LocationId} updated.",
            location.Id);

        // Immediately check existing disaster events
        // using the updated coordinates and alert radius.
        await GenerateLocationAlertsAsync(
            userId,
            location.Id);

        return location;
    }

    // Delete a saved location.
    public async Task<bool> DeleteAsync(
        int id,
        string userId)
    {
        if (id <= 0)
        {
            return false;
        }

        var location = await _context.SavedLocations
            .FirstOrDefaultAsync(
                l => l.Id == id && l.UserId == userId);

        if (location == null)
        {
            return false;
        }

        _context.SavedLocations.Remove(location);

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Saved location {LocationId} deleted.",
            id);

        // Refresh the unread badge because associated
        // alerts may have been removed by cascade deletion.
        await NotifyUnreadCountChangedAsync(userId);

        return true;
    }

    // Generate alerts after creating or updating a location.
    private async Task GenerateLocationAlertsAsync(
        string userId,
        int locationId)
    {
        try
        {
            // Use a separate scope for alert generation.
            using var scope = _scopeFactory.CreateScope();

            var alertService = scope.ServiceProvider
                .GetRequiredService<IAlertService>();

            var generatedCount = await alertService
                .GenerateAlertsForUserAsync(userId);

            _logger.LogInformation(
                "Alert generation after saving location {LocationId} completed. Generated {GeneratedCount} alerts.",
                locationId,
                generatedCount);
        }
        catch (Exception exception)
        {
            // The location has already been saved.
            // Do not report the location save as failed
            // because alert generation encountered an error.

            _logger.LogError(
                exception,
                "Location {LocationId} was saved, but immediate alert generation failed.",
                locationId);
        }

        await NotifyUnreadCountChangedAsync(userId);
    }

    // Notify the user's connected browser sessions
    // to retrieve the latest unread alert count.
    private async Task NotifyUnreadCountChangedAsync(
        string userId)
    {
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
                "Unable to send unread alert count update.");
        }
    }

    // Validate saved location details.
    private static void ValidateLocation(
        SavedLocation location)
    {
        if (string.IsNullOrWhiteSpace(location.Name) ||
            !double.IsFinite(location.Latitude) ||
            location.Latitude < -90 ||
            location.Latitude > 90 ||
            !double.IsFinite(location.Longitude) ||
            location.Longitude < -180 ||
            location.Longitude > 180 ||
            !double.IsFinite(location.AlertRadiusKm) ||
            location.AlertRadiusKm <= 0)
        {
            throw new ArgumentException(
                "Invalid saved location details.");
        }
    }
}