using DailyLifeManager.Core.Models.Preferences;

namespace DailyLifeManager.Agent.Models;

/// <summary>
/// Provides user preference context for plugins and agents.
/// Contains formatted preference data ready for consumption by AI agents.
/// </summary>
public sealed class PreferenceContext
{
    /// <summary>
    /// Gets or sets the user identifier.
    /// </summary>
    public required string UserId { get; init; }

    /// <summary>
    /// Gets or sets the formatted working hours description.
    /// </summary>
    public required string WorkingHoursDescription { get; init; }

    /// <summary>
    /// Gets or sets the list of enabled task categories.
    /// </summary>
    public required List<string> EnabledCategories { get; init; }

    /// <summary>
    /// Gets or sets the priority factors in order of importance.
    /// </summary>
    public required List<string> PriorityFactors { get; init; }

    /// <summary>
    /// Gets or sets the maximum number of tasks per day.
    /// </summary>
    public int MaxTasksPerDay { get; init; }

    /// <summary>
    /// Gets or sets the preferred scheduling strategy.
    /// </summary>
    public required string SchedulingStrategy { get; init; }

    /// <summary>
    /// Gets or sets the notification preferences summary.
    /// </summary>
    public required string NotificationSummary { get; init; }

    /// <summary>
    /// Gets or sets the raw user preferences object.
    /// </summary>
    public required UserPreferences RawPreferences { get; init; }

    /// <summary>
    /// Creates a PreferenceContext from UserPreferences.
    /// </summary>
    /// <param name="preferences">The user preferences to convert.</param>
    /// <returns>A new PreferenceContext instance.</returns>
    public static PreferenceContext FromUserPreferences(UserPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        return new PreferenceContext
        {
            UserId = preferences.UserId,
            WorkingHoursDescription = FormatWorkingHours(preferences.WorkingHours),
            EnabledCategories = preferences.TaskCategories.EnabledCategories,
            PriorityFactors = preferences.PriorityRules.PriorityFactors,
            MaxTasksPerDay = preferences.TaskFilters.MaxTasksPerDay,
            SchedulingStrategy = preferences.WorkingHours.PreferredSchedulingStrategy.ToString(),
            NotificationSummary = FormatNotificationPreferences(preferences.NotificationPreferences),
            RawPreferences = preferences
        };
    }

    /// <summary>
    /// Converts the preference context to a formatted string suitable for AI agent prompts.
    /// </summary>
    /// <returns>A formatted string representation of the preferences.</returns>
    public string ToPromptFormat()
    {
        var lines = new List<string>
        {
            "# User Preferences",
            "",
            "## Working Hours",
            WorkingHoursDescription,
            "",
            "## Task Categories",
            $"Enabled categories: {string.Join(", ", EnabledCategories)}",
            "",
            "## Priority Rules",
            $"Priority factors (in order): {string.Join(" > ", PriorityFactors)}",
            $"Auto-prioritize blockers: {RawPreferences.PriorityRules.AutoPrioritizeBlockers}",
            $"Deadline urgency threshold: {RawPreferences.PriorityRules.DeadlineUrgencyThreshold} days",
            "",
            "## Task Filters",
            $"Maximum tasks per day: {MaxTasksPerDay}",
            $"Minimum priority level: {RawPreferences.TaskFilters.MinPriorityLevel}",
            ""
        };

        if (RawPreferences.TaskFilters.ExcludedCategories.Any())
        {
            lines.Add($"Excluded categories: {string.Join(", ", RawPreferences.TaskFilters.ExcludedCategories)}");
        }

        if (RawPreferences.TaskFilters.AlwaysIncludeCategories.Any())
        {
            lines.Add($"Always include categories: {string.Join(", ", RawPreferences.TaskFilters.AlwaysIncludeCategories)}");
        }

        lines.Add("");
        lines.Add("## Scheduling");
        lines.Add($"Strategy: {SchedulingStrategy}");
        lines.Add($"Max hours per day: {RawPreferences.WorkingHours.MaxHoursPerDay}");

        if (RawPreferences.PriorityRules.TimeBasedPrioritySettings != null)
        {
            lines.Add("");
            lines.Add("### Time-Based Priorities");
            lines.Add($"Morning: {string.Join(", ", RawPreferences.PriorityRules.TimeBasedPrioritySettings.MorningCategories)}");
            lines.Add($"Afternoon: {string.Join(", ", RawPreferences.PriorityRules.TimeBasedPrioritySettings.AfternoonCategories)}");
            lines.Add($"Evening: {string.Join(", ", RawPreferences.PriorityRules.TimeBasedPrioritySettings.EveningCategories)}");
        }

        lines.Add("");
        lines.Add("## Notifications");
        lines.Add(NotificationSummary);

        return string.Join("\n", lines);
    }

    /// <summary>
    /// Gets a category configuration by name.
    /// </summary>
    /// <param name="categoryName">The category name.</param>
    /// <returns>The category configuration, or null if not found.</returns>
    public TaskCategories.CategoryConfig? GetCategoryConfig(string categoryName)
    {
        if (RawPreferences.TaskCategories.CategoryConfigs.TryGetValue(categoryName, out var config))
        {
            return config;
        }

        return null;
    }

    /// <summary>
    /// Checks if a category is enabled.
    /// </summary>
    /// <param name="categoryName">The category name.</param>
    /// <returns>True if the category is enabled.</returns>
    public bool IsCategoryEnabled(string categoryName)
    {
        return EnabledCategories.Contains(categoryName, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks if a category should always be included.
    /// </summary>
    /// <param name="categoryName">The category name.</param>
    /// <returns>True if the category should always be included.</returns>
    public bool IsAlwaysIncludeCategory(string categoryName)
    {
        return RawPreferences.TaskFilters.AlwaysIncludeCategories
            .Contains(categoryName, StringComparer.OrdinalIgnoreCase);
    }

    private static string FormatWorkingHours(WorkingHours workingHours)
    {
        var description = $"Default hours: {workingHours.DefaultStart} - {workingHours.DefaultEnd}";

        if (workingHours.BreakPeriods.Any())
        {
            var breaks = string.Join(", ", workingHours.BreakPeriods
                .Select(b => $"{b.Start}-{b.End}"));
            description += $"\nBreak periods: {breaks}";
        }

        if (workingHours.CustomHours.Any())
        {
            description += "\nCustom hours:";
            foreach (var (day, hours) in workingHours.CustomHours)
            {
                description += $"\n  {day}: {hours.Start} - {hours.End}";
            }
        }

        return description;
    }

    private static string FormatNotificationPreferences(NotificationPreferences notifications)
    {
        if (!notifications.Enabled)
        {
            return "Notifications disabled";
        }

        var channels = new List<string>();
        if (notifications.Channels.Email) channels.Add("Email");
        if (notifications.Channels.Push) channels.Add("Push");
        if (notifications.Channels.Sms) channels.Add("SMS");
        if (notifications.Channels.InApp) channels.Add("In-App");

        var description = $"Enabled channels: {string.Join(", ", channels)}";
        description += $"\nReminder frequency: {notifications.ReminderFrequency}";

        if (notifications.DailySummary?.Enabled == true)
        {
            description += $"\nDaily summary: {notifications.DailySummary.Time}";
        }

        if (notifications.QuietHours.Any())
        {
            description += $"\nQuiet hours: {string.Join(", ", notifications.QuietHours)}";
        }

        return description;
    }
}
