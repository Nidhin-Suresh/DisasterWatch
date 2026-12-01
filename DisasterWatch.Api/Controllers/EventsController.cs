using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EventsController : ControllerBase
{
    private readonly IDisasterEventService _disasterEventService;

    public EventsController(IDisasterEventService disasterEventService)
    {
        _disasterEventService = disasterEventService;
    }

    // GET: api/events
    [HttpGet]
    public async Task<IActionResult> GetAllEvents()
    {
        var events = await _disasterEventService.GetAllEventsAsync();

        return Ok(events);
    }

    // GET: api/events/1
    [HttpGet("{id}")]
    public async Task<IActionResult> GetEventById(int id)
    {
        var disasterEvent = await _disasterEventService.GetEventByIdAsync(id);

        if (disasterEvent == null)
        {
            return NotFound(new { message = "Disaster event not found." });
        }

        return Ok(disasterEvent);
    }

    // POST: api/events
    [HttpPost]
    public async Task<IActionResult> AddEvent(DisasterEvent disasterEvent)
    {
        var createdEvent = await _disasterEventService.AddEventAsync(disasterEvent);

        return CreatedAtAction(
            nameof(GetEventById),
            new { id = createdEvent.Id },
            createdEvent);
    }


    // PUT: api/events/1
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateEvent(
        int id,
        DisasterEvent updatedEvent)
    {
        var result = await _disasterEventService.UpdateEventAsync(
            id,
            updatedEvent);

        if (result == null)
        {
            return NotFound(new
            {
                message = "Disaster event not found."
            });
        }

        return Ok(result);
    }

    // DELETE: api/events/1
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteEvent(int id)
    {
        var deleted = await _disasterEventService.DeleteEventAsync(id);

        if (!deleted)
        {
            return NotFound(new
            {
                message = "Disaster event not found."
            });
        }

        return Ok(new
        {
            message = "Disaster event deleted successfully."
        });
    }


}
