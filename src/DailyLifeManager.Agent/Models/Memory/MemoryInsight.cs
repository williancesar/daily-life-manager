using DailyLifeManager.Core.Entities;

namespace DailyLifeManager.Agent.Models.Memory;

/// <summary>
/// Represents an insight derived from analyzing patterns across multiple memories.
/// </summary>
public sealed class MemoryInsight
{
    /// <summary>
    /// Unique identifier for the insight.
    /// </summary>
    public Guid InsightId { get; init; } = Guid.NewGuid();

    /// <summary>
    /// The type of insight discovered.
    /// </summary>
    public InsightType Type { get; init; }

    /// <summary>
    /// Human-readable description of the insight.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Confidence level in the insight (0.0 to 1.0).
    /// </summary>
    public float Confidence { get; init; }

    /// <summary>
    /// Number of memory samples this insight is based on.
    /// </summary>
    public int SampleSize { get; init; }

    /// <summary>
    /// Memory IDs that contributed to this insight.
    /// </summary>
    public List<Guid> SourceMemoryIds { get; init; } = new();

    /// <summary>
    /// When this insight was generated.
    /// </summary>
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Suggested action based on this insight.
    /// </summary>
    public string? SuggestedAction { get; init; }

    /// <summary>
    /// Additional metadata about the insight.
    /// </summary>
    public Dictionary<string, object> Metadata { get; init; } = new();
}

/// <summary>
/// Types of insights that can be derived from memory patterns.
/// </summary>
public enum InsightType
{
    /// <summary>
    /// Temporal pattern (e.g., user prefers morning tasks)
    /// </summary>
    TemporalPattern,

    /// <summary>
    /// Task priority pattern (e.g., certain keywords indicate urgency)
    /// </summary>
    PriorityPattern,

    /// <summary>
    /// Workload preference (e.g., max 3 tasks per day when tired)
    /// </summary>
    WorkloadPreference,

    /// <summary>
    /// Communication pattern (e.g., certain senders are always important)
    /// </summary>
    CommunicationPattern,

    /// <summary>
    /// Success pattern (e.g., tasks with certain attributes are completed faster)
    /// </summary>
    SuccessPattern,

    /// <summary>
    /// Avoidance pattern (e.g., user tends to postpone certain task types)
    /// </summary>
    AvoidancePattern,

    /// <summary>
    /// Context-based preference (e.g., recovery score affects task selection)
    /// </summary>
    ContextualPreference
}
