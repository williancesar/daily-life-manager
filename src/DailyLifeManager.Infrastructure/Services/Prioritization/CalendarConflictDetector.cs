using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization;

/// <summary>
/// Implementation of calendar conflict detection service.
/// </summary>
public sealed class CalendarConflictDetector : ICalendarConflictDetector
{
    private readonly ILogger<CalendarConflictDetector> _logger;

    public CalendarConflictDetector(ILogger<CalendarConflictDetector> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task<Dictionary<Guid, List<CalendarEvent>>> DetectConflictsAsync(
        List<PrioritizedTask> tasks,
        List<CalendarEvent> calendarEvents,
        WorkingHours workingHours,
        CancellationToken cancellationToken = default)
    {
        var conflicts = new Dictionary<Guid, List<CalendarEvent>>();

        foreach (var task in tasks)
        {
            // Only check tasks with suggested time slots
            if (task.SchedulingMetadata?.SuggestedTimeSlot == null)
            {
                continue;
            }

            var slot = task.SchedulingMetadata.SuggestedTimeSlot;
            var conflictingEvents = calendarEvents
                .Where(e => IsTimeOverlapping(slot.Start, slot.End, e.StartTime, e.EndTime))
                .ToList();

            if (conflictingEvents.Any())
            {
                conflicts[task.Id] = conflictingEvents;
                _logger.LogDebug(
                    "Task '{Title}' has {Count} conflicts",
                    task.Title, conflictingEvents.Count);
            }
        }

        _logger.LogInformation(
            "Detected conflicts for {Count} out of {Total} tasks",
            conflicts.Count, tasks.Count);

        return Task.FromResult(conflicts);
    }

    /// <inheritdoc/>
    public Task<List<TimeSlot>> FindAvailableTimeSlotsAsync(
        DateTime date,
        int duration,
        List<CalendarEvent> calendarEvents,
        WorkingHours workingHours,
        CancellationToken cancellationToken = default)
    {
        var slots = new List<TimeSlot>();

        // Get working hours for the specified date
        var (workStart, workEnd) = GetWorkingHoursForDate(date, workingHours);

        // Get events for this day
        var dayEvents = calendarEvents
            .Where(e => e.StartTime.Date == date.Date)
            .OrderBy(e => e.StartTime)
            .ToList();

        // Build list of busy periods (events + breaks)
        var busyPeriods = BuildBusyPeriods(date, dayEvents, workingHours.BreakPeriods);

        // Find gaps in the schedule
        var currentTime = workStart;
        foreach (var busy in busyPeriods)
        {
            // Check if there's a gap before this busy period
            if (currentTime < busy.Start)
            {
                var gapDuration = (busy.Start - currentTime).TotalMinutes;
                if (gapDuration >= duration)
                {
                    slots.Add(new TimeSlot
                    {
                        Start = currentTime,
                        End = busy.Start,
                        IsAvailable = true,
                        ConflictingEvents = new List<string>()
                    });

                    _logger.LogDebug(
                        "Found available slot: {Start} - {End} ({Duration} minutes)",
                        currentTime, busy.Start, gapDuration);
                }
            }

            currentTime = busy.End > currentTime ? busy.End : currentTime;
        }

        // Check for gap at end of day
        if (currentTime < workEnd)
        {
            var gapDuration = (workEnd - currentTime).TotalMinutes;
            if (gapDuration >= duration)
            {
                slots.Add(new TimeSlot
                {
                    Start = currentTime,
                    End = workEnd,
                    IsAvailable = true,
                    ConflictingEvents = new List<string>()
                });
            }
        }

        _logger.LogInformation(
            "Found {Count} available slots of at least {Duration} minutes on {Date}",
            slots.Count, duration, date.ToShortDateString());

        return Task.FromResult(slots);
    }

    /// <inheritdoc/>
    public decimal CalculateAvailabilityScore(
        PrioritizedTask task,
        TimeSlot proposedTime,
        List<CalendarEvent> calendarEvents)
    {
        // Start with perfect score
        decimal score = 1.0m;

        // Check for conflicts
        var conflicts = calendarEvents
            .Where(e => IsTimeOverlapping(
                proposedTime.Start, proposedTime.End,
                e.StartTime, e.EndTime))
            .ToList();

        if (conflicts.Any())
        {
            // Reduce score based on conflict severity
            foreach (var conflict in conflicts)
            {
                var overlapMinutes = CalculateOverlapMinutes(
                    proposedTime.Start, proposedTime.End,
                    conflict.StartTime, conflict.EndTime);

                var overlapRatio = (decimal)(overlapMinutes / proposedTime.Duration.TotalMinutes);

                // Mandatory events reduce score more
                var penalty = conflict.IsMandatory ? overlapRatio * 0.5m : overlapRatio * 0.3m;
                score -= penalty;
            }
        }

        // Check for back-to-back scheduling (less than 15 minutes buffer)
        var hasBackToBackBefore = calendarEvents.Any(e =>
            Math.Abs((e.EndTime - proposedTime.Start).TotalMinutes) < 15);
        var hasBackToBackAfter = calendarEvents.Any(e =>
            Math.Abs((proposedTime.End - e.StartTime).TotalMinutes) < 15);

        if (hasBackToBackBefore || hasBackToBackAfter)
        {
            score -= 0.1m; // Small penalty for back-to-back scheduling
        }

        // Ensure score is between 0 and 1
        score = Math.Max(0m, Math.Min(1.0m, score));

        _logger.LogDebug(
            "Availability score for slot {Start}-{End}: {Score}",
            proposedTime.Start, proposedTime.End, score);

        return score;
    }

    #region Private Helper Methods

    private static (DateTime start, DateTime end) GetWorkingHoursForDate(
        DateTime date,
        WorkingHours workingHours)
    {
        var dayName = date.DayOfWeek.ToString();

        // Check for custom hours for this day
        if (workingHours.CustomHours.TryGetValue(dayName, out var customHours))
        {
            return (
                ParseTimeString(date, customHours.Start),
                ParseTimeString(date, customHours.End)
            );
        }

        // Use default hours
        return (
            ParseTimeString(date, workingHours.DefaultStart),
            ParseTimeString(date, workingHours.DefaultEnd)
        );
    }

    private static DateTime ParseTimeString(DateTime date, string timeString)
    {
        var parts = timeString.Split(':');
        if (parts.Length != 2)
        {
            throw new ArgumentException($"Invalid time format: {timeString}");
        }

        var hour = int.Parse(parts[0]);
        var minute = int.Parse(parts[1]);

        return new DateTime(date.Year, date.Month, date.Day, hour, minute, 0);
    }

    private static List<TimeSlot> BuildBusyPeriods(
        DateTime date,
        List<CalendarEvent> events,
        List<WorkingHours.TimeWindow> breakPeriods)
    {
        var busyPeriods = new List<TimeSlot>();

        // Add calendar events
        foreach (var evt in events)
        {
            busyPeriods.Add(new TimeSlot
            {
                Start = evt.StartTime,
                End = evt.EndTime,
                IsAvailable = false,
                ConflictingEvents = new List<string> { evt.Title }
            });
        }

        // Add break periods
        foreach (var breakPeriod in breakPeriods)
        {
            var breakStart = ParseTimeString(date, breakPeriod.Start);
            var breakEnd = ParseTimeString(date, breakPeriod.End);

            busyPeriods.Add(new TimeSlot
            {
                Start = breakStart,
                End = breakEnd,
                IsAvailable = false,
                ConflictingEvents = new List<string> { "Break" }
            });
        }

        // Sort by start time and merge overlapping periods
        return MergeBusyPeriods(busyPeriods.OrderBy(p => p.Start).ToList());
    }

    private static List<TimeSlot> MergeBusyPeriods(List<TimeSlot> periods)
    {
        if (!periods.Any())
        {
            return periods;
        }

        var merged = new List<TimeSlot>();
        var current = periods[0];

        for (int i = 1; i < periods.Count; i++)
        {
            var next = periods[i];

            if (current.End >= next.Start)
            {
                // Overlapping or adjacent - merge them
                var mergedEvents = current.ConflictingEvents.Concat(next.ConflictingEvents).ToList();
                current = new TimeSlot
                {
                    Start = current.Start,
                    End = current.End > next.End ? current.End : next.End,
                    IsAvailable = false,
                    ConflictingEvents = mergedEvents
                };
            }
            else
            {
                // No overlap - add current and move to next
                merged.Add(current);
                current = next;
            }
        }

        merged.Add(current);
        return merged;
    }

    private static bool IsTimeOverlapping(
        DateTime start1, DateTime end1,
        DateTime start2, DateTime end2)
    {
        return start1 < end2 && start2 < end1;
    }

    private static double CalculateOverlapMinutes(
        DateTime start1, DateTime end1,
        DateTime start2, DateTime end2)
    {
        var overlapStart = start1 > start2 ? start1 : start2;
        var overlapEnd = end1 < end2 ? end1 : end2;

        if (overlapEnd <= overlapStart)
        {
            return 0;
        }

        return (overlapEnd - overlapStart).TotalMinutes;
    }

    #endregion
}
