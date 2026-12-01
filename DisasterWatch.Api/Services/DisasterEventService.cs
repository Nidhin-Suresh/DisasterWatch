using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Services;

public class DisasterEventService : IDisasterEventService
{
    private readonly DisasterWatchDbContext _context;

    public DisasterEventService(DisasterWatchDbContext context)
    {
        _context = context;
    }

       public async Task<List<DisasterEvent>> GetAllEventsAsync()
    {
         var events = await _context.DisasterEvents
             .AsNoTracking()
            .ToListAsync();

         return events
            .OrderByDescending(e => e.OccurredAt)
            .ToList();
    }

    public async Task<DisasterEvent?> GetEventByIdAsync(int id)
    {
        return await _context.DisasterEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task<DisasterEvent> AddEventAsync(
        DisasterEvent disasterEvent)
    {
        await _context.DisasterEvents.AddAsync(disasterEvent);

        await _context.SaveChangesAsync();

        return disasterEvent;
    }


    public async Task<DisasterEvent?> UpdateEventAsync(
        int id,
        DisasterEvent updatedEvent)
    {
        var existingEvent = await _context.DisasterEvents
            .FirstOrDefaultAsync(e => e.Id == id);

        if (existingEvent == null)
        {
            return null;
        }

        existingEvent.Source = updatedEvent.Source;
        existingEvent.ExternalId = updatedEvent.ExternalId;
        existingEvent.Type = updatedEvent.Type;
        existingEvent.Title = updatedEvent.Title;
        existingEvent.Magnitude = updatedEvent.Magnitude;
        existingEvent.Latitude = updatedEvent.Latitude;
        existingEvent.Longitude = updatedEvent.Longitude;
        existingEvent.OccurredAt = updatedEvent.OccurredAt;
        existingEvent.Url = updatedEvent.Url;

        await _context.SaveChangesAsync();

        return existingEvent;
    }

    public async Task<bool> DeleteEventAsync(int id)
    {
        var existingEvent = await _context.DisasterEvents
            .FirstOrDefaultAsync(e => e.Id == id);

        if (existingEvent == null)
        {
            return false;
        }

        _context.DisasterEvents.Remove(existingEvent);

        await _context.SaveChangesAsync();

        return true;
    }


        public async Task<int> ImportEventsAsync(List<DisasterEvent> events)
        {
            if (events.Count == 0)
            {
                return 0;
            }

            // Identify the data source (USGS, GDACS, etc.)
            var source = events[0].Source;

            // Get all incoming external IDs
            var incomingIds = events
                .Select(e => e.ExternalId)
                .ToList();

            // Find records that already exist for this source
            var existingIds = await _context.DisasterEvents
                .AsNoTracking()
                .Where(e => e.Source == source &&
                            incomingIds.Contains(e.ExternalId))
                .Select(e => e.ExternalId)
                .ToListAsync();

            var existingIdSet = existingIds.ToHashSet();

            // Keep only new records
            var newEvents = events
                .Where(e => !existingIdSet.Contains(e.ExternalId))
                .ToList();

            if (newEvents.Count == 0)
            {
                return 0;
            }

            await _context.DisasterEvents.AddRangeAsync(newEvents);
            await _context.SaveChangesAsync();

            return newEvents.Count;
        }


}
