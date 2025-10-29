namespace DailyLifeManager.Core.Models.Preferences;

/// <summary>
/// Provides static factory methods for creating default user preferences.
/// </summary>
public static class DefaultPreferences
{
    /// <summary>
    /// Creates a new instance of user preferences with sensible defaults.
    /// </summary>
    /// <param name="userId">The user identifier to associate with these preferences.</param>
    /// <returns>A fully configured <see cref="UserPreferences"/> instance with default values.</returns>
    public static UserPreferences Create(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return new UserPreferences
        {
            UserId = userId,
            WorkingHours = CreateDefaultWorkingHours(),
            TaskCategories = CreateDefaultTaskCategories(),
            PriorityRules = CreateDefaultPriorityRules(),
            TaskFilters = CreateDefaultTaskFilters(),
            NotificationPreferences = CreateDefaultNotificationPreferences()
        };
    }

    /// <summary>
    /// Creates default working hours configuration (9 AM - 5 PM with lunch break).
    /// </summary>
    private static WorkingHours CreateDefaultWorkingHours()
    {
        return new WorkingHours
        {
            DefaultStart = "09:00",
            DefaultEnd = "17:00",
            BreakPeriods = new List<WorkingHours.TimeWindow>
            {
                new() { Start = "12:00", End = "13:00" }
            },
            PreferredSchedulingStrategy = SchedulingStrategy.Balanced,
            MaxHoursPerDay = 8.0
        };
    }

    /// <summary>
    /// Creates default task categories with common categories enabled.
    /// </summary>
    private static TaskCategories CreateDefaultTaskCategories()
    {
        return new TaskCategories
        {
            EnabledCategories = new List<string>
            {
                "Work",
                "Personal",
                "Health",
                "Learning",
                "General"
            },
            CategoryConfigs = new Dictionary<string, TaskCategories.CategoryConfig>
            {
                ["Work"] = new TaskCategories.CategoryConfig
                {
                    DisplayName = "Work",
                    Color = "#2563eb",
                    DefaultPriority = 4,
                    RequiresFocus = true
                },
                ["Personal"] = new TaskCategories.CategoryConfig
                {
                    DisplayName = "Personal",
                    Color = "#16a34a",
                    DefaultPriority = 3,
                    RequiresFocus = false
                },
                ["Health"] = new TaskCategories.CategoryConfig
                {
                    DisplayName = "Health & Fitness",
                    Color = "#dc2626",
                    DefaultPriority = 4,
                    RequiresFocus = false
                },
                ["Learning"] = new TaskCategories.CategoryConfig
                {
                    DisplayName = "Learning & Development",
                    Color = "#9333ea",
                    DefaultPriority = 3,
                    RequiresFocus = true
                },
                ["General"] = new TaskCategories.CategoryConfig
                {
                    DisplayName = "General",
                    Color = "#64748b",
                    DefaultPriority = 3,
                    RequiresFocus = false
                }
            },
            DefaultCategory = "General"
        };
    }

    /// <summary>
    /// Creates default priority rules with balanced prioritization factors.
    /// </summary>
    private static PriorityRules CreateDefaultPriorityRules()
    {
        return new PriorityRules
        {
            PriorityFactors = new List<string>
            {
                "deadline",
                "importance",
                "dependencies",
                "effort",
                "category"
            },
            TimeBasedPrioritySettings = new PriorityRules.TimeBasedPriority
            {
                MorningCategories = new List<string> { "Work", "Learning" },
                AfternoonCategories = new List<string> { "Work", "Personal" },
                EveningCategories = new List<string> { "Personal", "Health" }
            },
            DeadlineUrgencyThreshold = 3,
            AutoPrioritizeBlockers = true
        };
    }

    /// <summary>
    /// Creates default task filters with reasonable limits.
    /// </summary>
    private static TaskFilters CreateDefaultTaskFilters()
    {
        return new TaskFilters
        {
            MaxTasksPerDay = 10,
            MinPriorityLevel = 1,
            ExcludeTasksWithoutDeadlines = false,
            ExcludeLowEffortTasks = false,
            ExcludedCategories = new List<string>(),
            AlwaysIncludeCategories = new List<string>(),
            IncludeTasksDueWithinDays = 7
        };
    }

    /// <summary>
    /// Creates default notification preferences with moderate notification settings.
    /// </summary>
    private static NotificationPreferences CreateDefaultNotificationPreferences()
    {
        return new NotificationPreferences
        {
            Enabled = true,
            Channels = new NotificationPreferences.NotificationChannelSettings
            {
                Email = false,
                Push = false,
                Sms = false,
                InApp = true
            },
            DailySummary = new NotificationPreferences.DailySummarySettings
            {
                Enabled = true,
                Time = "08:00",
                IncludeCompletedTasks = true
            },
            ReminderFrequency = NotificationFrequency.Daily,
            QuietHours = new List<string> { "22:00-07:00" },
            NotifyOnTaskCompletion = false,
            NotifyOnHighPriorityTasks = true
        };
    }
}
