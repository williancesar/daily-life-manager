namespace DailyLifeManager.Core.Models.Prioritization;

/// <summary>
/// Provides a detailed breakdown of how a priority score was calculated.
/// </summary>
public sealed class ScoringBreakdown
{
    /// <summary>
    /// Gets or sets the base score before multipliers (0-100).
    /// </summary>
    public decimal BaseScore { get; init; }

    /// <summary>
    /// Gets or sets the urgency multiplier based on deadline (0.5-3.0).
    /// </summary>
    public decimal UrgencyMultiplier { get; init; }

    /// <summary>
    /// Gets or sets the context multiplier based on calendar and time (0.8-1.5).
    /// </summary>
    public decimal ContextMultiplier { get; init; }

    /// <summary>
    /// Gets or sets the sender boost points (0-30).
    /// </summary>
    public decimal SenderBoost { get; init; }

    /// <summary>
    /// Gets or sets the keyword boost points (0-30).
    /// </summary>
    public decimal KeywordBoost { get; init; }

    /// <summary>
    /// Gets or sets the category boost points (0-10).
    /// </summary>
    public decimal CategoryBoost { get; init; }

    /// <summary>
    /// Gets or sets the deadline boost points (0-25).
    /// </summary>
    public decimal DeadlineBoost { get; init; }

    /// <summary>
    /// Gets or sets the calendar conflict penalty (0-50).
    /// </summary>
    public decimal CalendarPenalty { get; init; }

    /// <summary>
    /// Gets or sets the workload exceeded penalty (0-20).
    /// </summary>
    public decimal WorkloadPenalty { get; init; }

    /// <summary>
    /// Gets or sets a human-readable explanation of the scoring.
    /// </summary>
    public required string Explanation { get; init; }

    /// <summary>
    /// Gets the total boost value.
    /// </summary>
    public decimal TotalBoost => SenderBoost + KeywordBoost + CategoryBoost + DeadlineBoost;

    /// <summary>
    /// Gets the total penalty value.
    /// </summary>
    public decimal TotalPenalty => CalendarPenalty + WorkloadPenalty;
}
