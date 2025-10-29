namespace DailyLifeManager.Scheduler.Configuration;

/// <summary>
/// Configuration options for Hangfire.
/// </summary>
public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    /// <summary>
    /// Hangfire server name for identification.
    /// </summary>
    public string ServerName { get; set; } = "DailyLifeManager.Scheduler";

    /// <summary>
    /// Number of concurrent worker threads.
    /// </summary>
    public int WorkerCount { get; set; } = 5;

    /// <summary>
    /// Queue names to process (in priority order).
    /// </summary>
    public string[] Queues { get; set; } = ["default"];

    /// <summary>
    /// Enable Hangfire dashboard.
    /// </summary>
    public bool DashboardEnabled { get; set; } = true;

    /// <summary>
    /// Dashboard URL path.
    /// </summary>
    public string DashboardPath { get; set; } = "/hangfire";

    /// <summary>
    /// Number of automatic retry attempts.
    /// </summary>
    public int RetryAttempts { get; set; } = 3;

    /// <summary>
    /// Number of days to keep job history.
    /// </summary>
    public int JobExpirationDays { get; set; } = 7;

    /// <summary>
    /// Redis-specific configuration.
    /// </summary>
    public RedisOptions Redis { get; set; } = new();

    public sealed class RedisOptions
    {
        /// <summary>
        /// Redis database number for Hangfire.
        /// </summary>
        public int Database { get; set; } = 1;

        /// <summary>
        /// Key prefix for all Hangfire keys.
        /// </summary>
        public string Prefix { get; set; } = "dailylife:hangfire:";
    }
}
