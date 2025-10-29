using DailyLifeManager.Agent.Services;
using DailyLifeManager.Core.Entities;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Agent.Examples;

/// <summary>
/// Example demonstrating semantic memory usage in the Daily Life Manager.
/// </summary>
public class SemanticMemoryExample
{
    private readonly ILogger<SemanticMemoryExample> _logger;
    private readonly SemanticMemoryService _memoryService;
    private readonly MemoryContextBuilder _contextBuilder;
    private readonly FeedbackService _feedbackService;

    public SemanticMemoryExample(
        ILogger<SemanticMemoryExample> logger,
        SemanticMemoryService memoryService,
        MemoryContextBuilder contextBuilder,
        FeedbackService feedbackService)
    {
        _logger = logger;
        _memoryService = memoryService;
        _contextBuilder = contextBuilder;
        _feedbackService = feedbackService;
    }

    /// <summary>
    /// Example 1: Storing and retrieving user patterns.
    /// </summary>
    public async Task Example1_StoreAndRetrievePatterns(Guid userId)
    {
        _logger.LogInformation("=== Example 1: Store and Retrieve Patterns ===");

        // Store some learned patterns
        var patternId1 = await _memoryService.StoreMemoryAsync(
            userId,
            MemoryType.Pattern,
            "User completes urgent tasks first thing in the morning",
            new Dictionary<string, object>
            {
                ["time_of_day"] = "morning",
                ["priority_level"] = "high",
                ["confidence"] = 0.85
            });

        _logger.LogInformation("Stored pattern: {PatternId}", patternId1);

        var patternId2 = await _memoryService.StoreMemoryAsync(
            userId,
            MemoryType.Pattern,
            "Emails from boss@company.com always require same-day response",
            new Dictionary<string, object>
            {
                ["sender"] = "boss@company.com",
                ["response_time"] = "same_day",
                ["confidence"] = 0.92
            });

        _logger.LogInformation("Stored pattern: {PatternId}", patternId2);

        // Search for similar patterns
        var similarMemories = await _memoryService.SearchSimilarMemoriesAsync(
            userId,
            "How should I prioritize my tasks today?",
            filterByType: MemoryType.Pattern,
            maxResults: 5,
            minRelevanceScore: 0.6f);

        _logger.LogInformation("Found {Count} similar patterns:", similarMemories.Count);
        foreach (var result in similarMemories)
        {
            _logger.LogInformation(
                "- {Content} (Similarity: {Score:P0})",
                result.Memory.Content,
                result.SimilarityScore);
        }
    }

    /// <summary>
    /// Example 2: Recording user feedback and learning.
    /// </summary>
    public async Task Example2_RecordFeedbackAndLearn(Guid userId)
    {
        _logger.LogInformation("=== Example 2: Record Feedback and Learn ===");

        // Simulate user completing tasks
        await _feedbackService.RecordTaskCompletionAsync(
            userId,
            "Write project proposal",
            completed: true,
            contextMetadata: new Dictionary<string, object>
            {
                ["priority"] = 4,
                ["estimated_time"] = "2 hours",
                ["actual_time"] = "1.5 hours"
            });

        await _feedbackService.RecordTaskCompletionAsync(
            userId,
            "Review design mockups",
            completed: true,
            contextMetadata: new Dictionary<string, object>
            {
                ["priority"] = 3,
                ["estimated_time"] = "1 hour",
                ["actual_time"] = "1 hour"
            });

        // Simulate user adjusting priorities
        await _feedbackService.RecordPriorityAdjustmentAsync(
            userId,
            "Team standup meeting",
            oldPriority: 2,
            newPriority: 4);

        _logger.LogInformation("Recorded 3 feedback entries");

        // Wait a bit, then analyze patterns
        await Task.Delay(1000);

        var insights = await _feedbackService.AnalyzeAndStorePatternsAsync(userId);
        _logger.LogInformation("Generated {Count} insights from recent feedback", insights.Count);

        foreach (var insight in insights)
        {
            _logger.LogInformation(
                "Insight: {Type} - {Description} (Confidence: {Confidence:P0})",
                insight.Type,
                insight.Description,
                insight.Confidence);

            if (!string.IsNullOrEmpty(insight.SuggestedAction))
            {
                _logger.LogInformation("  Suggested Action: {Action}", insight.SuggestedAction);
            }
        }
    }

