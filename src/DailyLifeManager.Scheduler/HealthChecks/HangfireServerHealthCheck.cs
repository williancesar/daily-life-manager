using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DailyLifeManager.Scheduler.HealthChecks;

/// <summary>
/// Health check that verifies the Hangfire background job server is running and processing jobs.
/// Checks server status and job processing statistics to determine overall health.
/// </summary>
public sealed class HangfireServerHealthCheck : IHealthCheck
{
    private readonly IMonitoringApi _monitoringApi;

    /// <summary>
    /// Initializes a new instance of the <see cref="HangfireServerHealthCheck"/> class.
    /// </summary>
    /// <param name="monitoringApi">Hangfire monitoring API for checking server status.</param>
    public HangfireServerHealthCheck(IMonitoringApi monitoringApi)
    {
        _monitoringApi = monitoringApi ?? throw new ArgumentNullException(nameof(monitoringApi));
    }

    /// <summary>
    /// Checks the health of the Hangfire server.
    /// Returns Healthy if servers are active, Degraded if servers exist but have issues,
    /// Unhealthy if no servers are running.
    /// </summary>
    /// <param name="context">Health check context containing registration information.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Health check result with server status information.</returns>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Get server information
            var servers = _monitoringApi.Servers();

            if (servers == null || servers.Count == 0)
            {
                return Task.FromResult(
                    HealthCheckResult.Unhealthy(
                        "No Hangfire servers are running",
                        data: new Dictionary<string, object>
                        {
                            ["ServerCount"] = 0,
                            ["Status"] = "NoServers"
                        }));
            }

            // Get job statistics
            var stats = _monitoringApi.GetStatistics();
            var processingCount = stats.Processing;
            var enqueuedCount = stats.Enqueued;
            var failedCount = stats.Failed;
            var succeededCount = stats.Succeeded;

            // Calculate active servers
            var activeServers = servers.Count;
            var totalWorkers = servers.Sum(s => s.WorkersCount);

            // Determine health status
            var data = new Dictionary<string, object>
            {
                ["ServerCount"] = activeServers,
                ["TotalWorkers"] = totalWorkers,
                ["ProcessingJobs"] = processingCount,
                ["EnqueuedJobs"] = enqueuedCount,
                ["FailedJobs"] = failedCount,
                ["SucceededJobs"] = succeededCount,
                ["Status"] = "Active"
            };

            // Healthy: servers are running and processing jobs
            if (activeServers > 0)
            {
                var description = $"{activeServers} server(s) active with {totalWorkers} worker(s). " +
                                $"Processing: {processingCount}, Enqueued: {enqueuedCount}";

                // Check if there are too many failed jobs compared to succeeded
                if (succeededCount > 0 && failedCount > succeededCount)
                {
                    data["Warning"] = "High failure rate detected";
                    return Task.FromResult(
                        HealthCheckResult.Degraded(
                            $"{description}. Warning: High failure rate",
                            data: data));
                }

                return Task.FromResult(
                    HealthCheckResult.Healthy(
                        description,
                        data: data));
            }

            // Should not reach here, but handle edge case
            return Task.FromResult(
                HealthCheckResult.Unhealthy(
                    "Hangfire server status unknown",
                    data: data));
        }
        catch (Exception ex)
        {
            return Task.FromResult(
                HealthCheckResult.Unhealthy(
                    $"Error checking Hangfire server health: {ex.Message}",
                    exception: ex,
                    data: new Dictionary<string, object>
                    {
                        ["Error"] = ex.Message,
                        ["Status"] = "Error"
                    }));
        }
    }
}
