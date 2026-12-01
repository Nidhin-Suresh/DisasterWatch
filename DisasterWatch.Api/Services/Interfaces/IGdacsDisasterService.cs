using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public interface IGdacsDisasterService
{
    Task<List<DisasterEvent>> GetRecentDisastersAsync(
        CancellationToken cancellationToken = default);
}