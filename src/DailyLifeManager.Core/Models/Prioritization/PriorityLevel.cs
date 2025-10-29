namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Defines the priority levels for tasks after prioritization.
/// </summary>
public enum PriorityLevel
{
    /// <summary>
    /// Low priority tasks (score 0-25).
    /// </summary>
    Low = 1,

    /// <summary>
    /// Medium priority tasks (score 25-50).
    /// </summary>
    Medium = 2,

    /// <summary>
    /// High priority tasks (score 50-75).
    /// </summary>
    High = 3,

    /// <summary>
    /// Critical priority tasks (score 75-100).
    /// </summary>
    Critical = 4
}
