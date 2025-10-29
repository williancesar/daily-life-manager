namespace DailyLifeManager.Core.Models.Preferences;

/// <summary>
/// Defines task categories and their configurations.
/// </summary>
public sealed class TaskCategories
{
    /// <summary>
    /// Gets or sets the list of enabled task categories.
    /// </summary>
    public required List<string> EnabledCategories { get; init; }

    /// <summary>
    /// Gets or sets custom category configurations.
    /// Key: category name
    /// </summary>
    public Dictionary<string, CategoryConfig> CategoryConfigs { get; init; } = new();

    /// <summary>
    /// Gets or sets the default category for uncategorized tasks.
    /// </summary>
    public string DefaultCategory { get; init; } = "General";

    /// <summary>
    /// Configuration for a task category.
    /// </summary>
    public sealed class CategoryConfig
    {
        /// <summary>
        /// Gets or sets the display name for the category.
        /// </summary>
        public required string DisplayName { get; init; }

        /// <summary>
        /// Gets or sets the color code for the category (hex format).
        /// </summary>
        public string? Color { get; init; }

        /// <summary>
        /// Gets or sets the default priority level for tasks in this category (1-5).
        /// </summary>
        public int DefaultPriority { get; init; } = 3;

        /// <summary>
        /// Gets or sets the estimated default duration in minutes for tasks in this category.
        /// </summary>
        public int? DefaultDurationMinutes { get; init; }

        /// <summary>
        /// Gets or sets whether tasks in this category require focused time blocks.
        /// </summary>
        public bool RequiresFocus { get; init; }

        /// <summary>
        /// Gets or sets the maximum number of tasks from this category per day.
        /// </summary>
        public int? MaxTasksPerDay { get; init; }
    }
}
