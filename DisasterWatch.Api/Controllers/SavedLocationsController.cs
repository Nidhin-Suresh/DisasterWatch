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
        var location = await _locationService.GetByIdAsync(id);

        if (location == null)
            return NotFound();

        return Ok(location);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SavedLocation location)
    {
        if (location.Latitude < -90 || location.Latitude > 90 ||
            location.Longitude < -180 || location.Longitude > 180 ||
            location.AlertRadiusKm <= 0 ||
            string.IsNullOrWhiteSpace(location.Name))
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
        int id, SavedLocation updatedLocation)
    {
        if (updatedLocation.Latitude < -90 ||
            updatedLocation.Latitude > 90 ||
            updatedLocation.Longitude < -180 ||
            updatedLocation.Longitude > 180 ||
            updatedLocation.AlertRadiusKm <= 0 ||
            string.IsNullOrWhiteSpace(updatedLocation.Name))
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
        var deleted = await _locationService.DeleteAsync(id);

        if (!deleted)
            return NotFound();

        return Ok(new { message = "Location deleted successfully." });
    }
}