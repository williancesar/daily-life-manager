using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace DailyLifeManager.Core.Entities;

[Table("plugin_execution_logs")]
public class PluginExecutionLog
{
    [Key]
    [Column("log_id")]
    public Guid LogId { get; set; } = Guid.NewGuid();

    [Required]
    [Column("execution_id")]
    public Guid ExecutionId { get; set; }

    [Required]
    [MaxLength(100)]
    [Column("plugin_name")]
    public string PluginName { get; set; } = string.Empty;

    [MaxLength(20)]
    [Column("plugin_version")]
    public string? PluginVersion { get; set; }

    [Required]
    [Column("status")]
    public PluginStatus Status { get; set; }

    [Column("duration_ms")]
    [Range(0, int.MaxValue)]
    public int? DurationMs { get; set; }

    [Column("error_message")]
    public string? ErrorMessage { get; set; }

    [Column("error_stack_trace")]
    public string? ErrorStackTrace { get; set; }

    [Column("retry_count")]
    [Range(0, int.MaxValue)]
    public int RetryCount { get; set; } = 0;

    [Column("max_retries")]
    public int MaxRetries { get; set; } = 3;

    [Column("response_summary")]
    public string? ResponseSummary { get; set; }

    [Column("items_processed")]
    [Range(0, int.MaxValue)]
    public int ItemsProcessed { get; set; } = 0;

    [Column("items_created")]
    [Range(0, int.MaxValue)]
    public int ItemsCreated { get; set; } = 0;

    [Column("items_updated")]
    [Range(0, int.MaxValue)]
    public int ItemsUpdated { get; set; } = 0;

    [Column("items_failed")]
    [Range(0, int.MaxValue)]
    public int ItemsFailed { get; set; } = 0;

    [Column("request_parameters", TypeName = "jsonb")]
    public JsonDocument? RequestParameters { get; set; }

    [Column("response_metadata", TypeName = "jsonb")]
    public JsonDocument? ResponseMetadata { get; set; }

    [Column("started_at")]
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("completed_at")]
    public DateTimeOffset? CompletedAt { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Navigation properties
    [ForeignKey("ExecutionId")]
    public virtual ExecutionHistory Execution { get; set; } = null!;

    // Helper properties
    [NotMapped]
    public bool CanRetry => RetryCount < MaxRetries && Status == PluginStatus.Failed;

    [NotMapped]
    public bool IsSuccess => Status == PluginStatus.Success;

    [NotMapped]
    public int TotalItems => ItemsCreated + ItemsUpdated + ItemsFailed;

    public void MarkCompleted(PluginStatus status)
    {
        Status = status;
        CompletedAt = DateTimeOffset.UtcNow;
        if (StartedAt != default)
        {
            DurationMs = (int)(CompletedAt.Value - StartedAt).TotalMilliseconds;
        }
    }

    public void IncrementRetry()
    {
        RetryCount++;
        StartedAt = DateTimeOffset.UtcNow;
    }
}

public enum PluginStatus
{
    Success,
    Failed,
    Timeout,
    Skipped
}
