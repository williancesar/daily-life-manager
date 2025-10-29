namespace DailyLifeManager.Core.Models.Preferences;

/// <summary>
/// Defines notification preferences and settings.
/// </summary>
public sealed class NotificationPreferences
{
    /// <summary>
    /// Gets or sets whether notifications are enabled globally.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Gets or sets notification channel settings.
    /// </summary>
    public required NotificationChannelSettings Channels { get; init; }

    /// <summary>
    /// Gets or sets daily summary notification settings.
    /// </summary>
    public DailySummarySettings? DailySummary { get; init; }

    /// <summary>
    /// Gets or sets the notification frequency for task reminders.
    /// </summary>
    public NotificationFrequency ReminderFrequency { get; init; } = NotificationFrequency.OnDeadline;

    /// <summary>
    /// Gets or sets quiet hours during which notifications are suppressed.
    /// </summary>
    public List<string> QuietHours { get; init; } = new();

    /// <summary>
    /// Gets or sets whether to send notifications for completed tasks.
    /// </summary>
    public bool NotifyOnTaskCompletion { get; init; }

    /// <summary>
    /// Gets or sets whether to send notifications for new high-priority tasks.
    /// </summary>
    public bool NotifyOnHighPriorityTasks { get; init; } = true;

    /// <summary>
    /// Notification channel settings.
    /// </summary>
    public sealed class NotificationChannelSettings
    {
        /// <summary>
        /// Gets or sets whether email notifications are enabled.
        /// </summary>
        public bool Email { get; init; }

        /// <summary>
        /// Gets or sets whether push notifications are enabled.
        /// </summary>
        public bool Push { get; init; }

        /// <summary>
        /// Gets or sets whether SMS notifications are enabled.
        /// </summary>
        public bool Sms { get; init; }

        /// <summary>
        /// Gets or sets whether in-app notifications are enabled.
        /// </summary>
        public bool InApp { get; init; } = true;
    }

    /// <summary>
    /// Daily summary notification settings.
    /// </summary>
    public sealed class DailySummarySettings
    {
        /// <summary>
        /// Gets or sets whether the daily summary is enabled.
        /// </summary>
        public bool Enabled { get; init; } = true;

        /// <summary>
        /// Gets or sets the time to send the daily summary (HH:mm format).
        /// </summary>
        public required string Time { get; init; }

        /// <summary>
        /// Gets or sets whether to include completed tasks in the summary.
        /// </summary>
        public bool IncludeCompletedTasks { get; init; } = true;
    }
}

/// <summary>
/// Defines notification frequency options.
/// </summary>
public enum NotificationFrequency
{
    /// <summary>
    /// Send notifications only on task deadlines.
    /// </summary>
    OnDeadline,

    /// <summary>
    /// Send daily reminder notifications.
    /// </summary>
    Daily,

    /// <summary>
    /// Send notifications twice daily.
    /// </summary>
    TwiceDaily,

    /// <summary>
    /// Send notifications every few hours.
    /// </summary>
    Hourly,

    /// <summary>
    /// Never send reminder notifications.
    /// </summary>
    Never
}
