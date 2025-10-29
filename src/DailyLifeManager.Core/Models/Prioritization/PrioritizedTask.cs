namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Represents a task that has been prioritized and analyzed.
/// Extends RawTask with prioritization scoring and scheduling information.
/// </summary>
public sealed class PrioritizedTask : RawTask
{
    /// <summary>
    /// Gets or sets the final priority score (0-100).
    /// </summary>
    public required decimal FinalScore { get; init; }

    /// <summary>
    /// Gets or sets the priority level derived from the score.
    /// </summary>
    public required PriorityLevel PriorityLevel { get; init; }

    /// <summary>
    /// Gets or sets the scheduling metadata for this task.
    /// </summary>
    public SchedulingMetadata? SchedulingMetadata { get; init; }

    /// <summary>
    /// Gets or sets the detailed scoring breakdown.
    /// </summary>
    public required ScoringBreakdown ScoringBreakdown { get; init; }

    /// <summary>
    /// Gets or sets the human-readable explanation of why this task received its priority.
    /// </summary>
    public required string Explanation { get; init; }
}
