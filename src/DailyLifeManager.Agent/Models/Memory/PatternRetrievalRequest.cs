using DailyLifeManager.Core.Entities;

namespace DailyLifeManager.Agent.Models.Memory;

/// <summary>
/// Request parameters for retrieving relevant patterns for personalization.
/// </summary>
public sealed class PatternRetrievalRequest
{
    /// <summary>
    /// User ID to retrieve patterns for.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Query text for semantic similarity search.
    /// </summary>
    public required string QueryText { get; init; }

    /// <summary>
    /// Keywords to boost in hybrid search (optional).
    /// </summary>
    public List<string>? Keywords { get; init; }

    /// <summary>
    /// Filter by specific pattern types (optional).
    /// </summary>
    public List<MemoryType>? PatternTypes { get; init; }

    /// <summary>
    /// Filter by insight types (optional).
    /// </summary>
    public List<InsightType>? InsightTypes { get; init; }

    /// <summary>
    /// Temporal decay factor (higher = more emphasis on recent patterns).
    /// Default: 0.3 (30% weight on recency).
    /// </summary>
    public float TemporalDecayFactor { get; init; } = 0.3f;

    /// <summary>
    /// Minimum relevance score to include (0.0 to 1.0).
    /// Default: 0.6.
    /// </summary>
    public float MinRelevanceScore { get; init; } = 0.6f;

    /// <summary>
    /// Maximum number of results to return.
    /// Default: 20.
    /// </summary>
    public int MaxResults { get; init; } = 20;

    /// <summary>
    /// Number of days to look back for patterns.
    /// Default: 90 days.
    /// </summary>
    public int LookbackDays { get; init; } = 90;

    /// <summary>
    /// Whether to use hybrid search (vector + keyword) or vector-only.
    /// Default: true.
    /// </summary>
    public bool UseHybridSearch { get; init; } = true;
}
