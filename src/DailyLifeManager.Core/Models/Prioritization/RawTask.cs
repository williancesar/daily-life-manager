namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Represents a raw task before prioritization analysis.
/// </summary>
public class RawTask
{
    /// <summary>
    /// Gets or sets the unique identifier for this task.
    /// </summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the task title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Gets or sets the task description.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets or sets the source of this task.
    /// </summary>
    public TaskSource Source { get; init; }

    /// <summary>
    /// Gets or sets the source identifier (e.g., email ID, calendar event ID).
    /// </summary>
    public string? SourceId { get; init; }

    /// <summary>
    /// Gets or sets the deadline for this task.
    /// </summary>
    public DateTime? Deadline { get; init; }

    /// <summary>
    /// Gets or sets the estimated duration in minutes.
    /// </summary>
    public int? EstimatedDuration { get; init; }

    /// <summary>
    /// Gets or sets the task category.
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Gets or sets keywords extracted from the task.
    /// </summary>
    public List<string> Keywords { get; init; } = new();

    /// <summary>
    /// Gets or sets the email sender if source is Email.
    /// </summary>
    public string? EmailSender { get; init; }

    /// <summary>
    /// Gets or sets the email subject if source is Email.
    /// </summary>
    public string? EmailSubject { get; init; }
}
