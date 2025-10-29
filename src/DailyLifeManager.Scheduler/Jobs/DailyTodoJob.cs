using DailyLifeManager.Agent.Services;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Scheduler.Configuration;
using DailyLifeManager.Scheduler.Resilience;
using Hangfire;
using Hangfire.Server;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DailyLifeManager.Scheduler.Jobs;

/// <summary>
/// Hangfire job that executes daily todo list generation.
/// </summary>
public interface IDailyTodoJob
{
    /// <summary>
    /// Executes daily todo generation for the specified user.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="context">Hangfire execution context.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task ExecuteAsync(Guid userId, PerformContext? context, CancellationToken cancellationToken);
}

/// <summary>
/// Implementation of daily todo generation job.
/// Orchestrates workflow execution with error handling, retry logic, and execution tracking.
/// </summary>
public sealed class DailyTodoJob : IDailyTodoJob
{
    private readonly ILogger<DailyTodoJob> _logger;
    private readonly DailyTodoOrchestrator _orchestrator;
    private readonly IExecutionHistoryService _executionHistoryService;
    private readonly ResiliencePolicies _resiliencePolicies;
    private readonly IOptions<SchedulerOptions> _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="DailyTodoJob"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    /// <param name="orchestrator">Daily todo orchestrator.</param>
    /// <param name="executionHistoryService">Execution history tracking service.</param>
    /// <param name="resiliencePolicies">Resilience policies registry.</param>
    /// <param name="options">Scheduler options.</param>
    public DailyTodoJob(
        ILogger<DailyTodoJob> logger,
        DailyTodoOrchestrator orchestrator,
        IExecutionHistoryService executionHistoryService,
        ResiliencePolicies resiliencePolicies,
        IOptions<SchedulerOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _executionHistoryService = executionHistoryService ?? throw new ArgumentNullException(nameof(executionHistoryService));
        _resiliencePolicies = resiliencePolicies ?? throw new ArgumentNullException(nameof(resiliencePolicies));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Executes the daily todo job with automatic retry support and execution tracking.
    /// </summary>
    [AutomaticRetry(Attempts = 3, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
    public async Task ExecuteAsync(
        Guid userId,
        PerformContext? context,
        CancellationToken cancellationToken)
    {
        var jobId = context?.BackgroundJob.Id ?? "manual";

        // Start execution tracking
        ExecutionHistory? execution = null;

        try
        {
            execution = await _executionHistoryService.StartExecutionAsync(userId, cancellationToken);

            _logger.LogInformation(
                "Daily todo job started for user {UserId} (JobId: {JobId}, ExecutionId: {ExecutionId})",
                userId, jobId, execution.ExecutionId);

            // Execute orchestrator with resilience policies
            var result = await _resiliencePolicies.ExecuteAsync(
                ResiliencePolicies.OrchestratorPolicy,
                async ct => await _orchestrator.GenerateDailyTodoListAsync(userId, ct),
                cancellationToken);

            if (result.Success)
            {
                // Count tasks by priority
                var importantCount = result.CreatedTasks.Count(t => t.Priority == 2);
                var criticalCount = result.CreatedTasks.Count(t => t.Priority >= 3);
                var optionalCount = result.CreatedTasks.Count(t => t.Priority == 1);

                // Complete execution tracking with success
                await _executionHistoryService.CompleteExecutionAsync(
                    execution.ExecutionId,
                    tasksGenerated: result.CreatedTasks.Count,
                    importantTasksCount: importantCount,
                    optionalTasksCount: optionalCount,
                    criticalTasksCount: criticalCount,
                    agentReasoningSummary: result.AnalysisSummary,
                    aiModelUsed: "claude-3-5-sonnet-20241022", // Could be made configurable
                    cancellationToken: cancellationToken);

                _logger.LogInformation(
                    "Daily todo job completed successfully for user {UserId}. " +
                    "ExecutionId: {ExecutionId}, Created {TaskCount} tasks in {DurationMs}ms " +
                    "(Important: {ImportantCount}, Critical: {CriticalCount}, Optional: {OptionalCount}), " +
                    "Emails: {EmailCount}, Events: {EventCount}",
                    userId,
                    execution.ExecutionId,
                    result.CreatedTasks.Count,
                    result.DurationMs,
                    importantCount,
                    criticalCount,
                    optionalCount,
                    result.EmailsAnalyzed,
                    result.CalendarEventsAnalyzed);
            }
            else
            {
                // Mark execution as failed if orchestrator returned error
                await _executionHistoryService.FailExecutionAsync(
                    execution.ExecutionId,
                    result.ErrorMessage ?? "Unknown error",
                    cancellationToken: cancellationToken);

                _logger.LogWarning(
                    "Daily todo job completed with errors for user {UserId} (ExecutionId: {ExecutionId}): {Error}",
                    userId, execution.ExecutionId, result.ErrorMessage);
            }
        }
        catch (Exception ex)
        {
            // Record execution failure if tracking was started
            if (execution != null)
            {
                try
                {
                    await _executionHistoryService.FailExecutionAsync(
                        execution.ExecutionId,
                        ex.Message,
                        ex.StackTrace,
                        cancellationToken);
                }
                catch (Exception trackingEx)
                {
                    // Don't let tracking failure mask the original exception
                    _logger.LogError(
                        trackingEx,
                        "Failed to record execution failure for execution {ExecutionId}",
                        execution.ExecutionId);
                }
            }

            _logger.LogError(
                ex,
                "Daily todo job failed for user {UserId} (JobId: {JobId}, ExecutionId: {ExecutionId})",
                userId, jobId, execution?.ExecutionId);

            // Re-throw for Hangfire retry mechanism
            throw;
        }
    }
}
