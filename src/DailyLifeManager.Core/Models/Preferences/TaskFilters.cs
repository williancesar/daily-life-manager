namespace DailyLifeManager.Core.Models.Preferences;

/// <summary>
/// Defines filtering rules for tasks.
/// </summary>
public sealed class TaskFilters
{
    /// <summary>
    /// Gets or sets the maximum number of tasks to include in daily lists.
    /// </summary>
    public int MaxTasksPerDay { get; init; } = 10;

    /// <summary>
    /// Gets or sets the minimum priority level to include (1-5, where 5 is highest).
    /// </summary>
    public int MinPriorityLevel { get; init; } = 1;

    /// <summary>
    /// Gets or sets whether to exclude tasks without deadlines.
    /// </summary>
    public bool ExcludeTasksWithoutDeadlines { get; init; }

    /// <summary>
    /// Gets or sets whether to exclude low-effort tasks (effort rating 1-2).
    /// </summary>
    public bool ExcludeLowEffortTasks { get; init; }

    /// <summary>
    /// Gets or sets categories to exclude from daily lists.
    /// </summary>
    public List<string> ExcludedCategories { get; init; } = new();

    /// <summary>
    /// Gets or sets categories to always include, regardless of other filters.
    /// </summary>
    public List<string> AlwaysIncludeCategories { get; init; } = new();

    /// <summary>
    /// Gets or sets the maximum number of overdue tasks to include.
    /// </summary>
    public int? MaxOverdueTasks { get; init; }

    /// <summary>
    /// Gets or sets whether to include tasks due within the next N days.
    /// </summary>
    public int? IncludeTasksDueWithinDays { get; init; }
}
