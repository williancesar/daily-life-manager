using DailyLifeManager.Core.Entities;
using DailyLifeManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DailyLifeManager.Scheduler.HealthChecks;

/// <summary>
/// Health check that monitors recent job execution history across all users.
/// Checks for successful executions in the last 24 hours and calculates failure rates.
/// </summary>
public sealed class RecentExecutionHealthCheck : IHealthCheck
{
    private readonly IServiceProvider _serviceProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecentExecutionHealthCheck"/> class.
    /// </summary>
    /// <param name="serviceProvider">Service provider for creating scoped DbContext.</param>
    public RecentExecutionHealthCheck(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    /// <summary>
    /// Checks the health based on recent execution history.
    /// Returns Healthy if there are recent successful executions with low failure rate,
    /// Degraded if failure rate is high (>50%) or no recent executions,
    /// Unhealthy if there's an error accessing execution data.
    /// </summary>
    /// <param name="context">Health check context containing registration information.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Health check result with execution statistics.</returns>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Create a scope to get DbContext
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<DailyLifeManagerDbContext>();

            var now = DateTime.UtcNow;
            var last24Hours = now.AddHours(-24);

            // Get recent executions (last 24 hours)
            var recentExecutions = await dbContext.ExecutionHistories
                .Where(e => e.ExecutionTimestamp >= last24Hours)
                .OrderByDescending(e => e.ExecutionTimestamp)
                .Take(100)
                .ToListAsync(cancellationToken);

            // Get last 10 executions for failure rate calculation
            var lastTenExecutions = await dbContext.ExecutionHistories
                .OrderByDescending(e => e.ExecutionTimestamp)
                .Take(10)
                .ToListAsync(cancellationToken);

            var data = new Dictionary<string, object>();

            // Count successful executions in last 24 hours
            var successfulLast24Hours = recentExecutions.Count(e => e.Status == ExecutionStatus.Success);
            var failedLast24Hours = recentExecutions.Count(e => e.Status == ExecutionStatus.Failed);
            var totalLast24Hours = recentExecutions.Count;

            data["Last24Hours_Total"] = totalLast24Hours;
            data["Last24Hours_Successful"] = successfulLast24Hours;
            data["Last24Hours_Failed"] = failedLast24Hours;

            // Calculate failure rate for last 10 executions
            var failedInLastTen = lastTenExecutions.Count(e => e.Status == ExecutionStatus.Failed);
            var totalLastTen = lastTenExecutions.Count;
            var failureRatePercent = totalLastTen > 0
                ? Math.Round((double)failedInLastTen / totalLastTen * 100, 2)
                : 0;

            data["Last10_Total"] = totalLastTen;
            data["Last10_Failed"] = failedInLastTen;
            data["Last10_FailureRate"] = $"{failureRatePercent}%";

            // Get most recent execution
            var mostRecentExecution = recentExecutions.FirstOrDefault();
            if (mostRecentExecution != null)
            {
                var timeSinceLastExecution = now - mostRecentExecution.ExecutionTimestamp;
                data["MostRecentExecution"] = mostRecentExecution.ExecutionTimestamp.ToString("o");
                data["MinutesSinceLastExecution"] = Math.Round(timeSinceLastExecution.TotalMinutes, 2);
                data["MostRecentStatus"] = mostRecentExecution.Status.ToString();
            }
            else
            {
                data["MostRecentExecution"] = "Never";
            }

            // Determine health status
            if (totalLast24Hours == 0)
            {
                data["Status"] = "NoRecentExecutions";
                return HealthCheckResult.Degraded(
                    "No executions in the last 24 hours",
                    data: data);
            }

            // Check failure rate
            if (failureRatePercent > 50)
            {
                data["Status"] = "HighFailureRate";
                data["Warning"] = $"Failure rate is {failureRatePercent}% in last 10 executions";

                return HealthCheckResult.Degraded(
                    $"{successfulLast24Hours} successful execution(s) in last 24 hours, but failure rate is high ({failureRatePercent}%)",
                    data: data);
            }

            // Healthy: executions are occurring and success rate is good
            data["Status"] = "Healthy";
            return HealthCheckResult.Healthy(
                $"{successfulLast24Hours} successful execution(s) in last 24 hours (failure rate: {failureRatePercent}%)",
                data: data);
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy(
                $"Error checking execution history: {ex.Message}",
                exception: ex,
                data: new Dictionary<string, object>
                {
                    ["Error"] = ex.Message,
                    ["Status"] = "Error"
                });
        }
    }
}
