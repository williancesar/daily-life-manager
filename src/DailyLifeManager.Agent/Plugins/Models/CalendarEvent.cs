namespace DailyLifeManager.Agent.Plugins.Models;

/// <summary>
/// Represents a Google Calendar event.
/// </summary>
public sealed class CalendarEvent
{
    /// <summary>
    /// The event title/summary.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// The event start date and time.
    /// </summary>
    public required DateTime StartTime { get; init; }

    /// <summary>
    /// The event end date and time.
    /// </summary>
    public required DateTime EndTime { get; init; }

    /// <summary>
    /// The physical or virtual location of the event.
    /// </summary>
    public string? Location { get; init; }

    /// <summary>
    /// List of attendee email addresses.
    /// </summary>
    public IReadOnlyList<string>? Attendees { get; init; }

    /// <summary>
    /// The event description or notes.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// The Google Calendar event ID.
    /// </summary>
    public required string EventId { get; init; }

    /// <summary>
    /// URL to view the event in Google Calendar.
    /// </summary>
    public string? EventUrl { get; init; }

    /// <summary>
    /// Indicates whether the event is an all-day event.
    /// </summary>
    public bool IsAllDay { get; init; }

    /// <summary>
    /// The organizer's email address.
    /// </summary>
    public string? Organizer { get; init; }
}
