using System.Diagnostics;
using System.Text.Json;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models;
using DailyLifeManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services;

/// <summary>
/// Service implementation for managing execution history tracking and statistics.
/// Handles creation, completion, and querying of job execution records.
/// </summary>
public sealed class ExecutionHistoryService : IExecutionHistoryService
{
    private readonly DailyLifeManagerDbContext _context;
    private readonly ILogger<ExecutionHistoryService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionHistoryService"/> class.
    /// </summary>
    /// <param name="context">Database context for data access.</param>
    /// <param name="logger">Logger instance for diagnostics.</param>
    public ExecutionHistoryService(
        DailyLifeManagerDbContext context,
        ILogger<ExecutionHistoryService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<ExecutionHistory> StartExecutionAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        var execution = new ExecutionHistory
        {
            ExecutionId = Guid.NewGuid(),
            UserId = userId,
            ExecutionTimestamp = DateTimeOffset.UtcNow,
            Status = ExecutionStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _context.ExecutionHistories.Add(execution);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Started execution tracking for user {UserId} with execution ID {ExecutionId}",
            userId,
            execution.ExecutionId);

        return execution;
    }

    /// <inheritdoc />
    public async Task<ExecutionHistory> CompleteExecutionAsync(
        Guid executionId,
        int tasksGenerated,
        int importantTasksCount = 0,
        int optionalTasksCount = 0,
        int criticalTasksCount = 0,
        string? agentReasoningSummary = null,
        string? aiModelUsed = null,
        int? promptTokens = null,
        int? completionTokens = null,
        CancellationToken cancellationToken = default)
    {
        var execution = await _context.ExecutionHistories
            .FirstOrDefaultAsync(e => e.ExecutionId == executionId, cancellationToken);

        if (execution == null)
        {
            throw new InvalidOperationException(
                $"Execution with ID {executionId} not found.");
        }

        if (execution.Status != ExecutionStatus.InProgress)
        {
            _logger.LogWarning(
                "Attempted to complete execution {ExecutionId} with status {Status}. Expected InProgress.",
                executionId,
                execution.Status);
        }

        // Calculate duration
        var endTime = DateTimeOffset.UtcNow;
        var duration = endTime - execution.ExecutionTimestamp;

        execution.Status = ExecutionStatus.Success;
        execution.DurationMs = (int)duration.TotalMilliseconds;
        execution.TotalTasksGenerated = tasksGenerated;
        execution.ImportantTasksCount = importantTasksCount;
        execution.OptionalTasksCount = optionalTasksCount;
        execution.CriticalTasksCount = criticalTasksCount;
        execution.AgentReasoningSummary = agentReasoningSummary;
        execution.AiModelUsed = aiModelUsed;
        execution.PromptTokensUsed = promptTokens;
        execution.CompletionTokensUsed = completionTokens;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Completed execution {ExecutionId} for user {UserId}. " +
            "Duration: {DurationMs}ms, Tasks: {TasksGenerated}, Status: {Status}",
            executionId,
            execution.UserId,
            execution.DurationMs,
            tasksGenerated,
            execution.Status);

