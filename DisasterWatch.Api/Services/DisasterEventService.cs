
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
        ArgumentNullException.ThrowIfNull(disasterEvent);

        ValidateEvent(disasterEvent);

        var canonicalEvents = await _context.DisasterEvents
            .AsNoTracking()
            .Where(e => e.CanonicalEventId == null)
            .ToListAsync();

        disasterEvent.Source = disasterEvent.Source.Trim();
        disasterEvent.ExternalId = disasterEvent.ExternalId.Trim();
        disasterEvent.Type = disasterEvent.Type.Trim();
        disasterEvent.Title = disasterEvent.Title.Trim();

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
        if (id <= 0)
        {
            throw new ArgumentException("Invalid disaster event ID.");
        }

        ArgumentNullException.ThrowIfNull(updatedEvent);

        ValidateEvent(updatedEvent);

        var existingEvent = await _context.DisasterEvents
            .FirstOrDefaultAsync(e => e.Id == id);

        if (existingEvent == null)
        {
            return null;
        }

        existingEvent.Source = updatedEvent.Source.Trim();
        existingEvent.ExternalId = updatedEvent.ExternalId.Trim();
        existingEvent.Type = updatedEvent.Type.Trim();
        existingEvent.Title = updatedEvent.Title.Trim();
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
        if (id <= 0)
        {
            return false;
        }

        var existingEvent = await _context.DisasterEvents
            .FirstOrDefaultAsync(e => e.Id == id);

        if (existingEvent == null)
        {
            return false;
        }

        var linkedEvents = await _context.DisasterEvents
            .Where(e => e.CanonicalEventId == id)
            .OrderBy(e => e.Id)
            .ToListAsync();

        if (linkedEvents.Count > 0)
        {
            // Promote the oldest linked report to canonical.
            var promotedEvent = linkedEvents[0];

            promotedEvent.CanonicalEventId = null;

            // Redirect other linked reports to the promoted event.
            foreach (var linkedEvent in linkedEvents.Skip(1))
            {
                linkedEvent.CanonicalEventId = promotedEvent.Id;
            }

            // Preserve alerts where possible when changing the
            // canonical event referenced by existing alerts.
            var existingAlerts = await _context.Alerts
                .Where(a => a.DisasterEventId == id)
                .ToListAsync();

            foreach (var alert in existingAlerts)
            {
                var duplicateAlertExists = await _context.Alerts
                    .AnyAsync(a =>
                        a.SavedLocationId == alert.SavedLocationId &&
                        a.DisasterEventId == promotedEvent.Id);

                if (duplicateAlertExists)
                {
                    _context.Alerts.Remove(alert);
                }
                else
                {
                    alert.DisasterEventId = promotedEvent.Id;
                }
            }
        }

        _context.DisasterEvents.Remove(existingEvent);

        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<int> ImportEventsAsync(
        List<DisasterEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);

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
            .Select(e => (
                e.Source.ToUpperInvariant(),
                e.ExternalId.ToUpperInvariant()))
            .ToHashSet();

        var canonicalEvents = await _context.DisasterEvents
            .AsNoTracking()
            .Where(e => e.CanonicalEventId == null)
            .ToListAsync();

        var newCanonicalEvents = new List<DisasterEvent>();

        var pendingDuplicates =
            new List<(DisasterEvent Event, DisasterEvent CanonicalEvent)>();

        foreach (var incomingEvent in events)
        {
            if (incomingEvent == null ||
                !IsValidEvent(incomingEvent))
            {
                continue;
            }

            incomingEvent.Source = incomingEvent.Source.Trim();
            incomingEvent.ExternalId = incomingEvent.ExternalId.Trim();
            incomingEvent.Type = incomingEvent.Type.Trim();
            incomingEvent.Title = incomingEvent.Title.Trim();

            var key = (
                incomingEvent.Source.ToUpperInvariant(),
                incomingEvent.ExternalId.ToUpperInvariant());

            if (!existingKeys.Add(key))
            {
                continue;
            }

            var matchingEvent = FindCanonicalEvent(
                incomingEvent,
                canonicalEvents);

            if (matchingEvent != null)
            {
                pendingDuplicates.Add((incomingEvent, matchingEvent));
            }
            else
            {
                newCanonicalEvents.Add(incomingEvent);
                canonicalEvents.Add(incomingEvent);
            }
        }

        // Save canonical events first so they receive database IDs.
        if (newCanonicalEvents.Count > 0)
        {
            await _context.DisasterEvents.AddRangeAsync(
                newCanonicalEvents);

            await _context.SaveChangesAsync();
        }

        // Now link duplicate reports using valid database IDs.
        var newDuplicateEvents = new List<DisasterEvent>();

        foreach (var pending in pendingDuplicates)
        {
            pending.Event.CanonicalEventId = pending.CanonicalEvent.Id;
            newDuplicateEvents.Add(pending.Event);
        }

        if (newDuplicateEvents.Count > 0)
        {
            await _context.DisasterEvents.AddRangeAsync(
                newDuplicateEvents);

            await _context.SaveChangesAsync();
        }

        return newCanonicalEvents.Count + newDuplicateEvents.Count;
    }

    private async Task ReconcileExistingEventsAsync()
    {
        var existingEvents = await _context.DisasterEvents
            .OrderBy(e => e.Id)
            .ToListAsync();

        var canonicalEvents = existingEvents
            .Where(e => e.CanonicalEventId == null)
            .ToList();

        var changesMade = false;

        foreach (var currentEvent in existingEvents)
        {
            if (currentEvent.CanonicalEventId != null)
            {
                continue;
            }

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
            .Where(candidate =>
                !string.Equals(
                    candidate.Source,
                    incomingEvent.Source,
                    StringComparison.OrdinalIgnoreCase))

            .Where(candidate =>
                string.Equals(
                    candidate.Type,
                    incomingEvent.Type,
                    StringComparison.OrdinalIgnoreCase))

            .Where(candidate =>
                Math.Abs(
                    (candidate.OccurredAt -
                     incomingEvent.OccurredAt).TotalHours)
                <= DuplicateTimeWindowHours)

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

            .OrderBy(candidate => candidate.Distance)

            .Select(candidate => candidate.Event)

            .FirstOrDefault();
    }

    private static void ValidateEvent(DisasterEvent disasterEvent)
    {
        if (!IsValidEvent(disasterEvent))
        {
            throw new ArgumentException(
                "Invalid disaster event details.");
        }
    }

    private static bool IsValidEvent(DisasterEvent disasterEvent)
    {
        return
            !string.IsNullOrWhiteSpace(disasterEvent.Source) &&
            !string.IsNullOrWhiteSpace(disasterEvent.ExternalId) &&
            !string.IsNullOrWhiteSpace(disasterEvent.Type) &&
            !string.IsNullOrWhiteSpace(disasterEvent.Title) &&
            double.IsFinite(disasterEvent.Latitude) &&
            disasterEvent.Latitude >= -90 &&
            disasterEvent.Latitude <= 90 &&
            double.IsFinite(disasterEvent.Longitude) &&
            disasterEvent.Longitude >= -180 &&
            disasterEvent.Longitude <= 180 &&
            (!disasterEvent.Magnitude.HasValue ||
             (double.IsFinite(disasterEvent.Magnitude.Value) &&
              disasterEvent.Magnitude.Value >= 0)) &&
            disasterEvent.OccurredAt != default;
    }
}
