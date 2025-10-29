using DailyLifeManager.Scheduler.Configuration;
using DailyLifeManager.Scheduler.HealthChecks;
using DailyLifeManager.Scheduler.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DailyLifeManager.Scheduler.BackgroundServices;

/// <summary>
/// Background service that periodically synchronizes user schedules with Hangfire.
/// Runs at configured intervals to detect and apply changes to user preferences.
/// </summary>
public sealed class ScheduleSyncService : BackgroundService
{
    private readonly ILogger<ScheduleSyncService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IOptions<SchedulerOptions> _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScheduleSyncService"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    /// <param name="serviceProvider">Service provider for creating scoped services.</param>
    /// <param name="options">Scheduler options.</param>
    public ScheduleSyncService(
        ILogger<ScheduleSyncService> logger,
        IServiceProvider serviceProvider,
        IOptions<SchedulerOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Executes the background service.
    /// Performs initial sync after startup delay, then runs periodic synchronization.
    /// </summary>
    /// <param name="stoppingToken">Cancellation token for graceful shutdown.</param>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Value.EnableScheduleSync)
        {
            _logger.LogWarning("Schedule sync is disabled in configuration. Service will not run.");
            return;
        }

        _logger.LogInformation(
            "Schedule sync service starting. Interval: {IntervalMinutes} minutes",
            _options.Value.SyncIntervalMinutes);

        try
        {
            // Wait for initial startup (30 seconds) to allow dependencies to initialize
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

            if (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("Schedule sync service cancelled during startup delay");
                return;
            }

            // Perform initial sync
            _logger.LogInformation("Performing initial schedule synchronization");
            await SyncSchedulesAsync(stoppingToken);

            // Set up periodic sync
            var interval = TimeSpan.FromMinutes(_options.Value.SyncIntervalMinutes);
            using var timer = new PeriodicTimer(interval);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Wait for next tick
                    var hasMoreTicks = await timer.WaitForNextTickAsync(stoppingToken);
                    if (!hasMoreTicks)
                    {
                        break;
                    }

                    // Perform sync
                    await SyncSchedulesAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // Expected during shutdown
                    _logger.LogInformation("Schedule sync service cancelled");
                    break;
                }
                catch (Exception ex)
                {
                    // Log but continue running
                    _logger.LogError(ex, "Unexpected error in schedule sync loop");

                    // Wait a bit before retrying to avoid tight error loops
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Schedule sync service stopping");
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Schedule sync service failed with critical error");
            throw;
        }

        _logger.LogInformation("Schedule sync service stopped");
    }

    /// <summary>
    /// Performs a schedule synchronization cycle.
    /// Creates a scoped service provider to resolve UserScheduleManager.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    private async Task SyncSchedulesAsync(CancellationToken cancellationToken)
    {
        var syncStartTime = DateTime.UtcNow;

        try
        {
            _logger.LogInformation("Starting schedule synchronization");

            // Create a scope for the sync operation
            using var scope = _serviceProvider.CreateScope();
            var scheduleManager = scope.ServiceProvider.GetRequiredService<IUserScheduleManager>();

            // Perform sync
            await scheduleManager.SyncAllUserSchedulesAsync(cancellationToken);

            var duration = DateTime.UtcNow - syncStartTime;
            _logger.LogInformation(
                "Schedule synchronization completed successfully in {DurationMs}ms",
                duration.TotalMilliseconds);

            // Record sync time for health check monitoring
            ScheduleSyncHealthCheck.RecordSync();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Schedule synchronization cancelled");
            throw;
        }
        catch (Exception ex)
        {
            var duration = DateTime.UtcNow - syncStartTime;
            _logger.LogError(
                ex,
                "Schedule synchronization failed after {DurationMs}ms",
                duration.TotalMilliseconds);

            // Don't rethrow - let the service continue running
        }
    }

    /// <summary>
    /// Called when the service is stopping.
    /// Provides graceful shutdown handling.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Schedule sync service is stopping");

        await base.StopAsync(cancellationToken);

        _logger.LogInformation("Schedule sync service stopped successfully");
    }
}
