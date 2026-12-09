using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DisasterWatch.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class AlertsController : ControllerBase
{
    private readonly IAlertService _alertService;

    public AlertsController(IAlertService alertService)
    {
        _alertService = alertService;
    }

    // Generate alerts only for the authenticated user's locations.
    [HttpPost("generate")]
    public async Task<IActionResult> GenerateAlerts()
    {
        var userId = GetUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var totalGenerated =
            await _alertService.GenerateAlertsForUserAsync(userId);

        return Ok(new
        {
            message = "Alert generation completed.",
            totalGenerated
        });
    }

    // Get the total unread alert count across all saved locations
    // belonging to the authenticated user.
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var userId = GetUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var unreadCount =
            await _alertService.GetUnreadCountAsync(userId);

        return Ok(new
        {
            unreadCount
        });
    }

    // Get alerts belonging to one of the user's saved locations.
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

        var userId = GetUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var alerts = await _alertService
            .GetAlertsByLocationAsync(locationId, userId);

        return Ok(new
        {
            locationId,
            totalAlerts = alerts.Count,
            unreadAlerts = alerts.Count(a => !a.IsRead),
            alerts
        });
    }

    // Mark only the authenticated user's alert as read.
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

        var userId = GetUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var result = await _alertService
            .MarkAsReadAsync(alertId, userId);

        if (!result)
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

    private string? GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
    }
}