using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Service for detecting and resolving calendar conflicts with tasks.
/// </summary>
public interface ICalendarConflictDetector
{
    /// <summary>
    /// Detects conflicts between tasks and calendar events.
    /// </summary>
    /// <param name="tasks">The tasks to check for conflicts.</param>
    /// <param name="calendarEvents">The calendar events to check against.</param>
    /// <param name="workingHours">The user's working hours.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A dictionary mapping task IDs to their conflicts.</returns>
    Task<Dictionary<Guid, List<CalendarEvent>>> DetectConflictsAsync(
        List<PrioritizedTask> tasks,
        List<CalendarEvent> calendarEvents,
        WorkingHours workingHours,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds available time slots for scheduling tasks.
    /// </summary>
    /// <param name="date">The date to find slots for.</param>
    /// <param name="duration">The required duration in minutes.</param>
    /// <param name="calendarEvents">The calendar events to avoid.</param>
    /// <param name="workingHours">The user's working hours.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A list of available time slots.</returns>
    Task<List<TimeSlot>> FindAvailableTimeSlotsAsync(
        DateTime date,
        int duration,
        List<CalendarEvent> calendarEvents,
        WorkingHours workingHours,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates an availability score for a task at a given time.
    /// </summary>
    /// <param name="task">The task to score.</param>
    /// <param name="proposedTime">The proposed time slot.</param>
    /// <param name="calendarEvents">The calendar events.</param>
    /// <returns>An availability score (0-1.0).</returns>
    decimal CalculateAvailabilityScore(
        PrioritizedTask task,
        TimeSlot proposedTime,
        List<CalendarEvent> calendarEvents);
}
