using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Calculator for task priority scores using configurable algorithms.
/// </summary>
public interface IPriorityCalculator
{
    /// <summary>
    /// Calculates the base priority score for a task (before multipliers).
    /// </summary>
    /// <param name="task">The task to score.</param>
    /// <param name="preferences">The user's preferences.</param>
    /// <returns>The base score (0-100).</returns>
    decimal CalculateBaseScore(RawTask task, UserPreferences preferences);

    /// <summary>
    /// Calculates the urgency multiplier based on deadline proximity.
    /// </summary>
    /// <param name="task">The task to evaluate.</param>
    /// <param name="deadline">The task deadline.</param>
    /// <returns>The urgency multiplier (0.5-3.0).</returns>
    decimal CalculateUrgencyMultiplier(RawTask task, DateTime? deadline);

    /// <summary>
    /// Calculates the context multiplier based on calendar and time-of-day.
    /// </summary>
    /// <param name="task">The task to evaluate.</param>
    /// <param name="calendarEvents">The user's calendar events.</param>
    /// <param name="workingHours">The user's working hours.</param>
    /// <returns>The context multiplier (0.8-1.5).</returns>
    decimal CalculateContextMultiplier(
        RawTask task,
        List<CalendarEvent> calendarEvents,
        WorkingHours workingHours);

    /// <summary>
    /// Calculates boost points from various factors.
    /// </summary>
    /// <param name="task">The task to evaluate.</param>
    /// <param name="preferences">The user's preferences.</param>
    /// <returns>The total boost points.</returns>
    decimal CalculateBoosts(RawTask task, UserPreferences preferences);

    /// <summary>
    /// Calculates penalty points from conflicts and constraints.
    /// </summary>
    /// <param name="task">The task to evaluate.</param>
    /// <param name="calendarEvents">The user's calendar events.</param>
    /// <param name="context">Additional context for penalties.</param>
    /// <returns>The total penalty points.</returns>
    decimal CalculatePenalties(
        RawTask task,
        List<CalendarEvent> calendarEvents,
        object? context = null);
}