        return execution;
    }

    /// <inheritdoc />
    public async Task<ExecutionHistory> FailExecutionAsync(
        Guid executionId,
        string errorMessage,
        string? stackTrace = null,
        CancellationToken cancellationToken = default)
    {
        var execution = await _context.ExecutionHistories
            .FirstOrDefaultAsync(e => e.ExecutionId == executionId, cancellationToken);

        if (execution == null)
        {
            throw new InvalidOperationException(
                $"Execution with ID {executionId} not found.");
        }

        // Calculate duration even for failed executions
        var endTime = DateTimeOffset.UtcNow;
        var duration = endTime - execution.ExecutionTimestamp;

        execution.Status = ExecutionStatus.Failed;
        execution.DurationMs = (int)duration.TotalMilliseconds;

        // Store error details in ErrorsEncountered JSON array
        var errorDetails = new
        {
            timestamp = DateTimeOffset.UtcNow,
            message = errorMessage,
            stackTrace = stackTrace
        };

        var errorArray = new[] { errorDetails };
        execution.ErrorsEncountered = JsonDocument.Parse(
            JsonSerializer.Serialize(errorArray));

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogError(
            "Failed execution {ExecutionId} for user {UserId}. " +
            "Duration: {DurationMs}ms, Error: {ErrorMessage}",
            executionId,
            execution.UserId,
            execution.DurationMs,
            errorMessage);

        // Optionally create a plugin execution log entry for the failure
        await CreatePluginExecutionLogForFailureAsync(
            execution,
            errorMessage,
            stackTrace,
            cancellationToken);

        return execution;
    }

    /// <inheritdoc />
    public async Task<List<ExecutionHistory>> GetUserExecutionHistoryAsync(
        Guid userId,
        int count = 10,
        CancellationToken cancellationToken = default)
    {
        if (count <= 0)
        {
            throw new ArgumentException("Count must be greater than 0.", nameof(count));
        }

        var executions = await _context.ExecutionHistories
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.ExecutionTimestamp)
            .Take(count)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        _logger.LogDebug(
            "Retrieved {Count} execution history records for user {UserId}",
            executions.Count,
            userId);

        return executions;
    }

    /// <inheritdoc />
    public async Task<ExecutionStats> GetExecutionStatsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var executions = await _context.ExecutionHistories
            .Where(e => e.UserId == userId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (!executions.Any())
        {
            _logger.LogDebug("No execution history found for user {UserId}", userId);
            return ExecutionStats.Empty();
        }

        var totalExecutions = executions.Count;
        var successfulExecutions = executions.Count(e => e.Status == ExecutionStatus.Success);
        var failedExecutions = executions.Count(e => e.Status == ExecutionStatus.Failed);
        var partialExecutions = executions.Count(e => e.Status == ExecutionStatus.Partial);

        var successRate = totalExecutions > 0
            ? (double)successfulExecutions / totalExecutions * 100.0
            : 0.0;

        // Calculate duration statistics for completed executions
        var completedExecutions = executions
            .Where(e => e.DurationMs.HasValue)
            .ToList();

        double? averageDurationSeconds = null;
        double? medianDurationSeconds = null;

        if (completedExecutions.Any())
        {
            averageDurationSeconds = completedExecutions
                .Average(e => e.DurationMs!.Value) / 1000.0;

            var sortedDurations = completedExecutions
                .Select(e => e.DurationMs!.Value / 1000.0)
                .OrderBy(d => d)
                .ToList();

            var midpoint = sortedDurations.Count / 2;
            medianDurationSeconds = sortedDurations.Count % 2 == 0
                ? (sortedDurations[midpoint - 1] + sortedDurations[midpoint]) / 2.0
                : sortedDurations[midpoint];
        }

        // Calculate task generation statistics
        var successfulExecutionsWithTasks = executions
            .Where(e => e.Status == ExecutionStatus.Success)
            .ToList();

        double? averageTasksGenerated = null;
        var totalTasksGenerated = 0;

        if (successfulExecutionsWithTasks.Any())
        {
            totalTasksGenerated = successfulExecutionsWithTasks.Sum(e => e.TotalTasksGenerated);
            averageTasksGenerated = (double)totalTasksGenerated / successfulExecutionsWithTasks.Count;
        }

        var stats = new ExecutionStats
        {
            TotalExecutions = totalExecutions,
            SuccessfulExecutions = successfulExecutions,
            FailedExecutions = failedExecutions,
            PartialExecutions = partialExecutions,
            SuccessRate = Math.Round(successRate, 2),
            AverageDurationSeconds = averageDurationSeconds.HasValue
                ? Math.Round(averageDurationSeconds.Value, 2)
                : null,
            MedianDurationSeconds = medianDurationSeconds.HasValue
                ? Math.Round(medianDurationSeconds.Value, 2)
                : null,
            LastExecutionDate = executions.Max(e => e.ExecutionTimestamp),
            LastSuccessDate = executions
                .Where(e => e.Status == ExecutionStatus.Success)
                .Max(e => (DateTimeOffset?)e.ExecutionTimestamp),
            LastFailureDate = executions
                .Where(e => e.Status == ExecutionStatus.Failed)
                .Max(e => (DateTimeOffset?)e.ExecutionTimestamp),
            AverageTasksGenerated = averageTasksGenerated.HasValue
                ? Math.Round(averageTasksGenerated.Value, 2)
                : null,
            TotalTasksGenerated = totalTasksGenerated
        };

        _logger.LogDebug(
            "Generated execution stats for user {UserId}: " +
            "Total={Total}, Success={Success}, Failed={Failed}, SuccessRate={SuccessRate}%",
            userId,
            stats.TotalExecutions,
            stats.SuccessfulExecutions,
            stats.FailedExecutions,
            stats.SuccessRate);

        return stats;
    }

    /// <inheritdoc />
    public async Task<int> CleanupOldExecutionsAsync(
        int retentionDays = 90,
        CancellationToken cancellationToken = default)
    {
        if (retentionDays <= 0)
        {
            throw new ArgumentException(
                "Retention days must be greater than 0.",
                nameof(retentionDays));
        }

        var cutoffDate = DateTimeOffset.UtcNow.AddDays(-retentionDays);

        var oldExecutions = await _context.ExecutionHistories
            .Where(e => e.ExecutionTimestamp < cutoffDate)
            .ToListAsync(cancellationToken);

        var count = oldExecutions.Count;

        if (count > 0)
        {
            _context.ExecutionHistories.RemoveRange(oldExecutions);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Cleaned up {Count} execution history records older than {RetentionDays} days (cutoff: {CutoffDate})",
                count,
                retentionDays,
                cutoffDate);
        }
        else
        {
            _logger.LogDebug(
                "No execution history records found older than {RetentionDays} days",
                retentionDays);
        }

        return count;
    }

    /// <inheritdoc />
    public async Task<ExecutionHistory?> GetExecutionByIdAsync(
        Guid executionId,
        CancellationToken cancellationToken = default)
    {
        var execution = await _context.ExecutionHistories
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.ExecutionId == executionId, cancellationToken);

        if (execution != null)
        {
            _logger.LogDebug(
                "Retrieved execution {ExecutionId} for user {UserId}",
                executionId,
                execution.UserId);
        }
        else
        {
            _logger.LogDebug("Execution {ExecutionId} not found", executionId);
        }

        return execution;
    }

    /// <summary>
    /// Creates a plugin execution log entry for a failed execution.
    /// This provides additional tracking in the plugin_execution_logs table.
    /// </summary>
    private async Task CreatePluginExecutionLogForFailureAsync(
        ExecutionHistory execution,
        string errorMessage,
        string? stackTrace,
        CancellationToken cancellationToken)
    {
        try
        {
            var pluginLog = new PluginExecutionLog
            {
                LogId = Guid.NewGuid(),
                ExecutionId = execution.ExecutionId,
                PluginName = "DailyTodoJob",
                Status = PluginStatus.Failed,
                ErrorMessage = errorMessage,
                ErrorStackTrace = stackTrace,
                StartedAt = execution.ExecutionTimestamp,
                CompletedAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow
            };

            // Calculate duration if we have valid timestamps
            if (pluginLog.CompletedAt.HasValue && execution.ExecutionTimestamp != default)
            {
                pluginLog.DurationMs = (int)(pluginLog.CompletedAt.Value - execution.ExecutionTimestamp).TotalMilliseconds;
            }

            _context.PluginExecutionLogs.Add(pluginLog);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogDebug(
                "Created plugin execution log {LogId} for failed execution {ExecutionId}",
                pluginLog.LogId,
                execution.ExecutionId);
        }
        catch (Exception ex)
        {
            // Don't fail the entire operation if logging fails
            _logger.LogWarning(
                ex,
                "Failed to create plugin execution log for execution {ExecutionId}",
                execution.ExecutionId);
        }
    }
}
