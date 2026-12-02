
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/nasaeonet")]
public class NasaEonetController : ControllerBase
{
    private readonly INasaEonetService _nasaEonetService;
    private readonly IDisasterEventService _disasterEventService;
    private readonly IAlertService _alertService;

    public NasaEonetController(
        INasaEonetService nasaEonetService,
        IDisasterEventService disasterEventService,
        IAlertService alertService)
    {
        _nasaEonetService = nasaEonetService;
        _disasterEventService = disasterEventService;
        _alertService = alertService;
    }

    [HttpPost("import")]
    public async Task<IActionResult> Import(
        CancellationToken cancellationToken)
    {
        var events = await _nasaEonetService.GetRecentDisastersAsync(
            cancellationToken);

        var importedCount =
            await _disasterEventService.ImportEventsAsync(events);

        var alertsGenerated =
            await _alertService.GenerateAlertsAsync();

        return Ok(new
        {
            message = "NASA EONET import completed.",
            totalFetched = events.Count,
            totalImported = importedCount,
            duplicatesSkipped = events.Count - importedCount,
            alertsGenerated
        });
    }
}
