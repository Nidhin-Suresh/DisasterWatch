
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AlertsController : ControllerBase
{
    private readonly IAlertService _alertService;

    public AlertsController(IAlertService alertService)
    {
        _alertService = alertService;
    }

    // Generate alerts for all saved locations.
    [HttpPost("generate")]
    public async Task<IActionResult> GenerateAlerts()
    {
        var totalGenerated =
            await _alertService.GenerateAlertsAsync();

        return Ok(new
        {
            message = "Alert generation completed.",
            totalGenerated
        });
    }

    // Get alerts for a specific saved location.
    [HttpGet("location/{locationId}")]
    public async Task<IActionResult> GetAlerts(int locationId)
    {
        if (locationId <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid location ID."
            });
        }

        var alerts = await _alertService
            .GetAlertsByLocationAsync(locationId);

        return Ok(new
        {
            locationId,
            totalAlerts = alerts.Count,
            unreadAlerts = alerts.Count(a => !a.IsRead),
            alerts
        });
    }

    // Mark an alert as read.
    [HttpPut("{alertId}/read")]
    public async Task<IActionResult> MarkAsRead(int alertId)
    {
        if (alertId <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid alert ID."
            });
        }

        var success =
            await _alertService.MarkAsReadAsync(alertId);

        if (!success)
        {
            return NotFound(new
            {
                message = "Alert not found."
            });
        }

        return Ok(new
        {
            message = "Alert marked as read."
        });
    }
}
