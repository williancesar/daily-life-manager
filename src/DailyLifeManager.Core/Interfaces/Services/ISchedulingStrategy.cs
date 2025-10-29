using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Strategy pattern interface for different task scheduling approaches.
/// </summary>
public interface ISchedulingStrategy
{
    /// <summary>
    /// Applies the scheduling strategy to a list of prioritized tasks.
    /// </summary>
    /// <param name="tasks">The prioritized tasks to schedule.</param>
    /// <param name="workingHours">The user's working hours configuration.</param>
    /// <param name="calendarEvents">The user's calendar events for conflict detection.</param>
    /// <returns>The tasks with updated scheduling metadata.</returns>
    List<PrioritizedTask> ApplyStrategy(
        List<PrioritizedTask> tasks,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents);

    /// <summary>
    /// Gets the name of this scheduling strategy.
    /// </summary>
    /// <returns>The strategy name.</returns>
    string GetStrategyName();
}
