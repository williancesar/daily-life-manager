namespace DailyLifeManager.Agent.Models;

/// <summary>
/// Result of the daily todo list generation workflow.
/// Contains information about the execution and created tasks.
/// </summary>
public sealed class DailyTodoResult
{
    /// <summary>
    /// Unique identifier for this execution.
    /// </summary>
    public required Guid ExecutionId { get; init; }

    /// <summary>
    /// Timestamp when the workflow was executed.
    /// </summary>
    public required DateTime ExecutedAt { get; init; }

    /// <summary>
    /// Indicates whether the workflow completed successfully.
    /// </summary>
    public required bool Success { get; init; }

    /// <summary>
    /// List of tasks that were successfully created in Todoist.
    /// </summary>
    public required List<CreatedTask> CreatedTasks { get; init; }

    /// <summary>
    /// Error message if the workflow failed.
    /// Null if Success is true.
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// Duration of the workflow execution in milliseconds.
    /// </summary>
    public required int DurationMs { get; init; }

    /// <summary>
    /// User ID for whom the tasks were created.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Number of emails analyzed.
    /// </summary>
    public int EmailsAnalyzed { get; init; }

    /// <summary>
    /// Number of calendar events analyzed.
    /// </summary>
    public int CalendarEventsAnalyzed { get; init; }

    /// <summary>
    /// Claude's analysis summary (optional).
    /// </summary>
    public string? AnalysisSummary { get; init; }
}

/// <summary>
/// Represents a task that was successfully created in Todoist.
/// </summary>
public sealed class CreatedTask
{
    /// <summary>
    /// Todoist task ID.
    /// </summary>
    public required string TodoistId { get; init; }

    /// <summary>
    /// Task title/content.
    /// </summary>
    public required string Content { get; init; }

    /// <summary>
    /// Task description with context.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Priority level (1-4, where 4 is urgent).
    /// </summary>
    public required int Priority { get; init; }

    /// <summary>
    /// Due date in YYYY-MM-DD format.
    /// </summary>
    public string? DueDate { get; init; }

    /// <summary>
    /// URL to the task in Todoist.
    /// </summary>
    public required string Url { get; init; }

    /// <summary>
    /// Timestamp when the task was created.
    /// </summary>
    public required DateTime CreatedAt { get; init; }
}

/// <summary>
/// Internal model for tracking workflow execution details.
/// </summary>
internal sealed class WorkflowExecutionContext
{
    public required Guid ExecutionId { get; init; }
    public required Guid UserId { get; init; }
    public required DateTime StartedAt { get; init; }
    public List<CreatedTask> CreatedTasks { get; init; } = new();
    public int EmailsAnalyzed { get; set; }
    public int CalendarEventsAnalyzed { get; set; }
    public string? AnalysisSummary { get; set; }
    public List<string> Errors { get; init; } = new();
}
