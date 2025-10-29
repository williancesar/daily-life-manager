namespace DailyLifeManager.Agent.Models.Memory;

/// <summary>
/// Represents a user habit learned from behavior patterns.
/// </summary>
public sealed class UserHabit
{
    /// <summary>
    /// Unique identifier for the habit.
    /// </summary>
    public Guid HabitId { get; init; } = Guid.NewGuid();

    /// <summary>
    /// Habit category (time_preference, workload, task_batching, etc.).
    /// </summary>
    public required string Category { get; init; }

    /// <summary>
    /// Description of the habit.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Strength of the habit (0.0 to 1.0).
    /// 1.0 = very strong habit, 0.0 = weak/inconsistent.
    /// </summary>
    public float Strength { get; init; }

    /// <summary>
    /// Success rate when following this habit (0.0 to 1.0).
    /// </summary>
    public float SuccessRate { get; init; }

    /// <summary>
    /// Number of observations this habit is based on.
    /// </summary>
    public int SampleSize { get; init; }

    /// <summary>
    /// When this habit was first detected.
    /// </summary>
    public DateTimeOffset FirstDetected { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// When this habit was last observed.
    /// </summary>
    public DateTimeOffset LastObserved { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Actionable recommendation based on this habit.
    /// </summary>
    public string? Recommendation { get; init; }

    /// <summary>
    /// Additional metadata about the habit.
    /// </summary>
    public Dictionary<string, object> Metadata { get; init; } = new();
}