    /// <summary>
    /// Example 3: Building memory context for Claude.
    /// </summary>
    public async Task Example3_BuildMemoryContext(Guid userId)
    {
        _logger.LogInformation("=== Example 3: Build Memory Context ===");

        // First, store some preferences and patterns
        await _memoryService.StoreMemoryAsync(
            userId,
            MemoryType.Preference,
            "User prefers workout tasks scheduled between 6 AM - 8 AM");

        await _memoryService.StoreMemoryAsync(
            userId,
            MemoryType.Preference,
            "User prefers maximum 3-4 tasks per day when recovery score is below 60%");

        await _memoryService.StoreMemoryAsync(
            userId,
            MemoryType.Pattern,
            "Calendar events with 'standup' are typically lower priority than client meetings");

        // Build context for a current situation
        var context = await _contextBuilder.BuildMemoryContextAsync(
            userId,
            "User needs to plan tasks for tomorrow. Current recovery score is 55%.");

        _logger.LogInformation("Built memory context:");
        _logger.LogInformation("{Context}", context);

        // This context would be appended to Claude's prompt
    }

    /// <summary>
    /// Example 4: Getting memory statistics.
    /// </summary>
    public async Task Example4_MemoryStatistics(Guid userId)
    {
        _logger.LogInformation("=== Example 4: Memory Statistics ===");

        var stats = await _memoryService.GetMemoryStatsAsync(userId);

        _logger.LogInformation("Memory Statistics for User {UserId}:", userId);
        _logger.LogInformation("- Active Memories: {Count}", stats.TotalActiveMemories);
        _logger.LogInformation("- Inactive Memories: {Count}", stats.TotalInactiveMemories);
        _logger.LogInformation("- Average Relevance: {Score:P0}", stats.AverageRelevanceScore);
        _logger.LogInformation("- Recent Memories (7d): {Count}", stats.RecentMemoryCount);
        _logger.LogInformation("- Average Age: {Days:F1} days", stats.AverageMemoryAgeDays);
        _logger.LogInformation("- Total Storage: {Size:F2} KB", stats.TotalStorageBytes / 1024.0);

        _logger.LogInformation("Memories by Type:");
        foreach (var (type, count) in stats.MemoriesByType)
        {
            _logger.LogInformation("  - {Type}: {Count}", type, count);
        }

        if (stats.TopAccessedMemories.Any())
        {
            _logger.LogInformation("Most Accessed Memories:");
            foreach (var memory in stats.TopAccessedMemories.Take(5))
            {
                _logger.LogInformation(
                    "  - {Preview} (accessed {Count}x, relevance: {Score:P0})",
                    memory.ContentPreview,
                    memory.AccessCount,
                    memory.RelevanceScore);
            }
        }
    }

    /// <summary>
    /// Example 5: Recording user preferences and corrections.
    /// </summary>
    public async Task Example5_PreferencesAndCorrections(Guid userId)
    {
        _logger.LogInformation("=== Example 5: Preferences and Corrections ===");

        // Record explicit preferences
        await _feedbackService.RecordUserPreferenceAsync(
            userId,
            "User prefers tasks with actionable verbs like 'Draft', 'Review', 'Send' rather than vague terms",
            new Dictionary<string, object>
            {
                ["category"] = "task_naming",
                ["examples"] = new[] { "Draft", "Review", "Send" }
            });

        await _feedbackService.RecordUserPreferenceAsync(
            userId,
            "User likes tasks grouped by project or context",
            new Dictionary<string, object>
            {
                ["category"] = "task_organization"
            });

        _logger.LogInformation("Recorded 2 user preferences");

        // Record corrections when agent makes mistakes
        await _feedbackService.RecordCorrectionAsync(
            userId,
            incorrectAction: "Created 10 tasks when user was tired",
            correctAction: "Create maximum 5 tasks when recovery score is below 60%");

        await _feedbackService.RecordCorrectionAsync(
            userId,
            incorrectAction: "Scheduled meeting tasks early morning",
            correctAction: "Schedule meeting tasks after 9 AM unless marked as urgent");

        _logger.LogInformation("Recorded 2 corrections");

        // Query corrections
        var corrections = await _memoryService.SearchSimilarMemoriesAsync(
            userId,
            "How many tasks should I create?",
            filterByType: MemoryType.Correction,
            maxResults: 3);

        _logger.LogInformation("Found {Count} relevant corrections:", corrections.Count);
        foreach (var result in corrections)
        {
            _logger.LogInformation("  - {Content}", result.Memory.Content);
        }
    }

