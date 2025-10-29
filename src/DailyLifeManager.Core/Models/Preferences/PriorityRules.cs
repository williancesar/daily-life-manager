namespace DailyLifeManager.Core.Models.Preferences;

/// <summary>
/// Defines priority rules and criteria for task prioritization.
/// </summary>
public sealed class PriorityRules
{
    /// <summary>
    /// Gets or sets the list of factors used to calculate task priority, in order of importance.
    /// Valid values: "deadline", "importance", "effort", "dependencies", "category"
    /// </summary>
    public required List<string> PriorityFactors { get; init; }

    /// <summary>
    /// Gets or sets time-based priority adjustments based on time of day.
    /// </summary>
    public TimeBasedPriority? TimeBasedPrioritySettings { get; init; }

    /// <summary>
    /// Gets or sets the number of days before a deadline when a task becomes high priority.
    /// </summary>
    public int DeadlineUrgencyThreshold { get; init; } = 3;

    /// <summary>
    /// Gets or sets whether to automatically prioritize tasks that are blocking other tasks.
    /// </summary>
    public bool AutoPrioritizeBlockers { get; init; } = true;

    /// <summary>
    /// Gets or sets email sender priority mappings.
    /// Key: email address, Value: priority level (e.g., "critical", "high", "medium", "low")
    /// </summary>
    public Dictionary<string, string> EmailSenderPriority { get; init; } = new();

    /// <summary>
    /// Gets or sets domain priority mappings for email addresses.
    /// Key: domain (e.g., "company.com"), Value: priority level
    /// </summary>
    public Dictionary<string, string> DomainPriority { get; init; } = new();

    /// <summary>
    /// Gets or sets keyword priority boost values.
    /// Key: keyword, Value: boost points to add to score
    /// </summary>
    public Dictionary<string, decimal> KeywordPriority { get; init; } = new();

    /// <summary>
    /// Defines time-based priority adjustments.
    /// </summary>
    public sealed class TimeBasedPriority
    {
        /// <summary>
        /// Gets or sets the categories to prioritize during morning hours.
        /// </summary>
        public List<string> MorningCategories { get; init; } = new();

        /// <summary>
        /// Gets or sets the categories to prioritize during afternoon hours.
        /// </summary>
        public List<string> AfternoonCategories { get; init; } = new();

        /// <summary>
        /// Gets or sets the categories to prioritize during evening hours.
        /// </summary>
        public List<string> EveningCategories { get; init; } = new();
    }
}
