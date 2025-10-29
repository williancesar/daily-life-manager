namespace DailyLifeManager.Agent.Plugins.Models;

/// <summary>
/// Represents a Todoist task.
/// </summary>
public sealed class TodoistTask
{
    /// <summary>
    /// The Todoist task ID.
    /// </summary>
    public required string TaskId { get; init; }

    /// <summary>
    /// The task content/title.
    /// </summary>
    public required string Content { get; init; }

    /// <summary>
    /// The task description.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Priority level (1-4, where 4 is most urgent).
    /// </summary>
    public int Priority { get; init; }

    /// <summary>
    /// The due date for the task.
    /// </summary>
    public DateTime? DueDate { get; init; }

    /// <summary>
    /// The project ID the task belongs to.
    /// </summary>
    public string? ProjectId { get; init; }

    /// <summary>
    /// The project name the task belongs to.
    /// </summary>
    public string? ProjectName { get; init; }

    /// <summary>
    /// URL to view the task in Todoist.
    /// </summary>
    public required string TaskUrl { get; init; }

    /// <summary>
    /// Indicates whether the task is completed.
    /// </summary>
    public bool IsCompleted { get; init; }

    /// <summary>
    /// The date and time when the task was created.
    /// </summary>
    public DateTime CreatedAt { get; init; }
}
