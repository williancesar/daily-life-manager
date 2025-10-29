namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Represents a calendar event used for conflict detection.
/// </summary>
public sealed class CalendarEvent
{
    /// <summary>
    /// Gets or sets the event identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets or sets the event title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Gets or sets the event start time.
    /// </summary>
    public required DateTime StartTime { get; init; }

    /// <summary>
    /// Gets or sets the event end time.
    /// </summary>
    public required DateTime EndTime { get; init; }

    /// <summary>
    /// Gets or sets whether this is a mandatory event (cannot be scheduled over).
    /// </summary>
    public bool IsMandatory { get; init; } = true;

    /// <summary>
    /// Gets or sets whether this is an all-day event.
    /// </summary>
    public bool IsAllDay { get; init; }

    /// <summary>
    /// Gets the duration of this event.
    /// </summary>
    public TimeSpan Duration => EndTime - StartTime;
}
