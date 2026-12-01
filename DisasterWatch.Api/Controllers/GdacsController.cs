
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GdacsController : ControllerBase
{
    private readonly IGdacsDisasterService _gdacsService;
    private readonly IDisasterEventService _eventService;
    private readonly IAlertService _alertService;

    public GdacsController(
        IGdacsDisasterService gdacsService,
        IDisasterEventService eventService,
        IAlertService alertService)
    {
        _gdacsService = gdacsService;
        _eventService = eventService;
        _alertService = alertService;
    }

    [HttpPost("import")]
    public async Task<IActionResult> ImportDisasters(
        CancellationToken cancellationToken)
    {
        var disasters = await _gdacsService
            .GetRecentDisastersAsync(cancellationToken);

        var importedCount = await _eventService
            .ImportEventsAsync(disasters);

        var alertsGenerated = await _alertService
            .GenerateAlertsAsync();

        return Ok(new
        {
            message = "GDACS disaster import completed.",
            totalFetched = disasters.Count,
            totalImported = importedCount,
            duplicatesSkipped = disasters.Count - importedCount,
            alertsGenerated
        });
    }
}
