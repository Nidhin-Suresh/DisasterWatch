using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Services;

public class NearbyDisasterService : INearbyDisasterService
{
    private readonly DisasterWatchDbContext _context;

    public NearbyDisasterService(DisasterWatchDbContext context)
    {
        _context = context;
    }

    public async Task<List<DisasterEvent>> GetNearbyDisastersAsync(
        int locationId)
    {
        // Find the saved location
        var location = await _context.SavedLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == locationId);

        if (location == null)
        {
            return new List<DisasterEvent>();
        }

        // Retrieve disaster events
        var events = await _context.DisasterEvents
            .AsNoTracking()
            .ToListAsync();

        // Filter events based on distance
        var nearbyDisasters = events
            .Where(disaster =>
            {
                var distance = DistanceCalculator.CalculateDistanceKm(
                    location.Latitude,
                    location.Longitude,
                    disaster.Latitude,
                    disaster.Longitude);

                return distance <= location.AlertRadiusKm;
            })
            .ToList();

        return nearbyDisasters;
    }
}