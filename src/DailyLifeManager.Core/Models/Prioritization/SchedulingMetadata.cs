using DailyLifeManager.Core.Models.Preferences;

namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Contains metadata about task scheduling requirements and suggestions.
/// </summary>
public sealed class SchedulingMetadata
{
    /// <summary>
    /// Gets or sets the suggested time slot for this task.
    /// </summary>
    public TimeSlot? SuggestedTimeSlot { get; init; }

    /// <summary>
    /// Gets or sets the estimated duration in minutes.
    /// </summary>
    public required int EstimatedDuration { get; init; }

    /// <summary>
    /// Gets or sets whether this task requires focused, uninterrupted time.
    /// </summary>
    public bool RequiresFocusTime { get; init; }

    /// <summary>
    /// Gets or sets whether this task is blocking other tasks.
    /// </summary>
    public bool BlockingTask { get; init; }

    /// <summary>
    /// Gets or sets the list of task IDs this task depends on.
    /// </summary>
    public List<Guid> DependsOn { get; init; } = new();

    /// <summary>
    /// Gets or sets the list of task IDs that conflict with this task.
    /// </summary>
    public List<Guid> ConflictsWith { get; init; } = new();

    /// <summary>
    /// Gets or sets the scheduling strategy to apply for this task.
    /// </summary>
    public SchedulingStrategy SchedulingStrategy { get; init; }
}
