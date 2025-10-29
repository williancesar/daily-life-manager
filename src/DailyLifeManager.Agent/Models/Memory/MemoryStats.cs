using DailyLifeManager.Core.Entities;

namespace DailyLifeManager.Agent.Models.Memory;

/// <summary>
/// Statistics about semantic memory usage for a user.
/// </summary>
public sealed class MemoryStats
{
    /// <summary>
    /// User ID these statistics are for.
    /// </summary>
    public Guid UserId { get; init; }

    /// <summary>
    /// Total number of active memories.
    /// </summary>
    public int TotalActiveMemories { get; init; }

    /// <summary>
    /// Total number of inactive/expired memories.
    /// </summary>
    public int TotalInactiveMemories { get; init; }

    /// <summary>
    /// Breakdown by memory type.
    /// </summary>
    public Dictionary<MemoryType, int> MemoriesByType { get; init; } = new();

    /// <summary>
    /// Average relevance score across all active memories.
    /// </summary>
    public float AverageRelevanceScore { get; init; }

    /// <summary>
    /// Most frequently accessed memories.
    /// </summary>
    public List<MemoryAccessInfo> TopAccessedMemories { get; init; } = new();

    /// <summary>
    /// Recently created memories (last 7 days).
    /// </summary>
    public int RecentMemoryCount { get; init; }

    /// <summary>
    /// Average memory age in days.
    /// </summary>
    public float AverageMemoryAgeDays { get; init; }

    /// <summary>
    /// Total storage used (approximation based on content size).
    /// </summary>
    public long TotalStorageBytes { get; init; }

    /// <summary>
    /// When these statistics were calculated.
    /// </summary>
    public DateTimeOffset CalculatedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Information about frequently accessed memories.
/// </summary>
public sealed class MemoryAccessInfo
{
    /// <summary>
    /// Memory ID.
    /// </summary>
    public Guid MemoryId { get; init; }

    /// <summary>
    /// Memory content preview.
    /// </summary>
    public required string ContentPreview { get; init; }

    /// <summary>
    /// Memory type.
    /// </summary>
    public MemoryType MemoryType { get; init; }

    /// <summary>
    /// Number of times this memory has been accessed.
    /// </summary>
    public int AccessCount { get; init; }

    /// <summary>
    /// Last access timestamp.
    /// </summary>
    public DateTimeOffset? LastAccessedAt { get; init; }

    /// <summary>
    /// Current relevance score.
    /// </summary>
    public float RelevanceScore { get; init; }
}
