
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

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
        var locations = await _locationService.GetAllAsync();
        return Ok(locations);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        if (id <= 0)
            return BadRequest("Invalid location ID.");

        var location = await _locationService.GetByIdAsync(id);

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

        var created = await _locationService.AddAsync(location);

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

        var location = await _locationService.UpdateAsync(
            id, updatedLocation);

        if (location == null)
            return NotFound();

        return Ok(location);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (id <= 0)
            return BadRequest("Invalid location ID.");

        var deleted = await _locationService.DeleteAsync(id);

        if (!deleted)
            return NotFound();

        return Ok(new
        {
            message = "Location deleted successfully."
        });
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
