using DailyLifeManager.Agent.Models.Memory;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Infrastructure.Repositories;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Agent.Services;

/// <summary>
/// Service for analyzing patterns, detecting recurring behaviors, and identifying user habits.
/// Provides advanced pattern detection beyond basic feedback analysis.
/// </summary>
public sealed class PatternAnalyzerService
{
    private readonly ILogger<PatternAnalyzerService> _logger;
    private readonly ISemanticMemoryRepository _memoryRepository;

    public PatternAnalyzerService(
        ILogger<PatternAnalyzerService> logger,
        ISemanticMemoryRepository memoryRepository)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _memoryRepository = memoryRepository ?? throw new ArgumentNullException(nameof(memoryRepository));

        _logger.LogInformation("PatternAnalyzerService initialized");
    }

    /// <summary>
    /// Detects recurring patterns from user memories.
    /// </summary>
    /// <param name="userId">User ID to analyze patterns for.</param>
    /// <param name="lookbackDays">Number of days to look back.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of detected recurring patterns.</returns>
    public async Task<List<RecurringPattern>> DetectRecurringPatternsAsync(
        Guid userId,
        int lookbackDays = 90,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Detecting recurring patterns for user {UserId}", userId);

        var patterns = new List<RecurringPattern>();

        try
        {
            var startDate = DateTimeOffset.UtcNow.AddDays(-lookbackDays);
            var endDate = DateTimeOffset.UtcNow;

            // Get pattern and insight memories
            var patternMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate,
                MemoryType.Pattern);

            var insightMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate,
                MemoryType.Insight);

            var allMemories = patternMemories.Concat(insightMemories).ToList();

            if (allMemories.Count < 3)
            {
                _logger.LogInformation("Not enough memory data to detect patterns (need at least 3, have {Count})",
                    allMemories.Count);
                return patterns;
            }

            // Detect daily patterns
            patterns.AddRange(await DetectDailyPatternsAsync(userId, allMemories));

            // Detect weekly patterns
            patterns.AddRange(await DetectWeeklyPatternsAsync(userId, allMemories));

            // Detect temporal patterns
            patterns.AddRange(await DetectTemporalPatternsAsync(userId, allMemories));

            _logger.LogInformation("Detected {Count} recurring patterns for user {UserId}",
                patterns.Count, userId);

            return patterns;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to detect recurring patterns for user {UserId}", userId);
            return patterns;
        }
    }

    /// <summary>
    /// Identifies user habits from behavior patterns.
    /// </summary>
    /// <param name="userId">User ID to analyze habits for.</param>
    /// <param name="lookbackDays">Number of days to look back.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of identified user habits.</returns>
    public async Task<List<UserHabit>> IdentifyUserHabitsAsync(
        Guid userId,
        int lookbackDays = 90,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Identifying user habits for user {UserId}", userId);

        var habits = new List<UserHabit>();

        try
        {
            var startDate = DateTimeOffset.UtcNow.AddDays(-lookbackDays);
            var endDate = DateTimeOffset.UtcNow;

            // Get all feedback memories
            var feedbackMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate,
                MemoryType.Feedback);

            if (feedbackMemories.Count() < 10)
            {
                _logger.LogInformation("Not enough feedback data to identify habits (need at least 10, have {Count})",
                    feedbackMemories.Count());
                return habits;
            }

            // Analyze time preferences
            var timeHabits = AnalyzeTimePreferences(feedbackMemories.ToList());
            habits.AddRange(timeHabits);

            // Analyze workload preferences
            var workloadHabits = AnalyzeWorkloadPreferences(feedbackMemories.ToList());
            habits.AddRange(workloadHabits);

            // Analyze task completion patterns
            var completionHabits = AnalyzeCompletionPatterns(feedbackMemories.ToList());
            habits.AddRange(completionHabits);

            _logger.LogInformation("Identified {Count} user habits for user {UserId}",
                habits.Count, userId);

            return habits;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to identify user habits for user {UserId}", userId);
            return habits;
        }
    }

    /// <summary>
    /// Extracts productivity insights from user behavior.
    /// </summary>
    /// <param name="userId">User ID to analyze.</param>
    /// <param name="lookbackDays">Number of days to look back.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of productivity insights.</returns>
    public async Task<List<MemoryInsight>> ExtractProductivityInsightsAsync(
        Guid userId,
        int lookbackDays = 30,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Extracting productivity insights for user {UserId}", userId);

        var insights = new List<MemoryInsight>();

        try
        {
            var startDate = DateTimeOffset.UtcNow.AddDays(-lookbackDays);
            var endDate = DateTimeOffset.UtcNow;

            var feedbackMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate,
                MemoryType.Feedback);

            var feedbackList = feedbackMemories.ToList();

            if (feedbackList.Count < 5)
            {
                _logger.LogInformation("Not enough feedback data for productivity insights");
                return insights;
            }

            // Analyze completion rates
            var completionData = feedbackList
                .Where(f => f.Metadata.RootElement.TryGetProperty("completed", out _))
                .ToList();

            if (completionData.Any())
            {
                var completionRate = completionData.Count(f =>
                    f.Metadata.RootElement.GetProperty("completed").GetBoolean()) /
                    (float)completionData.Count;

                insights.Add(new MemoryInsight
                {
                    Type = InsightType.SuccessPattern,
                    Description = $"Overall task completion rate: {completionRate:P0} ({completionData.Count} tasks analyzed)",
                    Confidence = Math.Min(0.9f, completionData.Count / 50.0f),
                    SampleSize = completionData.Count,
                    SourceMemoryIds = completionData.Select(m => m.MemoryId).ToList(),
                    SuggestedAction = completionRate < 0.7f
                        ? "Consider reducing task count or breaking down complex tasks"
                        : "Current workload is manageable",
                    Metadata = new Dictionary<string, object>
                    {
                        ["completion_rate"] = completionRate,
                        ["completed_count"] = completionData.Count(f => f.Metadata.RootElement.GetProperty("completed").GetBoolean()),
                        ["total_count"] = completionData.Count
                    }
                });
            }

            // Analyze procrastination patterns
            var procrastinationInsights = AnalyzeProcrastinationPatterns(feedbackList);
            insights.AddRange(procrastinationInsights);

            _logger.LogInformation("Extracted {Count} productivity insights for user {UserId}",
                insights.Count, userId);

            return insights;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to extract productivity insights for user {UserId}", userId);
            return insights;
        }
    }

    /// <summary>
    /// Detects context switches (work/personal/health transitions).
    /// </summary>
    /// <param name="userId">User ID to analyze.</param>
    /// <param name="lookbackDays">Number of days to look back.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Dictionary of context switch patterns.</returns>
    public async Task<Dictionary<string, int>> DetectContextSwitchesAsync(
        Guid userId,
        int lookbackDays = 30,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Detecting context switches for user {UserId}", userId);

        var contextSwitches = new Dictionary<string, int>();

        try
        {
            var startDate = DateTimeOffset.UtcNow.AddDays(-lookbackDays);
            var endDate = DateTimeOffset.UtcNow;

            var allMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate);

            var memoryList = allMemories.OrderBy(m => m.CreatedAt).ToList();

            string? lastContext = null;
            int switchCount = 0;

            foreach (var memory in memoryList)
            {
                var currentContext = DetermineContext(memory.Content);

                if (lastContext != null && currentContext != lastContext)
                {
                    var switchKey = $"{lastContext}_to_{currentContext}";
                    if (!contextSwitches.ContainsKey(switchKey))
                    {
                        contextSwitches[switchKey] = 0;
                    }
                    contextSwitches[switchKey]++;
                    switchCount++;
                }

                lastContext = currentContext;
            }

            _logger.LogInformation("Detected {Count} context switches for user {UserId}",
                switchCount, userId);

            return contextSwitches;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to detect context switches for user {UserId}", userId);
            return contextSwitches;
        }
    }

    // Private helper methods

    private async Task<List<RecurringPattern>> DetectDailyPatternsAsync(Guid userId, List<SemanticMemory> memories)
    {
        var patterns = new List<RecurringPattern>();

        // Group memories by content similarity (simple approach)
        var contentGroups = memories
            .GroupBy(m => NormalizeContent(m.Content))
            .Where(g => g.Count() >= 3) // At least 3 occurrences
            .ToList();

        foreach (var group in contentGroups)
        {
            var occurrences = group.Count();
            var daySpan = (group.Max(m => m.CreatedAt) - group.Min(m => m.CreatedAt)).TotalDays;

            if (daySpan > 0 && daySpan <= 90)
            {
                var frequency = occurrences / daySpan;

                if (frequency >= 0.8) // Almost daily
                {
                    patterns.Add(new RecurringPattern
                    {
                        Frequency = PatternFrequency.Daily,
                        Description = $"Daily pattern: {group.Key}",
                        Category = "Temporal",
                        Confidence = Math.Min(0.95f, (float)(occurrences / 30.0)),
                        Occurrences = occurrences,
                        SupportingMemoryIds = group.Select(m => m.MemoryId).ToList(),
                        FirstDetected = group.Min(m => m.CreatedAt),
                        LastObserved = group.Max(m => m.CreatedAt)
                    });
                }
            }
        }

        return patterns;
    }

    private async Task<List<RecurringPattern>> DetectWeeklyPatternsAsync(Guid userId, List<SemanticMemory> memories)
    {
        var patterns = new List<RecurringPattern>();

        // Group by day of week
        var dayGroups = memories
            .GroupBy(m => m.CreatedAt.DayOfWeek)
            .Where(g => g.Count() >= 2)
            .ToList();

        foreach (var group in dayGroups)
        {
            var dayOfWeek = group.Key;
            var contentPatterns = group
                .GroupBy(m => NormalizeContent(m.Content))
                .Where(g => g.Count() >= 2)
                .ToList();

            foreach (var contentPattern in contentPatterns)
            {
                patterns.Add(new RecurringPattern
                {
                    Frequency = PatternFrequency.Weekly,
                    Description = $"Weekly pattern on {dayOfWeek}: {contentPattern.Key}",
                    Category = "Temporal",
                    Confidence = Math.Min(0.9f, (float)(contentPattern.Count() / 4.0)),
                    Occurrences = contentPattern.Count(),
                    SupportingMemoryIds = contentPattern.Select(m => m.MemoryId).ToList(),
                    FirstDetected = contentPattern.Min(m => m.CreatedAt),
                    LastObserved = contentPattern.Max(m => m.CreatedAt),
                    Metadata = new Dictionary<string, object>
                    {
                        ["day_of_week"] = dayOfWeek.ToString()
                    }
                });
            }
        }

        return patterns;
    }

    private async Task<List<RecurringPattern>> DetectTemporalPatternsAsync(Guid userId, List<SemanticMemory> memories)
    {
        var patterns = new List<RecurringPattern>();

        // Analyze time-of-day patterns
        var morningMemories = memories.Where(m => m.CreatedAt.Hour >= 6 && m.CreatedAt.Hour < 12).ToList();
        var afternoonMemories = memories.Where(m => m.CreatedAt.Hour >= 12 && m.CreatedAt.Hour < 18).ToList();
        var eveningMemories = memories.Where(m => m.CreatedAt.Hour >= 18 || m.CreatedAt.Hour < 6).ToList();

        if (morningMemories.Count >= 5)
        {
            patterns.Add(new RecurringPattern
            {
                Frequency = PatternFrequency.Daily,
                Description = $"Morning activity pattern ({morningMemories.Count} occurrences)",
                Category = "Temporal",
                Confidence = Math.Min(0.85f, morningMemories.Count / 20.0f),
                Occurrences = morningMemories.Count,
                SupportingMemoryIds = morningMemories.Select(m => m.MemoryId).ToList(),
                FirstDetected = morningMemories.Min(m => m.CreatedAt),
                LastObserved = morningMemories.Max(m => m.CreatedAt),
                Metadata = new Dictionary<string, object>
                {
                    ["time_period"] = "morning"
                }
            });
        }

        return patterns;
    }

    private List<UserHabit> AnalyzeTimePreferences(List<SemanticMemory> feedbackMemories)
    {
        var habits = new List<UserHabit>();

        // Analyze preferred working hours based on task completion
        var completedTasks = feedbackMemories
            .Where(f => f.Metadata.RootElement.TryGetProperty("completed", out var completed) &&
                       completed.GetBoolean())
            .ToList();

        if (completedTasks.Count >= 10)
        {
            var hourDistribution = completedTasks
                .GroupBy(m => m.CreatedAt.Hour)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault();

            if (hourDistribution != null && hourDistribution.Count() >= 3)
            {
                var peakHour = hourDistribution.Key;
                var timeOfDay = peakHour >= 6 && peakHour < 12 ? "morning" :
                               peakHour >= 12 && peakHour < 18 ? "afternoon" : "evening";

                habits.Add(new UserHabit
                {
                    Category = "time_preference",
                    Description = $"Most productive during {timeOfDay} hours (peak: {peakHour}:00)",
                    Strength = Math.Min(0.9f, hourDistribution.Count() / (float)completedTasks.Count),
                    SuccessRate = 1.0f, // All tasks in this group were completed
                    SampleSize = hourDistribution.Count(),
                    FirstDetected = hourDistribution.Min(m => m.CreatedAt),
                    LastObserved = hourDistribution.Max(m => m.CreatedAt),
                    Recommendation = $"Schedule important tasks during {timeOfDay} when productivity is highest",
                    Metadata = new Dictionary<string, object>
                    {
                        ["peak_hour"] = peakHour,
                        ["time_of_day"] = timeOfDay
                    }
                });
            }
        }

        return habits;
    }

    private List<UserHabit> AnalyzeWorkloadPreferences(List<SemanticMemory> feedbackMemories)
    {
        var habits = new List<UserHabit>();

        // Analyze preferred task count per day
        var tasksByDay = feedbackMemories
            .GroupBy(m => m.CreatedAt.Date)
            .Select(g => new
            {
                Date = g.Key,
                TaskCount = g.Count(),
                CompletionRate = g.Count(m =>
                    m.Metadata.RootElement.TryGetProperty("completed", out var completed) &&
                    completed.GetBoolean()) / (float)g.Count()
            })
            .Where(x => x.CompletionRate >= 0.7f) // Only consider successful days
            .ToList();

        if (tasksByDay.Count >= 5)
        {
            var avgTaskCount = tasksByDay.Average(x => x.TaskCount);
            var successfulDays = tasksByDay.Count(x => x.CompletionRate >= 0.8f);

            habits.Add(new UserHabit
            {
                Category = "workload_preference",
                Description = $"Optimal task count: {avgTaskCount:F0} tasks per day",
                Strength = Math.Min(0.85f, successfulDays / (float)tasksByDay.Count),
                SuccessRate = tasksByDay.Average(x => x.CompletionRate),
                SampleSize = tasksByDay.Count,
                Recommendation = $"Aim for {Math.Round(avgTaskCount)} tasks per day for optimal completion rate",
                Metadata = new Dictionary<string, object>
                {
                    ["avg_task_count"] = avgTaskCount,
                    ["successful_days"] = successfulDays
                }
            });
        }

        return habits;
    }

    private List<UserHabit> AnalyzeCompletionPatterns(List<SemanticMemory> feedbackMemories)
    {
        var habits = new List<UserHabit>();

        // Analyze task types that are completed vs avoided
        var completedTasks = feedbackMemories
            .Where(f => f.Metadata.RootElement.TryGetProperty("completed", out var completed) &&
                       completed.GetBoolean())
            .ToList();

        var incompleteTasks = feedbackMemories
            .Where(f => f.Metadata.RootElement.TryGetProperty("completed", out var completed) &&
                       !completed.GetBoolean())
            .ToList();

        if (completedTasks.Count >= 5 && incompleteTasks.Count >= 2)
        {
            // Simple keyword analysis
            var completedKeywords = ExtractCommonKeywords(completedTasks.Select(t => t.Content).ToList());
            var incompleteKeywords = ExtractCommonKeywords(incompleteTasks.Select(t => t.Content).ToList());

            if (completedKeywords.Any())
            {
                habits.Add(new UserHabit
                {
                    Category = "task_completion",
                    Description = $"High success rate with tasks containing: {string.Join(", ", completedKeywords.Take(3))}",
                    Strength = 0.75f,
                    SuccessRate = completedTasks.Count / (float)(completedTasks.Count + incompleteTasks.Count),
                    SampleSize = completedTasks.Count,
                    Recommendation = "Prioritize tasks matching successful patterns",
                    Metadata = new Dictionary<string, object>
                    {
                        ["success_keywords"] = completedKeywords
                    }
                });
            }
        }

        return habits;
    }

    private List<MemoryInsight> AnalyzeProcrastinationPatterns(List<SemanticMemory> feedbackMemories)
    {
        var insights = new List<MemoryInsight>();

        // Analyze tasks that were not completed
        var incompleteTasks = feedbackMemories
            .Where(f => f.Metadata.RootElement.TryGetProperty("completed", out var completed) &&
                       !completed.GetBoolean())
            .ToList();

        if (incompleteTasks.Count >= 3)
        {
            var keywords = ExtractCommonKeywords(incompleteTasks.Select(t => t.Content).ToList());

            if (keywords.Any())
            {
                insights.Add(new MemoryInsight
                {
                    Type = InsightType.AvoidancePattern,
                    Description = $"Procrastination pattern detected for tasks containing: {string.Join(", ", keywords.Take(3))}",
                    Confidence = Math.Min(0.8f, incompleteTasks.Count / 10.0f),
                    SampleSize = incompleteTasks.Count,
                    SourceMemoryIds = incompleteTasks.Select(m => m.MemoryId).ToList(),
                    SuggestedAction = "Break down these tasks into smaller, more manageable chunks",
                    Metadata = new Dictionary<string, object>
                    {
                        ["avoidance_keywords"] = keywords
                    }
                });
            }
        }

        return insights;
    }

    private string NormalizeContent(string content)
    {
        // Simple normalization: lowercase, remove extra spaces, take first 50 chars
        var normalized = content.ToLowerInvariant().Trim();
        normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s+", " ");
        return normalized.Length > 50 ? normalized[..50] : normalized;
    }

    private string DetermineContext(string content)
    {
        var lowerContent = content.ToLowerInvariant();

        if (lowerContent.Contains("work") || lowerContent.Contains("meeting") ||
            lowerContent.Contains("project") || lowerContent.Contains("deadline"))
            return "work";

        if (lowerContent.Contains("health") || lowerContent.Contains("exercise") ||
            lowerContent.Contains("sleep") || lowerContent.Contains("recovery"))
            return "health";

        if (lowerContent.Contains("personal") || lowerContent.Contains("family") ||
            lowerContent.Contains("home") || lowerContent.Contains("social"))
            return "personal";

        return "general";
    }

    private List<string> ExtractCommonKeywords(List<string> contents)
    {
        var allWords = new List<string>();

        foreach (var content in contents)
        {
            var words = content.ToLowerInvariant()
                .Split(new[] { ' ', ',', '.', ';', ':', '\n', '\r' },
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(w => w.Length > 4)
                .ToList();

            allWords.AddRange(words);
        }

        return allWords
            .GroupBy(w => w)
            .OrderByDescending(g => g.Count())
            .Where(g => g.Count() >= 2)
            .Select(g => g.Key)
            .Take(5)
            .ToList();
    }
}
