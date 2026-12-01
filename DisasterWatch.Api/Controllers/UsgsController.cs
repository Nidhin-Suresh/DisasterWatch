
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsgsController : ControllerBase
{
    private readonly IUsgsEarthquakeService _usgsService;
    private readonly IDisasterEventService _eventService;
    private readonly IAlertService _alertService;

    public UsgsController(
        IUsgsEarthquakeService usgsService,
        IDisasterEventService eventService,
        IAlertService alertService)
    {
        _usgsService = usgsService;
        _eventService = eventService;
        _alertService = alertService;
    }

    [HttpPost("import")]
    public async Task<IActionResult> ImportEarthquakes(
        CancellationToken cancellationToken)
    {
        var earthquakes = await _usgsService
            .GetRecentEarthquakesAsync(cancellationToken);

        var importedCount = await _eventService
            .ImportEventsAsync(earthquakes);

        var alertsGenerated = await _alertService
            .GenerateAlertsAsync();

        return Ok(new
        {
            message = "USGS earthquake import completed.",
            totalFetched = earthquakes.Count,
            totalImported = importedCount,
            duplicatesSkipped = earthquakes.Count - importedCount,
            alertsGenerated
        });
    }
}
