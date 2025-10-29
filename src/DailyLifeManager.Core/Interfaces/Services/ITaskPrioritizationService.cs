using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Service for prioritizing tasks based on user preferences and context.
/// </summary>
public interface ITaskPrioritizationService
{
    /// <summary>
    /// Prioritizes a collection of tasks based on user preferences and calendar context.
    /// </summary>
    /// <param name="tasks">The raw tasks to prioritize.</param>
    /// <param name="preferences">The user's preferences.</param>
    /// <param name="calendarEvents">The user's calendar events for conflict detection.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A list of prioritized tasks ordered by final score.</returns>
    Task<List<PrioritizedTask>> PrioritizeTasksAsync(
        List<RawTask> tasks,
        UserPreferences preferences,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates the priority score for a single task.
    /// </summary>
    /// <param name="task">The task to score.</param>
    /// <param name="preferences">The user's preferences.</param>
    /// <param name="calendarEvents">The user's calendar events.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The scoring breakdown for the task.</returns>
    Task<ScoringBreakdown> CalculatePriorityScoreAsync(
        RawTask task,
        UserPreferences preferences,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies a scheduling strategy to a list of prioritized tasks.
    /// </summary>
    /// <param name="tasks">The prioritized tasks to schedule.</param>
    /// <param name="strategy">The scheduling strategy to apply.</param>
    /// <param name="workingHours">The user's working hours.</param>
    /// <param name="calendarEvents">The user's calendar events.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The tasks with updated scheduling metadata.</returns>
    Task<List<PrioritizedTask>> ApplySchedulingStrategyAsync(
        List<PrioritizedTask> tasks,
        SchedulingStrategy strategy,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default);
}
