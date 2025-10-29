using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace DailyLifeManager.Core.Entities;

[Table("execution_history")]
public class ExecutionHistory
{
    [Key]
    [Column("execution_id")]
    public Guid ExecutionId { get; set; } = Guid.NewGuid();

    [Required]
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("execution_timestamp")]
    public DateTimeOffset ExecutionTimestamp { get; set; } = DateTimeOffset.UtcNow;

    [Required]
    [Column("status")]
    public ExecutionStatus Status { get; set; } = ExecutionStatus.InProgress;

    [Column("duration_ms")]
    [Range(0, int.MaxValue)]
    public int? DurationMs { get; set; }

    [Column("total_tasks_generated")]
    [Range(0, int.MaxValue)]
    public int TotalTasksGenerated { get; set; } = 0;

    [Column("important_tasks_count")]
    [Range(0, int.MaxValue)]
    public int ImportantTasksCount { get; set; } = 0;

    [Column("optional_tasks_count")]
    [Range(0, int.MaxValue)]
    public int OptionalTasksCount { get; set; } = 0;

    [Column("critical_tasks_count")]
    [Range(0, int.MaxValue)]
    public int CriticalTasksCount { get; set; } = 0;

    [Column("skipped_tasks_count")]
    [Range(0, int.MaxValue)]
    public int SkippedTasksCount { get; set; } = 0;

    [Column("errors_encountered", TypeName = "jsonb")]
    public JsonDocument ErrorsEncountered { get; set; } = JsonDocument.Parse("[]");

    [Column("error_count")]
    public int ErrorCount { get; private set; }

    [Column("agent_reasoning_summary")]
    public string? AgentReasoningSummary { get; set; }

    [MaxLength(50)]
    [Column("ai_model_used")]
    public string? AiModelUsed { get; set; }

    [Column("prompt_tokens_used")]
    public int? PromptTokensUsed { get; set; }

    [Column("completion_tokens_used")]
    public int? CompletionTokensUsed { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Navigation properties
    [ForeignKey("UserId")]
    public virtual UserPreference User { get; set; } = null!;

    public virtual ICollection<PluginExecutionLog> PluginExecutionLogs { get; set; } = new List<PluginExecutionLog>();
    public virtual ICollection<GeneratedTask> GeneratedTasks { get; set; } = new List<GeneratedTask>();
}

public enum ExecutionStatus
{
    Success,
    Failed,
    Partial,
    InProgress
}
