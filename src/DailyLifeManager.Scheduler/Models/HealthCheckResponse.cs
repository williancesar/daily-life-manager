namespace DailyLifeManager.Scheduler.Models;

/// <summary>
/// Represents a comprehensive health check response with detailed component status.
/// </summary>
public sealed class HealthCheckResponse
{
    /// <summary>
    /// Overall health status (Healthy, Degraded, Unhealthy).
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Total duration taken to complete all health checks.
    /// </summary>
    public string TotalDuration { get; set; } = string.Empty;

    /// <summary>
    /// Application version information.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    /// Time since application started (uptime).
    /// </summary>
    public string? Uptime { get; set; }

    /// <summary>
    /// Individual health check entries with detailed status.
    /// </summary>
    public Dictionary<string, HealthCheckEntry> Entries { get; set; } = new();
}

/// <summary>
/// Represents an individual health check entry with status and metadata.
/// </summary>
public sealed class HealthCheckEntry
{
    /// <summary>
    /// Health status of this component (Healthy, Degraded, Unhealthy).
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable description of the health check result.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Duration taken to execute this specific health check.
    /// </summary>
    public string? Duration { get; set; }

    /// <summary>
    /// Tags associated with this health check (e.g., "ready", "db", "hangfire").
    /// </summary>
    public IEnumerable<string>? Tags { get; set; }

    /// <summary>
    /// Additional data returned by the health check.
    /// </summary>
    public IReadOnlyDictionary<string, object>? Data { get; set; }

    /// <summary>
    /// Exception message if the health check failed.
    /// </summary>
    public string? Exception { get; set; }
}
