namespace DailyLifeManager.Core.Models.Preferences;

/// <summary>
/// Main aggregate model representing all user preferences.
/// </summary>
public sealed class UserPreferences
{
    /// <summary>
    /// Gets or sets the unique identifier for this preference set.
    /// </summary>
    public string Id { get; init; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Gets or sets the user identifier these preferences belong to.
    /// </summary>
    public required string UserId { get; init; }

    /// <summary>
    /// Gets or sets the working hours and scheduling preferences.
    /// </summary>
    public required WorkingHours WorkingHours { get; init; }

    /// <summary>
    /// Gets or sets the task category preferences.
    /// </summary>
    public required TaskCategories TaskCategories { get; init; }

    /// <summary>
    /// Gets or sets the priority rules for task prioritization.
    /// </summary>
    public required PriorityRules PriorityRules { get; init; }

    /// <summary>
    /// Gets or sets the task filtering preferences.
    /// </summary>
    public required TaskFilters TaskFilters { get; init; }

    /// <summary>
    /// Gets or sets the notification preferences.
    /// </summary>
    public required NotificationPreferences NotificationPreferences { get; init; }

    /// <summary>
    /// Gets or sets the timestamp when these preferences were created.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the timestamp when these preferences were last updated.
    /// </summary>
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the version number for optimistic concurrency control.
    /// </summary>
    public int Version { get; init; } = 1;
}