    /// <summary>
    /// Example 6: Complete workflow with memory integration.
    /// </summary>
    public async Task Example6_CompleteWorkflow(Guid userId)
    {
        _logger.LogInformation("=== Example 6: Complete Workflow ===");

        // Step 1: Build context from memories
        var situation = "User wants to plan daily tasks. Today is Monday, recovery score is 75%, calendar has 3 meetings.";
        var memoryContext = await _contextBuilder.BuildMemoryContextAsync(userId, situation);

        _logger.LogInformation("Memory context retrieved ({Length} chars)", memoryContext.Length);

        // Step 2: Simulate agent creating tasks (normally done by Claude)
        var createdTasks = new List<string>
        {
            "Review client proposal (P4)",
            "Team standup at 10 AM (P2)",
            "Draft quarterly report (P3)",
            "1:1 with manager at 2 PM (P3)"
        };

        _logger.LogInformation("Agent created {Count} tasks", createdTasks.Count);

        // Step 3: Record successful execution
        await _feedbackService.RecordSuccessfulExecutionAsync(
            userId,
            "daily_todo_generation",
            new Dictionary<string, object>
            {
                ["task_count"] = createdTasks.Count,
                ["email_count"] = 5,
                ["calendar_events"] = 3,
                ["recovery_score"] = 75,
                ["memory_context_used"] = true
            });

        _logger.LogInformation("Recorded successful execution");

        // Step 4: Simulate user completing tasks
        foreach (var task in createdTasks.Take(3))
        {
            await _feedbackService.RecordTaskCompletionAsync(
                userId,
                task,
                completed: true);
        }

        _logger.LogInformation("Recorded task completions");

        // Step 5: Analyze and generate insights
        var insights = await _feedbackService.AnalyzeAndStorePatternsAsync(userId);

        _logger.LogInformation("Workflow complete. Generated {Count} insights", insights.Count);
    }

    /// <summary>
    /// Example 7: Memory cleanup and maintenance.
    /// </summary>
    public async Task Example7_MemoryMaintenance(Guid userId)
    {
        _logger.LogInformation("=== Example 7: Memory Maintenance ===");

        // Get stats before cleanup
        var statsBefore = await _memoryService.GetMemoryStatsAsync(userId);
        _logger.LogInformation("Before cleanup:");
        _logger.LogInformation("- Active: {Active}, Inactive: {Inactive}",
            statsBefore.TotalActiveMemories,
            statsBefore.TotalInactiveMemories);

        // Run cleanup (expires old, low-relevance memories)
        await _memoryService.CleanupOldMemoriesAsync();
        _logger.LogInformation("Cleanup completed");

        // Get stats after cleanup
        var statsAfter = await _memoryService.GetMemoryStatsAsync(userId);
        _logger.LogInformation("After cleanup:");
        _logger.LogInformation("- Active: {Active}, Inactive: {Inactive}",
            statsAfter.TotalActiveMemories,
            statsAfter.TotalInactiveMemories);

        var cleaned = statsBefore.TotalActiveMemories - statsAfter.TotalActiveMemories;
        if (cleaned > 0)
        {
            _logger.LogInformation("Cleaned up {Count} old memories", cleaned);
        }
        else
        {
            _logger.LogInformation("No memories needed cleanup");
        }
    }

    /// <summary>
    /// Runs all examples in sequence.
    /// </summary>
    public async Task RunAllExamples(Guid userId)
    {
        try
        {
            await Example1_StoreAndRetrievePatterns(userId);
            await Task.Delay(1000);

            await Example2_RecordFeedbackAndLearn(userId);
            await Task.Delay(1000);

            await Example3_BuildMemoryContext(userId);
            await Task.Delay(1000);

            await Example4_MemoryStatistics(userId);
            await Task.Delay(1000);

            await Example5_PreferencesAndCorrections(userId);
            await Task.Delay(1000);

            await Example6_CompleteWorkflow(userId);
            await Task.Delay(1000);

            await Example7_MemoryMaintenance(userId);

            _logger.LogInformation("=== All Examples Completed Successfully ===");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running examples");
            throw;
        }
    }
}
