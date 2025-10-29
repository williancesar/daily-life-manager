namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Represents a time slot for scheduling tasks.
/// </summary>
public sealed class TimeSlot
{
    /// <summary>
    /// Gets or sets the start time of the slot.
    /// </summary>
    public required DateTime Start { get; init; }

    /// <summary>
    /// Gets or sets the end time of the slot.
    /// </summary>
    public required DateTime End { get; init; }

    /// <summary>
    /// Gets or sets whether this time slot is available for scheduling.
    /// </summary>
    public bool IsAvailable { get; init; }

    /// <summary>
    /// Gets or sets the list of conflicting calendar events.
    /// </summary>
    public List<string> ConflictingEvents { get; init; } = new();

    /// <summary>
    /// Gets the duration of this time slot.
    /// </summary>
    public TimeSpan Duration => End - Start;
}
