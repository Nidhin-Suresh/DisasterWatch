
using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Services;

public class SavedLocationService : ISavedLocationService
{
    private readonly DisasterWatchDbContext _context;

    public SavedLocationService(DisasterWatchDbContext context)
    {
        _context = context;
    }

    public async Task<List<SavedLocation>> GetAllAsync()
    {
        return await _context.SavedLocations
            .AsNoTracking()
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();
    }

    public async Task<SavedLocation?> GetByIdAsync(int id)
    {
        if (id <= 0)
        {
            return null;
        }

        return await _context.SavedLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == id);
    }

    public async Task<SavedLocation> AddAsync(SavedLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        ValidateLocation(location);

        location.Name = location.Name.Trim();

        await _context.SavedLocations.AddAsync(location);
        await _context.SaveChangesAsync();

        return location;
    }

    public async Task<SavedLocation?> UpdateAsync(
        int id,
        SavedLocation updatedLocation)
    {
        if (id <= 0)
        {
            return null;
        }

        ArgumentNullException.ThrowIfNull(updatedLocation);

        ValidateLocation(updatedLocation);

        var location = await _context.SavedLocations.FindAsync(id);

        if (location == null)
        {
            return null;
        }

        location.Name = updatedLocation.Name.Trim();
        location.Latitude = updatedLocation.Latitude;
        location.Longitude = updatedLocation.Longitude;
        location.AlertRadiusKm = updatedLocation.AlertRadiusKm;

        await _context.SaveChangesAsync();

        return location;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
        {
            return false;
        }

        var location = await _context.SavedLocations.FindAsync(id);

        if (location == null)
        {
            return false;
        }

        _context.SavedLocations.Remove(location);

        await _context.SaveChangesAsync();

        return true;
    }

    private static void ValidateLocation(SavedLocation location)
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
