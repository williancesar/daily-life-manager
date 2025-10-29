using DailyLifeManager.Core.Entities;

namespace DailyLifeManager.Agent.Models.Memory;

/// <summary>
/// Represents a recurring pattern detected from user behavior.
/// </summary>
public sealed class RecurringPattern
{
    /// <summary>
    /// Unique identifier for the pattern.
    /// </summary>
    public Guid PatternId { get; init; } = Guid.NewGuid();

    /// <summary>
    /// Pattern type (daily, weekly, monthly).
    /// </summary>
    public PatternFrequency Frequency { get; init; }

    /// <summary>
    /// Description of the pattern.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Pattern category (temporal, workload, preference, etc.).
    /// </summary>
    public string Category { get; init; } = "General";

    /// <summary>
    /// Confidence score (0.0 to 1.0).
    /// </summary>
    public float Confidence { get; init; }

    /// <summary>
    /// Number of occurrences detected.
    /// </summary>
    public int Occurrences { get; init; }

    /// <summary>
    /// Memory IDs that support this pattern.
    /// </summary>
    public List<Guid> SupportingMemoryIds { get; init; } = new();

    /// <summary>
    /// When this pattern was first detected.
    /// </summary>
    public DateTimeOffset FirstDetected { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// When this pattern was last observed.
    /// </summary>
    public DateTimeOffset LastObserved { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Additional metadata about the pattern.
    /// </summary>
    public Dictionary<string, object> Metadata { get; init; } = new();
}

/// <summary>
/// Frequency of recurring patterns.
/// </summary>
public enum PatternFrequency
{
    Daily,
    Weekly,
    Monthly,
    Irregular
}
