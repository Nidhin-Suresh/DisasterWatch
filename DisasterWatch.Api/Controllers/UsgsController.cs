
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsgsController : ControllerBase
{
    private readonly IUsgsEarthquakeService _usgsService;
    private readonly IDisasterEventService _eventService;

    public UsgsController(
        IUsgsEarthquakeService usgsService,
        IDisasterEventService eventService)
    {
        _usgsService = usgsService;
        _eventService = eventService;
    }

    // POST: api/usgs/import
    [HttpPost("import")]
    public async Task<IActionResult> ImportEarthquakes(
        CancellationToken cancellationToken)
    {
        var earthquakes = await _usgsService
            .GetRecentEarthquakesAsync(cancellationToken);

        var importedCount = await _eventService
            .ImportEventsAsync(earthquakes);

        return Ok(new
        {
            message = "USGS earthquake import completed.",
            totalFetched = earthquakes.Count,
            totalImported = importedCount,
            duplicatesSkipped = earthquakes.Count - importedCount
        });
    }
}
