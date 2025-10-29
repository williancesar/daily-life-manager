namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Defines the source of a task.
/// </summary>
public enum TaskSource
{
    /// <summary>
    /// Task extracted from email.
    /// </summary>
    Email,

    /// <summary>
    /// Task extracted from calendar event.
    /// </summary>
    Calendar,

    /// <summary>
    /// Task extracted from notes.
    /// </summary>
    Note,

    /// <summary>
    /// Manually created task.
    /// </summary>
    Manual
}
