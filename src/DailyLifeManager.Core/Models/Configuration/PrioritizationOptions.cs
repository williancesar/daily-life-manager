namespace DailyLifeManager.Core.Models.Configuration;

/// <summary>
/// Configuration options for the task prioritization system.
/// </summary>
public sealed class PrioritizationOptions
{
    /// <summary>
    /// Gets or sets the scoring weight configuration.
    /// </summary>
    public ScoringWeights Weights { get; set; } = new();

    /// <summary>
    /// Gets or sets the boost configuration.
    /// </summary>
    public BoostConfiguration Boosts { get; set; } = new();

    /// <summary>
    /// Gets or sets the penalty configuration.
    /// </summary>
    public PenaltyConfiguration Penalties { get; set; } = new();

    /// <summary>
    /// Gets or sets the threshold configuration.
    /// </summary>
    public ThresholdConfiguration Thresholds { get; set; } = new();

    /// <summary>
    /// Gets or sets the default scheduling strategy if none is specified.
    /// </summary>
    public string DefaultStrategy { get; set; } = "Balanced";

    /// <summary>
    /// Gets or sets whether to enable automatic conflict resolution.
    /// </summary>
    public bool EnableConflictResolution { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to enable task batching optimization.
    /// </summary>
    public bool EnableBatchingOptimization { get; set; } = true;
}

/// <summary>
/// Scoring weight configuration.
/// </summary>
public sealed class ScoringWeights
{
    /// <summary>
    /// Gets or sets the weight for category priority (0-1).
    /// </summary>
    public decimal CategoryWeight { get; set; } = 0.3m;

    /// <summary>
    /// Gets or sets the weight for deadline urgency (0-1).
    /// </summary>
    public decimal DeadlineWeight { get; set; } = 0.4m;

    /// <summary>
    /// Gets or sets the weight for context factors (0-1).
    /// </summary>
    public decimal ContextWeight { get; set; } = 0.3m;
}

/// <summary>
/// Boost point configuration.
/// </summary>
public sealed class BoostConfiguration
{
    /// <summary>
    /// Gets or sets the boost points for high-priority email senders.
    /// </summary>
    public decimal HighPrioritySenderBoost { get; set; } = 20m;

    /// <summary>
    /// Gets or sets the boost points for medium-priority email senders.
    /// </summary>
    public decimal MediumPrioritySenderBoost { get; set; } = 10m;

    /// <summary>
    /// Gets or sets the boost points for keyword matches.
    /// </summary>
    public decimal KeywordMatchBoost { get; set; } = 15m;

    /// <summary>
    /// Gets or sets the boost points for blocking tasks.
    /// </summary>
    public decimal BlockerTaskBoost { get; set; } = 25m;

    /// <summary>
    /// Gets or sets the boost points for tasks during focus time.
    /// </summary>
    public decimal FocusTimeBoost { get; set; } = 10m;

    /// <summary>
    /// Gets or sets the boost points for category matches.
    /// </summary>
    public decimal CategoryMatchBoost { get; set; } = 5m;
}

/// <summary>
/// Penalty point configuration.
/// </summary>
public sealed class PenaltyConfiguration
{
    /// <summary>
    /// Gets or sets the penalty points for calendar conflicts.
    /// </summary>
    public decimal CalendarConflictPenalty { get; set; } = 30m;

    /// <summary>
    /// Gets or sets the penalty points when workload is exceeded.
    /// </summary>
    public decimal WorkloadExceededPenalty { get; set; } = 20m;

    /// <summary>
    /// Gets or sets the penalty points for scheduling during low-energy times.
    /// </summary>
    public decimal LowEnergyTimePenalty { get; set; } = 15m;

    /// <summary>
    /// Gets or sets the penalty points for scheduling outside working hours.
    /// </summary>
    public decimal OutsideWorkingHoursPenalty { get; set; } = 40m;
}

/// <summary>
/// Threshold configuration for various calculations.
/// </summary>
public sealed class ThresholdConfiguration
{
    /// <summary>
    /// Gets or sets the number of days before deadline to consider urgent.
    /// </summary>
    public int UrgentDeadlineDays { get; set; } = 3;

    /// <summary>
    /// Gets or sets the maximum number of tasks to schedule per day.
    /// </summary>
    public int MaxTasksPerDay { get; set; } = 10;

    /// <summary>
    /// Gets or sets the minimum task duration in minutes.
    /// </summary>
    public int MinTaskDurationMinutes { get; set; } = 15;

    /// <summary>
    /// Gets or sets the maximum task duration in minutes.
    /// </summary>
    public int MaxTaskDurationMinutes { get; set; } = 240;

    /// <summary>
    /// Gets or sets the minimum priority score to schedule (0-100).
    /// </summary>
    public decimal MinPriorityScore { get; set; } = 25m;

    /// <summary>
    /// Gets or sets the minimum buffer time between tasks in minutes.
    /// </summary>
    public int MinBufferMinutes { get; set; } = 5;
}
