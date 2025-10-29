using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Models;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Service for managing execution history tracking and statistics.
/// Provides methods to start, complete, and monitor job executions.
/// </summary>
public interface IExecutionHistoryService
{
    /// <summary>
    /// Starts a new execution record for the specified user.
    /// Creates a record with Status=InProgress and captures the start timestamp.
    /// </summary>
    /// <param name="userId">The ID of the user for whom the execution is starting.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created ExecutionHistory record with populated ExecutionId and ExecutionTimestamp.</returns>
    /// <exception cref="ArgumentException">Thrown when userId is empty.</exception>
    Task<ExecutionHistory> StartExecutionAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks an execution as successfully completed.
    /// Updates Status=Success, calculates duration, and records task generation statistics.
    /// </summary>
    /// <param name="executionId">The ID of the execution to complete.</param>
    /// <param name="tasksGenerated">Total number of tasks generated.</param>
    /// <param name="importantTasksCount">Number of important priority tasks.</param>
    /// <param name="optionalTasksCount">Number of optional priority tasks.</param>
    /// <param name="criticalTasksCount">Number of critical priority tasks.</param>
    /// <param name="agentReasoningSummary">Optional summary of the agent's reasoning process.</param>
    /// <param name="aiModelUsed">The AI model used for generation.</param>
    /// <param name="promptTokens">Number of prompt tokens consumed.</param>
    /// <param name="completionTokens">Number of completion tokens consumed.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The updated ExecutionHistory record.</returns>
    /// <exception cref="InvalidOperationException">Thrown when execution is not found or not in InProgress state.</exception>
    Task<ExecutionHistory> CompleteExecutionAsync(
        Guid executionId,
        int tasksGenerated,
        int importantTasksCount = 0,
        int optionalTasksCount = 0,
        int criticalTasksCount = 0,
        string? agentReasoningSummary = null,
        string? aiModelUsed = null,
        int? promptTokens = null,
        int? completionTokens = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks an execution as failed.
    /// Updates Status=Failed, captures error details, and records duration.
    /// </summary>
    /// <param name="executionId">The ID of the execution that failed.</param>
    /// <param name="errorMessage">Description of the error that occurred.</param>
    /// <param name="stackTrace">Optional stack trace for debugging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The updated ExecutionHistory record.</returns>
    /// <exception cref="InvalidOperationException">Thrown when execution is not found.</exception>
    Task<ExecutionHistory> FailExecutionAsync(
        Guid executionId,
        string errorMessage,
        string? stackTrace = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves recent execution history for a user.
    /// Returns executions ordered by most recent first.
    /// </summary>
    /// <param name="userId">The ID of the user.</param>
    /// <param name="count">Maximum number of records to retrieve (default: 10).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of execution history records ordered by ExecutionTimestamp descending.</returns>
    Task<List<ExecutionHistory>> GetUserExecutionHistoryAsync(
        Guid userId,
        int count = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves execution statistics for a user.
    /// Calculates success rate, average duration, and other metrics.
    /// </summary>
    /// <param name="userId">The ID of the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Execution statistics including success rate and average duration.</returns>
    Task<ExecutionStats> GetExecutionStatsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cleans up old execution records beyond the retention period.
    /// Deletes executions older than the specified number of days.
    /// </summary>
    /// <param name="retentionDays">Number of days to retain execution history (default: 90).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Number of records deleted.</returns>
    Task<int> CleanupOldExecutionsAsync(
        int retentionDays = 90,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a specific execution by ID.
    /// </summary>
    /// <param name="executionId">The ID of the execution to retrieve.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The execution history record if found, null otherwise.</returns>
    Task<ExecutionHistory?> GetExecutionByIdAsync(
        Guid executionId,
        CancellationToken cancellationToken = default);
}
