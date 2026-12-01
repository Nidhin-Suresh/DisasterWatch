using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public interface IUsgsEarthquakeService
{
    Task<List<DisasterEvent>> GetRecentEarthquakesAsync(
        CancellationToken cancellationToken = default);
}