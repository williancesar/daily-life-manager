namespace DailyLifeManager.Scheduler.Configuration;

/// <summary>
/// Configuration options for scheduler behavior.
/// </summary>
public sealed class SchedulerOptions
{
    public const string SectionName = "Scheduler";

    /// <summary>
    /// Interval in minutes for synchronizing user schedules.
    /// </summary>
    public int SyncIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Enable automatic schedule synchronization.
    /// </summary>
    public bool EnableScheduleSync { get; set; } = true;

    /// <summary>
    /// Default execution time if user preference not set (HH:mm format).
    /// </summary>
    public string DefaultExecutionTime { get; set; } = "05:00";

    /// <summary>
    /// Maximum number of concurrent job executions.
    /// </summary>
    public int MaxConcurrentJobs { get; set; } = 3;

    /// <summary>
    /// Job execution timeout in minutes.
    /// </summary>
    public int JobTimeoutMinutes { get; set; } = 15;

    /// <summary>
    /// Number of automatic retry attempts for job failures.
    /// </summary>
    public int RetryAttempts { get; set; } = 3;

    /// <summary>
    /// Resilience configuration for Polly policies.
    /// </summary>
    public ResilienceOptions Resilience { get; set; } = new();
}

/// <summary>
/// Resilience configuration options for retry, circuit breaker, and timeout policies.
/// </summary>
public sealed class ResilienceOptions
{
    /// <summary>
    /// Retry policy configuration.
    /// </summary>
    public RetryOptions Retry { get; set; } = new();

    /// <summary>
    /// Circuit breaker policy configuration.
    /// </summary>
    public CircuitBreakerOptions CircuitBreaker { get; set; } = new();

    /// <summary>
    /// Timeout duration in minutes for job execution.
    /// </summary>
    public int TimeoutMinutes { get; set; } = 15;
}

/// <summary>
/// Retry policy configuration.
/// </summary>
public sealed class RetryOptions
{
    /// <summary>
    /// Maximum number of retry attempts.
    /// </summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>
    /// Initial delay in seconds before first retry (exponential backoff applied).
    /// </summary>
    public int InitialDelaySeconds { get; set; } = 2;
}

/// <summary>
/// Circuit breaker policy configuration.
/// </summary>
public sealed class CircuitBreakerOptions
{
    /// <summary>
    /// Failure threshold percentage to open circuit (0-100).
    /// </summary>
    public int FailureThreshold { get; set; } = 50;

    /// <summary>
    /// Sampling duration in seconds for failure rate calculation.
    /// </summary>
    public int SamplingDurationSeconds { get; set; } = 60;

    /// <summary>
    /// Minimum number of operations in sampling duration before circuit breaker activates.
    /// </summary>
    public int MinimumThroughput { get; set; } = 5;

    /// <summary>
    /// Duration in seconds to keep circuit open before attempting recovery.
    /// </summary>
    public int BreakDurationSeconds { get; set; } = 30;
}
