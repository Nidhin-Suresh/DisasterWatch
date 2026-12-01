using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public interface IDisasterEventService
{
    Task<List<DisasterEvent>> GetAllEventsAsync();

    Task<DisasterEvent?> GetEventByIdAsync(int id);

    Task<DisasterEvent> AddEventAsync(DisasterEvent disasterEvent);

    Task<DisasterEvent?> UpdateEventAsync(
    int id,
    DisasterEvent updatedEvent);

    Task<bool> DeleteEventAsync(int id);

    Task<int> ImportEventsAsync(List<DisasterEvent> events);
}
