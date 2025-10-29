using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace DailyLifeManager.Core.Entities;

[Table("generated_tasks")]
public class GeneratedTask
{
    [Key]
    [Column("task_id")]
    public Guid TaskId { get; set; } = Guid.NewGuid();

    [Required]
    [Column("execution_id")]
    public Guid ExecutionId { get; set; }

    [Required]
    [MaxLength(500)]
    [Column("task_title")]
    public string TaskTitle { get; set; } = string.Empty;

    [Column("task_description")]
    public string? TaskDescription { get; set; }

    [Required]
    [Column("priority")]
    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    [Required]
    [Column("source")]
    public TaskSource Source { get; set; }

    [MaxLength(500)]
    [Column("source_reference")]
    public string? SourceReference { get; set; }

    [MaxLength(100)]
    [Column("todoist_task_id")]
    public string? TodoistTaskId { get; set; }

    [MaxLength(100)]
    [Column("todoist_project_id")]
    public string? TodoistProjectId { get; set; }

    [Column("due_date")]
    public DateOnly? DueDate { get; set; }

    [Column("due_time")]
    public TimeOnly? DueTime { get; set; }

    [Column("estimated_duration_minutes")]
    [Range(1, int.MaxValue)]
    public int? EstimatedDurationMinutes { get; set; }

    [Column("labels", TypeName = "jsonb")]
    public JsonDocument Labels { get; set; } = JsonDocument.Parse("[]");

    [Required]
    [Column("status")]
    public TaskStatus Status { get; set; } = TaskStatus.Pending;

    [Column("status_reason")]
    public string? StatusReason { get; set; }

    [Column("ai_confidence_score")]
    [Range(0.0, 1.0)]
    public float? AiConfidenceScore { get; set; }

    [Column("ai_reasoning")]
    public string? AiReasoning { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("completed_at")]
    public DateTimeOffset? CompletedAt { get; set; }

    // Navigation properties
    [ForeignKey("ExecutionId")]
    public virtual ExecutionHistory Execution { get; set; } = null!;

    // Helper properties
    [NotMapped]
    public bool IsOverdue => DueDate.HasValue && DueDate.Value < DateOnly.FromDateTime(DateTime.UtcNow);

    [NotMapped]
    public bool IsHighPriority => Priority == TaskPriority.Critical || Priority == TaskPriority.Important;

    [NotMapped]
    public bool IsCreatedInTodoist => !string.IsNullOrEmpty(TodoistTaskId);

    [NotMapped]
    public DateTime? DueDateTime
    {
        get
        {
            if (DueDate.HasValue)
            {
                if (DueTime.HasValue)
                    return DueDate.Value.ToDateTime(DueTime.Value);
                return DueDate.Value.ToDateTime(TimeOnly.MinValue);
            }
            return null;
        }
    }

    // Helper methods
    public void MarkAsCreated(string todoistTaskId, string? todoistProjectId = null)
    {
        Status = TaskStatus.Created;
        TodoistTaskId = todoistTaskId;
        TodoistProjectId = todoistProjectId;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void MarkAsFailed(string reason)
    {
        Status = TaskStatus.Failed;
        StatusReason = reason;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void MarkAsSkipped(string reason)
    {
        Status = TaskStatus.Skipped;
        StatusReason = reason;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Complete()
    {
        Status = TaskStatus.Created;
        CompletedAt = DateTimeOffset.UtcNow;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public enum TaskPriority
{
    Critical,
    Important,
    Normal,
    Optional
}

public enum TaskStatus
{
    Created,
    Skipped,
    Failed,
    Pending
}

public enum TaskSource
{
    Email,
    Calendar,
    Goal,
    Recurring,
    Manual,
    AiSuggested
}
