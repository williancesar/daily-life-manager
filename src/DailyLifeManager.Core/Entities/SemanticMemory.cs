using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Pgvector;

namespace DailyLifeManager.Core.Entities;

[Table("semantic_memory")]
public class SemanticMemory
{
    [Key]
    [Column("memory_id")]
    public Guid MemoryId { get; set; } = Guid.NewGuid();

    [Required]
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Required]
    [Column("memory_type")]
    public MemoryType MemoryType { get; set; }

    [Required]
    [Column("content")]
    public string Content { get; set; } = string.Empty;

    [Column("embedding")]
    public Vector? Embedding { get; set; }

    [Column("metadata", TypeName = "jsonb")]
    public JsonDocument Metadata { get; set; } = JsonDocument.Parse("{}");

    [Column("relevance_score")]
    [Range(0.0, 1.0)]
    public float RelevanceScore { get; set; } = 1.0f;

    [Column("access_count")]
    [Range(0, int.MaxValue)]
    public int AccessCount { get; set; } = 0;

    [Column("last_accessed_at")]
    public DateTimeOffset? LastAccessedAt { get; set; }

    [Column("version")]
    public int Version { get; set; } = 1;

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("expires_at")]
    public DateTimeOffset? ExpiresAt { get; set; }

    // Navigation properties
    [ForeignKey("UserId")]
    public virtual UserPreference User { get; set; } = null!;

    // Helper method to update access tracking
    public void RecordAccess()
    {
        AccessCount++;
        LastAccessedAt = DateTimeOffset.UtcNow;
    }

    // Helper method to calculate similarity (cosine distance)
    public float CalculateSimilarity(Vector queryEmbedding)
    {
        if (Embedding == null || queryEmbedding == null)
            return 0;

        // This would use pgvector's built-in cosine similarity
        // Implementation depends on your pgvector library
        return 0; // Placeholder
    }
}

public enum MemoryType
{
    Pattern,
    Preference,
    Feedback,
    Insight,
    Correction
}
