using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization.Strategies;

/// <summary>
/// Abstract base class for scheduling strategies providing common functionality.
/// </summary>
public abstract class SchedulingStrategyBase : ISchedulingStrategy
{
    protected readonly ILogger Logger;
    protected readonly ICalendarConflictDetector ConflictDetector;

    protected SchedulingStrategyBase(
        ILogger logger,
        ICalendarConflictDetector conflictDetector)
    {
        Logger = logger;
        ConflictDetector = conflictDetector;
    }

    /// <inheritdoc/>
    public abstract List<PrioritizedTask> ApplyStrategy(
        List<PrioritizedTask> tasks,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents);

    /// <inheritdoc/>
    public abstract string GetStrategyName();

    /// <summary>
    /// Finds the best available time slot for a task.
    /// </summary>
    protected async Task<TimeSlot?> FindBestSlotAsync(
        PrioritizedTask task,
        List<TimeSlot> availableSlots,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default)
    {
        var requiredDuration = task.EstimatedDuration ?? 30;

        // Filter slots that are large enough
        var suitableSlots = availableSlots
            .Where(slot => slot.Duration.TotalMinutes >= requiredDuration)
            .ToList();

        if (!suitableSlots.Any())
        {
            Logger.LogWarning(
                "No suitable slots found for task '{Title}' requiring {Duration} minutes",
                task.Title, requiredDuration);
            return null;
        }

        // Score each slot and pick the best one
        var scoredSlots = suitableSlots
            .Select(slot => new
            {
                Slot = slot,
                Score = ConflictDetector.CalculateAvailabilityScore(task, slot, calendarEvents)
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        var bestSlot = scoredSlots.First().Slot;

        Logger.LogDebug(
            "Selected slot {Start}-{End} for task '{Title}' (score: {Score})",
            bestSlot.Start, bestSlot.End, task.Title, scoredSlots.First().Score);

        return bestSlot;
    }

    /// <summary>
    /// Removes a scheduled slot from the available slots list.
    /// </summary>
    protected List<TimeSlot> UpdateAvailableSlots(
        List<TimeSlot> availableSlots,
        TimeSlot scheduledSlot,
        int taskDuration)
    {
        var updated = new List<TimeSlot>();
        var taskEnd = scheduledSlot.Start.AddMinutes(taskDuration);

        foreach (var slot in availableSlots)
        {
            // Slot is completely before the scheduled task
            if (slot.End <= scheduledSlot.Start)
            {
                updated.Add(slot);
                continue;
            }

            // Slot is completely after the scheduled task
            if (slot.Start >= taskEnd)
            {
                updated.Add(slot);
                continue;
            }

            // Slot overlaps - split it
            // Add the part before the task (if any)
            if (slot.Start < scheduledSlot.Start)
            {
                updated.Add(new TimeSlot
                {
                    Start = slot.Start,
                    End = scheduledSlot.Start,
                    IsAvailable = true,
                    ConflictingEvents = new List<string>()
                });
            }

            // Add the part after the task (if any)
            if (slot.End > taskEnd)
            {
                updated.Add(new TimeSlot
                {
                    Start = taskEnd,
                    End = slot.End,
                    IsAvailable = true,
                    ConflictingEvents = new List<string>()
                });
            }
        }

        return updated;
    }

    /// <summary>
    /// Gets all available slots for a specific date.
    /// </summary>
    protected async Task<List<TimeSlot>> GetAvailableSlotsForDateAsync(
        DateTime date,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default)
    {
        // Find slots with minimum 15 minutes duration
        return await ConflictDetector.FindAvailableTimeSlotsAsync(
            date,
            15, // Minimum slot duration
            calendarEvents,
            workingHours,
            cancellationToken);
    }
}
