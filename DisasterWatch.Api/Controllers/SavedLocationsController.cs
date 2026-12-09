
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DisasterWatch.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class SavedLocationsController : ControllerBase
{
    private readonly ISavedLocationService _locationService;

    public SavedLocationsController(
        ISavedLocationService locationService)
    {
        _locationService = locationService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var locations = await _locationService.GetAllAsync(userId);

        return Ok(locations);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        if (id <= 0)
            return BadRequest("Invalid location ID.");

        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var location = await _locationService.GetByIdAsync(
            id, userId);

        if (location == null)
            return NotFound();

        return Ok(location);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SavedLocation location)
    {
        if (!IsValidLocation(location))
        {
            return BadRequest("Invalid saved location details.");
        }

        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var created = await _locationService.AddAsync(
            location, userId);

        return CreatedAtAction(
            nameof(GetById),
            new { id = created.Id },
            created);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(
        int id,
        SavedLocation updatedLocation)
    {
        if (id <= 0)
            return BadRequest("Invalid location ID.");

        if (!IsValidLocation(updatedLocation))
        {
            return BadRequest("Invalid saved location details.");
        }

        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var location = await _locationService.UpdateAsync(
            id, updatedLocation, userId);

        if (location == null)
            return NotFound();

        return Ok(location);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (id <= 0)
            return BadRequest("Invalid location ID.");

        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var deleted = await _locationService.DeleteAsync(
            id, userId);

        if (!deleted)
            return NotFound();

        return Ok(new
        {
            message = "Location deleted successfully."
        });
    }

    private string? GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
    }

    private static bool IsValidLocation(SavedLocation location)
    {
        return location != null &&
               !string.IsNullOrWhiteSpace(location.Name) &&
               double.IsFinite(location.Latitude) &&
               location.Latitude >= -90 &&
               location.Latitude <= 90 &&
               double.IsFinite(location.Longitude) &&
               location.Longitude >= -180 &&
               location.Longitude <= 180 &&
               double.IsFinite(location.AlertRadiusKm) &&
               location.AlertRadiusKm > 0;
    }
}
