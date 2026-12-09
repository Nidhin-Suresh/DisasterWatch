
using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public interface ISavedLocationService
{
    Task<List<SavedLocation>> GetAllAsync(string userId);

    Task<SavedLocation?> GetByIdAsync(int id, string userId);

    Task<SavedLocation> AddAsync(
        SavedLocation location,
        string userId);

    Task<SavedLocation?> UpdateAsync(
        int id,
        SavedLocation updatedLocation,
        string userId);

    Task<bool> DeleteAsync(int id, string userId);
}
