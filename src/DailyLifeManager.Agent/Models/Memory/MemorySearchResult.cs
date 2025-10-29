using DailyLifeManager.Core.Entities;

namespace DailyLifeManager.Agent.Models.Memory;

/// <summary>
/// Represents a semantic memory search result with relevance scoring.
/// </summary>
public sealed class MemorySearchResult
{
    /// <summary>
    /// The memory entity from the database.
    /// </summary>
    public required SemanticMemory Memory { get; init; }

    /// <summary>
    /// Similarity score from vector search (0.0 to 1.0).
    /// 1.0 means identical, 0.0 means completely different.
    /// </summary>
    public float SimilarityScore { get; init; }

    /// <summary>
    /// Combined relevance score factoring in similarity, recency, and access patterns.
    /// </summary>
    public float CombinedRelevance { get; init; }

    /// <summary>
    /// Reason why this memory was retrieved (for debugging/explanation).
    /// </summary>
    public string? RetrievalReason { get; init; }
}
