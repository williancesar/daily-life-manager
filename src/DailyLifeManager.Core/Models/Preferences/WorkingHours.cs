namespace DailyLifeManager.Core.Models.Preferences;

/// <summary>
/// Defines working hours and scheduling preferences.
/// </summary>
public sealed class WorkingHours
{
    /// <summary>
    /// Gets or sets the default start time for the workday (HH:mm format).
    /// </summary>
    public required string DefaultStart { get; init; }

    /// <summary>
    /// Gets or sets the default end time for the workday (HH:mm format).
    /// </summary>
    public required string DefaultEnd { get; init; }

    /// <summary>
    /// Gets or sets custom working hours for specific days of the week.
    /// Key: day name (e.g., "Monday", "Tuesday")
    /// </summary>
    public Dictionary<string, TimeWindow> CustomHours { get; init; } = new();

    /// <summary>
    /// Gets or sets the list of break periods during the day.
    /// </summary>
    public List<TimeWindow> BreakPeriods { get; init; } = new();

    /// <summary>
    /// Gets or sets the preferred scheduling strategy.
    /// </summary>
    public SchedulingStrategy PreferredSchedulingStrategy { get; init; } = SchedulingStrategy.Balanced;

    /// <summary>
    /// Gets or sets the maximum number of hours to work per day.
    /// </summary>
    public double MaxHoursPerDay { get; init; } = 8.0;

    /// <summary>
    /// Represents a time window with start and end times.
    /// </summary>
    public sealed class TimeWindow
    {
        /// <summary>
        /// Gets or sets the start time (HH:mm format).
        /// </summary>
        public required string Start { get; init; }

        /// <summary>
        /// Gets or sets the end time (HH:mm format).
        /// </summary>
        public required string End { get; init; }
    }
}

/// <summary>
/// Defines scheduling strategies for task allocation.
/// </summary>
public enum SchedulingStrategy
{
    /// <summary>
    /// Front-load important tasks early in the day.
    /// </summary>
    FrontLoad,

    /// <summary>
    /// Distribute tasks evenly throughout the day.
    /// </summary>
    Balanced,

    /// <summary>
    /// Group similar tasks together.
    /// </summary>
    Batched,

    /// <summary>
    /// Schedule tasks based on energy levels throughout the day.
    /// </summary>
    EnergyBased
}
