using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public interface ISavedLocationService
{
    Task<List<SavedLocation>> GetAllAsync();
    Task<SavedLocation?> GetByIdAsync(int id);
    Task<SavedLocation> AddAsync(SavedLocation location);
    Task<SavedLocation?> UpdateAsync(int id, SavedLocation updatedLocation);
    Task<bool> DeleteAsync(int id);
}