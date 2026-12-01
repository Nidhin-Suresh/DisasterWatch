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
        return await _context.SavedLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == id);
    }

    public async Task<SavedLocation> AddAsync(SavedLocation location)
    {
        await _context.SavedLocations.AddAsync(location);
        await _context.SaveChangesAsync();

        return location;
    }

    public async Task<SavedLocation?> UpdateAsync(
        int id, SavedLocation updatedLocation)
    {
        var location = await _context.SavedLocations.FindAsync(id);

        if (location == null)
            return null;

        location.Name = updatedLocation.Name;
        location.Latitude = updatedLocation.Latitude;
        location.Longitude = updatedLocation.Longitude;
        location.AlertRadiusKm = updatedLocation.AlertRadiusKm;

        await _context.SaveChangesAsync();

        return location;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var location = await _context.SavedLocations.FindAsync(id);

        if (location == null)
            return false;

        _context.SavedLocations.Remove(location);
        await _context.SaveChangesAsync();

        return true;
    }
}