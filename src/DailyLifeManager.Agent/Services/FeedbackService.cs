using DailyLifeManager.Agent.Models.Memory;
using DailyLifeManager.Core.Entities;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Agent.Services;

/// <summary>
/// Service for learning from user actions and storing feedback as semantic memories.
/// Enables the agent to improve over time based on user behavior.
/// </summary>
public sealed class FeedbackService
{
    private readonly ILogger<FeedbackService> _logger;
    private readonly SemanticMemoryService _memoryService;

    /// <summary>
    /// Initializes a new instance of the <see cref="FeedbackService"/> class.
    /// </summary>
    public FeedbackService(
        ILogger<FeedbackService> logger,
        SemanticMemoryService memoryService)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _memoryService = memoryService ?? throw new ArgumentNullException(nameof(memoryService));

        _logger.LogInformation("FeedbackService initialized");
    }

    /// <summary>
    /// Records feedback when a user completes or fails to complete a task.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="taskContent">Task content/description.</param>
    /// <param name="completed">Whether the task was completed.</param>
    /// <param name="contextMetadata">Additional context (priority, due date, etc.).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task RecordTaskCompletionAsync(
        Guid userId,
        string taskContent,
        bool completed,
        Dictionary<string, object>? contextMetadata = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Recording task completion feedback for user {UserId}: {Completed}",
            userId,
            completed);

        try
        {
            var memoryContent = completed
                ? $"User successfully completed task: {taskContent}"
                : $"User did not complete task: {taskContent}";

            var metadata = contextMetadata ?? new Dictionary<string, object>();
            metadata["completed"] = completed;
            metadata["recorded_at"] = DateTimeOffset.UtcNow;
            metadata["feedback_type"] = "task_completion";

            await _memoryService.StoreMemoryAsync(
                userId,
                MemoryType.Feedback,
                memoryContent,
                metadata,
                cancellationToken);

            _logger.LogDebug("Stored task completion feedback for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record task completion feedback for user {UserId}", userId);
            // Don't throw - feedback recording should not break the main workflow
        }
    }

    /// <summary>
    /// Records feedback when a user adjusts task priority.
    /// This helps learn what the user considers important.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="taskContent">Task content/description.</param>
    /// <param name="oldPriority">Original priority.</param>
    /// <param name="newPriority">New priority after adjustment.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task RecordPriorityAdjustmentAsync(
        Guid userId,
        string taskContent,
        int oldPriority,
        int newPriority,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Recording priority adjustment for user {UserId}: {OldPriority} -> {NewPriority}",
            userId,
            oldPriority,
            newPriority);

        try
        {
            var direction = newPriority > oldPriority ? "increased" : "decreased";
            var memoryContent = $"User {direction} priority for '{taskContent}' from {oldPriority} to {newPriority}";

            var metadata = new Dictionary<string, object>
            {
                ["old_priority"] = oldPriority,
                ["new_priority"] = newPriority,
                ["priority_change"] = newPriority - oldPriority,
                ["task_content"] = taskContent,
                ["recorded_at"] = DateTimeOffset.UtcNow,
                ["feedback_type"] = "priority_adjustment"
            };

            await _memoryService.StoreMemoryAsync(
                userId,
                MemoryType.Feedback,
                memoryContent,
                metadata,
                cancellationToken);

            // If this is a significant change, also create a pattern insight
            if (Math.Abs(newPriority - oldPriority) >= 2)
            {
                await AnalyzePriorityPatternAsync(userId, taskContent, newPriority, cancellationToken);
            }

            _logger.LogDebug("Stored priority adjustment feedback for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record priority adjustment for user {UserId}", userId);
        }
    }

    /// <summary>
    /// Records feedback about successful workflow execution.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="workflowType">Type of workflow executed.</param>
    /// <param name="executionMetadata">Metadata about the execution.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task RecordSuccessfulExecutionAsync(
        Guid userId,
        string workflowType,
        Dictionary<string, object> executionMetadata,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Recording successful execution for user {UserId}: {WorkflowType}",
            userId,
            workflowType);

        try
        {
            var taskCount = executionMetadata.ContainsKey("task_count")
                ? executionMetadata["task_count"]
                : "unknown";

            var memoryContent = $"Successfully executed {workflowType} workflow. Created {taskCount} tasks.";

            var metadata = new Dictionary<string, object>(executionMetadata)
            {
                ["workflow_type"] = workflowType,
                ["success"] = true,
                ["recorded_at"] = DateTimeOffset.UtcNow,
                ["feedback_type"] = "workflow_execution"
            };

            await _memoryService.StoreMemoryAsync(
                userId,
                MemoryType.Pattern,
                memoryContent,
                metadata,
                cancellationToken);

            _logger.LogDebug("Stored workflow execution feedback for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record workflow execution for user {UserId}", userId);
        }
    }

    /// <summary>
    /// Records user preference learned during interaction.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="preferenceDescription">Description of the preference.</param>
    /// <param name="preferenceMetadata">Additional metadata about the preference.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task RecordUserPreferenceAsync(
        Guid userId,
        string preferenceDescription,
        Dictionary<string, object>? preferenceMetadata = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Recording user preference for user {UserId}", userId);

        try
        {
            var metadata = preferenceMetadata ?? new Dictionary<string, object>();
            metadata["recorded_at"] = DateTimeOffset.UtcNow;
            metadata["feedback_type"] = "user_preference";

            await _memoryService.StoreMemoryAsync(
                userId,
                MemoryType.Preference,
                preferenceDescription,
                metadata,
                cancellationToken);

            _logger.LogDebug("Stored user preference for user {UserId}: {Preference}",
                userId,
                preferenceDescription);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record user preference for user {UserId}", userId);
        }
    }

    /// <summary>
    /// Records a correction when the agent made a mistake.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="incorrectAction">What the agent did wrong.</param>
    /// <param name="correctAction">What should have been done.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task RecordCorrectionAsync(
        Guid userId,
        string incorrectAction,
        string correctAction,
        CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Recording correction for user {UserId}: {IncorrectAction}",
            userId,
            incorrectAction);

        try
        {
            var memoryContent = $"Correction: Instead of '{incorrectAction}', should do '{correctAction}'";

            var metadata = new Dictionary<string, object>
            {
                ["incorrect_action"] = incorrectAction,
                ["correct_action"] = correctAction,
                ["recorded_at"] = DateTimeOffset.UtcNow,
                ["feedback_type"] = "correction"
            };

            await _memoryService.StoreMemoryAsync(
                userId,
                MemoryType.Correction,
                memoryContent,
                metadata,
                cancellationToken);

            _logger.LogInformation("Stored correction feedback for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record correction for user {UserId}", userId);
        }
    }

    /// <summary>
    /// Analyzes patterns across recent feedback and creates insight memories.
    /// Should be run periodically (e.g., daily or weekly).
    /// </summary>
    /// <param name="userId">User ID to analyze patterns for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of generated insights.</returns>
    public async Task<List<MemoryInsight>> AnalyzeAndStorePatternsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Analyzing patterns for user {UserId}", userId);

        var insights = new List<MemoryInsight>();

        try
        {
            // Get recent feedback memories
            var recentFeedback = await _memoryService.GetRecentPatternsAsync(
                userId,
                days: 30,
                filterByType: MemoryType.Feedback,
                cancellationToken);

            if (recentFeedback.Count < 5)
            {
                _logger.LogInformation("Not enough feedback data to analyze patterns (need at least 5, have {Count})",
                    recentFeedback.Count);
                return insights;
            }

            // Analyze completion patterns
            var completionInsights = await AnalyzeCompletionPatternsAsync(
                userId,
                recentFeedback,
                cancellationToken);
            insights.AddRange(completionInsights);

            // Analyze priority patterns
            var priorityInsights = await AnalyzePriorityPatternsAsync(
                userId,
                recentFeedback,
                cancellationToken);
            insights.AddRange(priorityInsights);

            // Store insights as pattern memories
            foreach (var insight in insights)
            {
                if (insight.Confidence >= 0.6f) // Only store high-confidence insights
                {
                    var metadata = new Dictionary<string, object>
                    {
                        ["insight_type"] = insight.Type.ToString(),
                        ["confidence"] = insight.Confidence,
                        ["sample_size"] = insight.SampleSize,
                        ["generated_at"] = insight.GeneratedAt,
                        ["feedback_type"] = "pattern_insight"
                    };

                    await _memoryService.StoreMemoryAsync(
                        userId,
                        MemoryType.Insight,
                        insight.Description,
                        metadata,
                        cancellationToken);
                }
            }

            _logger.LogInformation("Generated {Count} insights for user {UserId}", insights.Count, userId);
            return insights;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze patterns for user {UserId}", userId);
            return insights;
        }
    }

    /// <summary>
    /// Analyzes task completion patterns from feedback.
    /// </summary>
    private async Task<List<MemoryInsight>> AnalyzeCompletionPatternsAsync(
        Guid userId,
        List<SemanticMemory> feedback,
        CancellationToken cancellationToken)
    {
        var insights = new List<MemoryInsight>();

        // Extract completion data
        var completionData = feedback
            .Where(f => f.Metadata.RootElement.TryGetProperty("completed", out _))
            .ToList();

        if (completionData.Count < 5)
            return insights;

        var completionRate = completionData.Count(f =>
            f.Metadata.RootElement.GetProperty("completed").GetBoolean()) / (float)completionData.Count;

        // Generate insight about overall completion rate
        if (completionRate >= 0.8f)
        {
            insights.Add(new MemoryInsight
            {
                Type = InsightType.SuccessPattern,
                Description = $"User has high task completion rate ({completionRate:P0}). Continue current task selection strategy.",
                Confidence = 0.9f,
                SampleSize = completionData.Count,
                SourceMemoryIds = completionData.Select(m => m.MemoryId).ToList(),
                SuggestedAction = "Maintain current task complexity and volume"
            });
        }
        else if (completionRate < 0.5f)
        {
            insights.Add(new MemoryInsight
            {
                Type = InsightType.AvoidancePattern,
                Description = $"User has low task completion rate ({completionRate:P0}). Consider reducing task count or complexity.",
                Confidence = 0.8f,
                SampleSize = completionData.Count,
                SourceMemoryIds = completionData.Select(m => m.MemoryId).ToList(),
                SuggestedAction = "Reduce daily task count by 30-50%"
            });
        }

        return insights;
    }

    /// <summary>
    /// Analyzes priority adjustment patterns from feedback.
    /// </summary>
    private async Task<List<MemoryInsight>> AnalyzePriorityPatternsAsync(
        Guid userId,
        List<SemanticMemory> feedback,
        CancellationToken cancellationToken)
    {
        var insights = new List<MemoryInsight>();

        // Extract priority adjustment data
        var priorityAdjustments = feedback
            .Where(f => f.Metadata.RootElement.TryGetProperty("priority_change", out _))
            .ToList();

        if (priorityAdjustments.Count < 3)
            return insights;

        // Analyze if user tends to increase or decrease priorities
        var avgChange = priorityAdjustments
            .Average(f => f.Metadata.RootElement.GetProperty("priority_change").GetInt32());

        if (avgChange > 0.5)
        {
            insights.Add(new MemoryInsight
            {
                Type = InsightType.PriorityPattern,
                Description = "User tends to increase task priorities. Consider setting initially higher priorities.",
                Confidence = 0.75f,
                SampleSize = priorityAdjustments.Count,
                SourceMemoryIds = priorityAdjustments.Select(m => m.MemoryId).ToList(),
                SuggestedAction = "Increase default priority by 1 level"
            });
        }
        else if (avgChange < -0.5)
        {
            insights.Add(new MemoryInsight
            {
                Type = InsightType.PriorityPattern,
                Description = "User tends to decrease task priorities. Consider setting initially lower priorities.",
                Confidence = 0.75f,
                SampleSize = priorityAdjustments.Count,
                SourceMemoryIds = priorityAdjustments.Select(m => m.MemoryId).ToList(),
                SuggestedAction = "Decrease default priority by 1 level"
            });
        }

        return insights;
    }

    /// <summary>
    /// Analyzes priority patterns for a specific task to learn what makes it important.
    /// </summary>
    private async Task AnalyzePriorityPatternAsync(
        Guid userId,
        string taskContent,
        int newPriority,
        CancellationToken cancellationToken)
    {
        try
        {
            // Extract keywords from high-priority tasks
            if (newPriority >= 3) // P1 or P2 in Todoist (higher number = higher priority)
            {
                var keywords = ExtractKeywords(taskContent);
                if (keywords.Any())
                {
                    var patternDescription = $"High priority tasks often contain keywords: {string.Join(", ", keywords)}";

                    var metadata = new Dictionary<string, object>
                    {
                        ["keywords"] = keywords,
                        ["priority"] = newPriority,
                        ["feedback_type"] = "priority_pattern"
                    };

                    await _memoryService.StoreMemoryAsync(
                        userId,
                        MemoryType.Pattern,
                        patternDescription,
                        metadata,
                        cancellationToken);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to analyze priority pattern for task");
        }
    }

    /// <summary>
    /// Extracts potential keywords from task content that might indicate importance.
    /// </summary>
    private List<string> ExtractKeywords(string taskContent)
    {
        var keywords = new List<string>();
        var content = taskContent.ToLowerInvariant();

        // Common high-priority indicators
        var indicators = new[] { "urgent", "asap", "important", "critical", "deadline", "meeting", "client", "boss" };

        foreach (var indicator in indicators)
        {
            if (content.Contains(indicator))
            {
                keywords.Add(indicator);
            }
        }

        return keywords;
    }
}
