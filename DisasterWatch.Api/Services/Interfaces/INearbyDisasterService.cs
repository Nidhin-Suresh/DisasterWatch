using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public interface INearbyDisasterService
{
    Task<List<DisasterEvent>> GetNearbyDisastersAsync(int locationId);
}