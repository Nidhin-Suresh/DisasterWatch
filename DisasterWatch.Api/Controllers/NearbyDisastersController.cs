
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NearbyDisastersController : ControllerBase
{
    private readonly INearbyDisasterService _nearbyDisasterService;

    public NearbyDisastersController(
        INearbyDisasterService nearbyDisasterService)
    {
        _nearbyDisasterService = nearbyDisasterService;
    }

    [HttpGet("{locationId}")]
    public async Task<IActionResult> GetNearbyDisasters(int locationId)
    {
        if (locationId <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid location ID."
            });
        }

        var disasters = await _nearbyDisasterService
            .GetNearbyDisastersAsync(locationId);

        return Ok(new
        {
            locationId,
            totalNearbyDisasters = disasters.Count,
            disasters
        });
    }
}
