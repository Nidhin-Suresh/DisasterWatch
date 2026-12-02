
using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Services;

public class DisasterEventService : IDisasterEventService
{
    private readonly DisasterWatchDbContext _context;

    private const double DuplicateDistanceKm = 50;
    private const double DuplicateTimeWindowHours = 2;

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
        var canonicalEvents = await _context.DisasterEvents
            .AsNoTracking()
            .Where(e => e.CanonicalEventId == null)
            .ToListAsync();

        disasterEvent.CanonicalEventId =
            FindCanonicalEvent(disasterEvent, canonicalEvents)?.Id;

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

    public async Task<int> ImportEventsAsync(
        List<DisasterEvent> events)
    {
        // First reconcile records that were imported previously.
        await ReconcileExistingEventsAsync();

        if (events.Count == 0)
        {
            return 0;
        }

        var existingRecords = await _context.DisasterEvents
            .AsNoTracking()
            .Select(e => new
            {
                e.Source,
                e.ExternalId
            })
            .ToListAsync();

        var existingKeys = existingRecords
            .Select(e => (e.Source, e.ExternalId))
            .ToHashSet();

        var canonicalEvents = await _context.DisasterEvents
            .AsNoTracking()
            .Where(e => e.CanonicalEventId == null)
            .ToListAsync();

        var newEvents = new List<DisasterEvent>();

        foreach (var incomingEvent in events)
        {
            var key = (
                incomingEvent.Source,
                incomingEvent.ExternalId
            );

            // Avoid importing the same source record again.
            if (!existingKeys.Add(key))
            {
                continue;
            }

            var matchingEvent = FindCanonicalEvent(
                incomingEvent,
                canonicalEvents);

            if (matchingEvent != null)
            {
                incomingEvent.CanonicalEventId = matchingEvent.Id;
            }
            else
            {
                // Make this event available as a possible canonical
                // match for another event in the same import batch.
                canonicalEvents.Add(incomingEvent);
            }

            newEvents.Add(incomingEvent);
        }

        if (newEvents.Count == 0)
        {
            return 0;
        }

        await _context.DisasterEvents.AddRangeAsync(newEvents);
        await _context.SaveChangesAsync();

        return newEvents.Count;
    }

    private async Task ReconcileExistingEventsAsync()
    {
        // Load existing records in ID order.
        var existingEvents = await _context.DisasterEvents
            .OrderBy(e => e.Id)
            .ToListAsync();

        // Keep track of records that can act as canonical events.
        var canonicalEvents = existingEvents
            .Where(e => e.CanonicalEventId == null)
            .ToList();

        var changesMade = false;

        foreach (var currentEvent in existingEvents)
        {
            // Already linked reports do not need reconciliation.
            if (currentEvent.CanonicalEventId != null)
            {
                continue;
            }

            // Only consider earlier canonical records.
            // This prevents circular references and duplicate chains.
            var candidates = canonicalEvents
                .Where(e => e.Id < currentEvent.Id)
                .ToList();

            var matchingEvent = FindCanonicalEvent(
                currentEvent,
                candidates);

            if (matchingEvent != null)
            {
                currentEvent.CanonicalEventId = matchingEvent.Id;
                changesMade = true;
            }
        }

        if (changesMade)
        {
            await _context.SaveChangesAsync();
        }
    }

    private static DisasterEvent? FindCanonicalEvent(
        DisasterEvent incomingEvent,
        List<DisasterEvent> canonicalEvents)
    {
        return canonicalEvents

            // Reports must come from different sources.
            .Where(candidate =>
                !string.Equals(
                    candidate.Source,
                    incomingEvent.Source,
                    StringComparison.OrdinalIgnoreCase))

            // Disaster types must match.
            .Where(candidate =>
                string.Equals(
                    candidate.Type,
                    incomingEvent.Type,
                    StringComparison.OrdinalIgnoreCase))

            // Occurrence times must be within two hours.
            .Where(candidate =>
                Math.Abs(
                    (candidate.OccurredAt -
                     incomingEvent.OccurredAt).TotalHours
                ) <= DuplicateTimeWindowHours)

            // Locations must be within 50 kilometres.
            .Select(candidate => new
            {
                Event = candidate,
                Distance = DistanceCalculator.CalculateDistanceKm(
                    incomingEvent.Latitude,
                    incomingEvent.Longitude,
                    candidate.Latitude,
                    candidate.Longitude)
            })

            .Where(candidate =>
                candidate.Distance <= DuplicateDistanceKm)

            // Choose the closest matching event.
            .OrderBy(candidate => candidate.Distance)

            .Select(candidate => candidate.Event)

            .FirstOrDefault();
    }
}
