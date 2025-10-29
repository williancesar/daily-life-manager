using DailyLifeManager.Scheduler.BackgroundServices;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace DailyLifeManager.Scheduler.HealthChecks;

/// <summary>
/// Health check that verifies the ScheduleSyncService is registered and functioning properly.
/// Monitors the service status and checks for recent synchronization activity.
/// </summary>
public sealed class ScheduleSyncHealthCheck : IHealthCheck
{
    private readonly IEnumerable<IHostedService> _hostedServices;
    private static DateTime? _lastSyncTime;
    private static readonly object _lockObject = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ScheduleSyncHealthCheck"/> class.
    /// </summary>
    /// <param name="hostedServices">Collection of hosted services to check for ScheduleSyncService.</param>
    public ScheduleSyncHealthCheck(IEnumerable<IHostedService> hostedServices)
    {
        _hostedServices = hostedServices ?? throw new ArgumentNullException(nameof(hostedServices));
    }

    /// <summary>
    /// Updates the last sync time when a synchronization completes.
    /// Called by ScheduleSyncService after successful sync.
    /// </summary>
    public static void RecordSync()
    {
        lock (_lockObject)
        {
            _lastSyncTime = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Checks the health of the ScheduleSyncService.
    /// Returns Healthy if service is running and syncing regularly,
    /// Degraded if sync hasn't occurred recently,
    /// Unhealthy if service is not registered.
    /// </summary>
    /// <param name="context">Health check context containing registration information.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Health check result with sync service status information.</returns>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Check if ScheduleSyncService is registered
            var syncService = _hostedServices.OfType<ScheduleSyncService>().FirstOrDefault();

            if (syncService == null)
            {
                return Task.FromResult(
                    HealthCheckResult.Unhealthy(
                        "ScheduleSyncService is not registered",
                        data: new Dictionary<string, object>
                        {
                            ["ServiceRegistered"] = false,
                            ["Status"] = "NotRegistered"
                        }));
            }

            var data = new Dictionary<string, object>
            {
                ["ServiceRegistered"] = true
            };

            DateTime? lastSync;
            lock (_lockObject)
            {
                lastSync = _lastSyncTime;
            }

            // If we haven't recorded any sync yet, service is still starting up
            if (lastSync == null)
            {
                data["LastSyncTime"] = "Never";
                data["Status"] = "Starting";

                return Task.FromResult(
                    HealthCheckResult.Healthy(
                        "ScheduleSyncService is registered and starting",
                        data: data));
            }

            var timeSinceLastSync = DateTime.UtcNow - lastSync.Value;
            data["LastSyncTime"] = lastSync.Value.ToString("o");
            data["MinutesSinceLastSync"] = Math.Round(timeSinceLastSync.TotalMinutes, 2);

            // Warn if last sync was more than 10 minutes ago
            if (timeSinceLastSync.TotalMinutes > 10)
            {
                data["Status"] = "Stale";
                data["Warning"] = "Sync hasn't occurred recently";

                return Task.FromResult(
                    HealthCheckResult.Degraded(
                        $"Last sync was {Math.Round(timeSinceLastSync.TotalMinutes, 1)} minutes ago",
                        data: data));
            }

            // Healthy: service is running and syncing regularly
            data["Status"] = "Active";
            return Task.FromResult(
                HealthCheckResult.Healthy(
                    $"Last sync: {Math.Round(timeSinceLastSync.TotalMinutes, 1)} minutes ago",
                    data: data));
        }
        catch (Exception ex)
        {
            return Task.FromResult(
                HealthCheckResult.Unhealthy(
                    $"Error checking ScheduleSyncService health: {ex.Message}",
                    exception: ex,
                    data: new Dictionary<string, object>
                    {
                        ["Error"] = ex.Message,
                        ["Status"] = "Error"
                    }));
        }
    }
}
