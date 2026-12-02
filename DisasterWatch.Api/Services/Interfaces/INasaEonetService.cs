using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public interface INasaEonetService
{
    Task<List<DisasterEvent>> GetRecentDisastersAsync(
        CancellationToken cancellationToken = default);
}
