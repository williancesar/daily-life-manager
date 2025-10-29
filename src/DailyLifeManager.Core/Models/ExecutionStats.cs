namespace DailyLifeManager.Core.Models;

/// <summary>
/// Data transfer object containing execution statistics for a user.
/// Provides metrics on success rate, execution counts, and timing information.
/// </summary>
public sealed class ExecutionStats
{
    /// <summary>
    /// Total number of executions recorded.
    /// </summary>
    public required int TotalExecutions { get; init; }

    /// <summary>
    /// Number of executions that completed successfully.
    /// </summary>
    public required int SuccessfulExecutions { get; init; }

    /// <summary>
    /// Number of executions that failed.
    /// </summary>
    public required int FailedExecutions { get; init; }

    /// <summary>
    /// Number of executions that completed partially (some plugins failed).
    /// </summary>
    public required int PartialExecutions { get; init; }

    /// <summary>
    /// Success rate as a percentage (0-100).
    /// Calculated as (SuccessfulExecutions / TotalExecutions) * 100.
    /// Returns 0 if TotalExecutions is 0.
    /// </summary>
    public required double SuccessRate { get; init; }

    /// <summary>
    /// Average execution duration in seconds.
    /// Calculated from completed executions only.
    /// Returns null if no completed executions exist.
    /// </summary>
    public double? AverageDurationSeconds { get; init; }

    /// <summary>
    /// Median execution duration in seconds.
    /// Calculated from completed executions only.
    /// Returns null if no completed executions exist.
    /// </summary>
    public double? MedianDurationSeconds { get; init; }

    /// <summary>
    /// Timestamp of the most recent execution (any status).
    /// Returns null if no executions exist.
    /// </summary>
    public DateTimeOffset? LastExecutionDate { get; init; }

    /// <summary>
    /// Timestamp of the most recent successful execution.
    /// Returns null if no successful executions exist.
    /// </summary>
    public DateTimeOffset? LastSuccessDate { get; init; }

    /// <summary>
    /// Timestamp of the most recent failed execution.
    /// Returns null if no failed executions exist.
    /// </summary>
    public DateTimeOffset? LastFailureDate { get; init; }

    /// <summary>
    /// Average number of tasks generated per successful execution.
    /// Returns null if no successful executions exist.
    /// </summary>
    public double? AverageTasksGenerated { get; init; }

    /// <summary>
    /// Total number of tasks generated across all successful executions.
    /// </summary>
    public required int TotalTasksGenerated { get; init; }

    /// <summary>
    /// Creates an empty ExecutionStats instance with no data.
    /// Used when a user has no execution history.
    /// </summary>
    /// <returns>ExecutionStats with all counts set to 0 and nullable fields set to null.</returns>
    public static ExecutionStats Empty() => new()
    {
        TotalExecutions = 0,
        SuccessfulExecutions = 0,
        FailedExecutions = 0,
        PartialExecutions = 0,
        SuccessRate = 0.0,
        AverageDurationSeconds = null,
        MedianDurationSeconds = null,
        LastExecutionDate = null,
        LastSuccessDate = null,
        LastFailureDate = null,
        AverageTasksGenerated = null,
        TotalTasksGenerated = 0
    };
}
