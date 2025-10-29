using DailyLifeManager.Core.Entities;

namespace DailyLifeManager.Agent.Models.Memory;

/// <summary>
/// Represents a hybrid search result combining vector similarity and keyword matching.
/// </summary>
public sealed class HybridSearchResult
{
    /// <summary>
    /// The memory entity from the database.
    /// </summary>
    public required SemanticMemory Memory { get; init; }

    /// <summary>
    /// Semantic similarity score from vector search (0.0 to 1.0).
    /// </summary>
    public float SemanticScore { get; init; }

    /// <summary>
    /// Keyword match score from BM25/full-text search (0.0 to 1.0).
    /// </summary>
    public float KeywordScore { get; init; }

    /// <summary>
    /// Temporal relevance score based on recency (0.0 to 1.0).
    /// </summary>
    public float TemporalScore { get; init; }

    /// <summary>
    /// Frequency score based on access count (0.0 to 1.0).
    /// </summary>
    public float FrequencyScore { get; init; }

    /// <summary>
    /// Combined hybrid relevance score.
    /// </summary>
    public float HybridRelevance { get; init; }

    /// <summary>
    /// Reason why this memory was retrieved (for debugging/explanation).
    /// </summary>
    public string? RetrievalReason { get; init; }

    /// <summary>
    /// Score breakdown for transparency.
    /// </summary>
    public Dictionary<string, float> ScoreBreakdown { get; init; } = new();
}
