using System.Text;
using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Models.Memory;
using DailyLifeManager.Core.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DailyLifeManager.Agent.Services;

/// <summary>
/// Builds contextual information from semantic memories to enhance Claude's decision-making.
/// Formats learned patterns into a prompt-friendly format.
/// </summary>
public sealed class MemoryContextBuilder
{
    private readonly ILogger<MemoryContextBuilder> _logger;
    private readonly SemanticMemoryService _memoryService;
    private readonly MemoryOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="MemoryContextBuilder"/> class.
    /// </summary>
    public MemoryContextBuilder(
        ILogger<MemoryContextBuilder> logger,
        SemanticMemoryService memoryService,
        IOptions<AgentOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _memoryService = memoryService ?? throw new ArgumentNullException(nameof(memoryService));
        _options = options?.Value?.Memory ?? throw new ArgumentNullException(nameof(options));

        _logger.LogInformation("MemoryContextBuilder initialized");
    }

    /// <summary>
    /// Builds memory context for the given user and situation.
    /// Returns formatted text to include in Claude's system prompt.
    /// </summary>
    /// <param name="userId">User ID to build context for.</param>
    /// <param name="currentSituation">Description of the current task/situation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Formatted memory context string.</returns>
    public async Task<string> BuildMemoryContextAsync(
        Guid userId,
        string currentSituation,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Building memory context for user {UserId}", userId);

        try
        {
            var contextBuilder = new StringBuilder();
            contextBuilder.AppendLine();
            contextBuilder.AppendLine("## Learned Patterns and User Preferences");
            contextBuilder.AppendLine();
            contextBuilder.AppendLine("Based on previous interactions, here are relevant insights about the user:");
            contextBuilder.AppendLine();

            // Search for memories similar to current situation
            var similarMemories = await _memoryService.SearchSimilarMemoriesAsync(
                userId,
                currentSituation,
                filterByType: null,
                maxResults: 10,
                minRelevanceScore: 0.6f,
                cancellationToken);

            // Get recent patterns
            var recentPatterns = await _memoryService.GetRecentPatternsAsync(
                userId,
                days: 30,
                filterByType: MemoryType.Pattern,
                cancellationToken);

            // Get user preferences
            var preferences = await _memoryService.GetRecentPatternsAsync(
                userId,
                days: 90,
                filterByType: MemoryType.Preference,
                cancellationToken);

            // Format similar memories
            if (similarMemories.Any())
            {
                contextBuilder.AppendLine("### Relevant Past Learnings:");
                foreach (var result in similarMemories.Take(5))
                {
                    var memory = result.Memory;
                    contextBuilder.AppendLine($"- {memory.Content}");
                    contextBuilder.AppendLine($"  (Confidence: {result.CombinedRelevance:P0}, Last used: {FormatTimeAgo(memory.LastAccessedAt)})");
                }
                contextBuilder.AppendLine();
            }

            // Format patterns by type
            var patternsByType = GroupPatternsByInsightType(recentPatterns);

            if (patternsByType.ContainsKey("temporal"))
            {
                contextBuilder.AppendLine("### Time-Based Patterns:");
                foreach (var pattern in patternsByType["temporal"])
                {
                    contextBuilder.AppendLine($"- {pattern}");
                }
                contextBuilder.AppendLine();
            }

            if (patternsByType.ContainsKey("priority"))
            {
                contextBuilder.AppendLine("### Priority Patterns:");
                foreach (var pattern in patternsByType["priority"])
                {
                    contextBuilder.AppendLine($"- {pattern}");
                }
                contextBuilder.AppendLine();
            }

            if (patternsByType.ContainsKey("workload"))
            {
                contextBuilder.AppendLine("### Workload Preferences:");
                foreach (var pattern in patternsByType["workload"])
                {
                    contextBuilder.AppendLine($"- {pattern}");
                }
                contextBuilder.AppendLine();
            }

            if (patternsByType.ContainsKey("communication"))
            {
                contextBuilder.AppendLine("### Communication Patterns:");
                foreach (var pattern in patternsByType["communication"])
                {
                    contextBuilder.AppendLine($"- {pattern}");
                }
                contextBuilder.AppendLine();
            }

            // Format preferences
            if (preferences.Any())
            {
                contextBuilder.AppendLine("### User Preferences:");
                foreach (var preference in preferences.Take(5))
                {
                    contextBuilder.AppendLine($"- {preference.Content}");
                }
                contextBuilder.AppendLine();
            }

            // Add guidance on using these patterns
            if (similarMemories.Any() || recentPatterns.Any() || preferences.Any())
            {
                contextBuilder.AppendLine("**Important:** Use these learned patterns to inform your decisions, but remain flexible.");
                contextBuilder.AppendLine("If the current situation conflicts with past patterns, prioritize the user's immediate needs.");
            }
            else
            {
                contextBuilder.AppendLine("No learned patterns available yet. This is an opportunity to learn from the user's behavior.");
                contextBuilder.AppendLine("Pay attention to their preferences and patterns to improve future recommendations.");
            }

            var context = contextBuilder.ToString();

            _logger.LogInformation(
                "Built memory context for user {UserId}: {MemoryCount} similar memories, {PatternCount} patterns, {PreferenceCount} preferences",
                userId,
                similarMemories.Count,
                recentPatterns.Count,
                preferences.Count);

            return context;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to build memory context for user {UserId}", userId);

            // Return minimal context to enable graceful degradation
            return @"
## Learned Patterns and User Preferences

Memory system temporarily unavailable. Proceeding with default behavior.
";
        }
    }

    /// <summary>
    /// Builds a compact memory summary for inclusion in shorter prompts.
    /// </summary>
    /// <param name="userId">User ID to build summary for.</param>
    /// <param name="currentSituation">Description of the current task/situation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Compact memory summary.</returns>
    public async Task<string> BuildCompactMemorySummaryAsync(
        Guid userId,
        string currentSituation,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Building compact memory summary for user {UserId}", userId);

        try
        {
            var similarMemories = await _memoryService.SearchSimilarMemoriesAsync(
                userId,
                currentSituation,
                filterByType: null,
                maxResults: 3,
                minRelevanceScore: 0.7f,
                cancellationToken);

            if (!similarMemories.Any())
            {
                return string.Empty;
            }

            var summary = new StringBuilder();
            summary.AppendLine("**Relevant learnings:**");

            foreach (var result in similarMemories)
            {
                summary.AppendLine($"• {result.Memory.Content}");
            }

            return summary.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to build compact memory summary for user {UserId}", userId);
            return string.Empty;
        }
    }

    /// <summary>
    /// Groups patterns by their inferred insight type based on content analysis.
    /// </summary>
    private Dictionary<string, List<string>> GroupPatternsByInsightType(List<SemanticMemory> patterns)
    {
        var grouped = new Dictionary<string, List<string>>
        {
            ["temporal"] = new(),
            ["priority"] = new(),
            ["workload"] = new(),
            ["communication"] = new(),
            ["other"] = new()
        };

        foreach (var pattern in patterns)
        {
            var content = pattern.Content.ToLowerInvariant();

            // Simple keyword-based classification
            if (content.Contains("morning") || content.Contains("afternoon") ||
                content.Contains("evening") || content.Contains("time") ||
                content.Contains("hour") || content.Contains("am") || content.Contains("pm"))
            {
                grouped["temporal"].Add(pattern.Content);
            }
            else if (content.Contains("priority") || content.Contains("urgent") ||
                     content.Contains("important") || content.Contains("critical"))
            {
                grouped["priority"].Add(pattern.Content);
            }
            else if (content.Contains("task") && (content.Contains("max") || content.Contains("limit") ||
                     content.Contains("prefer") && content.Contains("number")))
            {
                grouped["workload"].Add(pattern.Content);
            }
            else if (content.Contains("email") || content.Contains("sender") ||
                     content.Contains("from") || content.Contains("message"))
            {
                grouped["communication"].Add(pattern.Content);
            }
            else
            {
                grouped["other"].Add(pattern.Content);
            }
        }

        // Remove empty categories
        return grouped
            .Where(kvp => kvp.Value.Any())
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
    }

    /// <summary>
    /// Formats a timestamp as "X ago" (e.g., "2 days ago", "3 hours ago").
    /// </summary>
    private static string FormatTimeAgo(DateTimeOffset? timestamp)
    {
        if (!timestamp.HasValue)
            return "never";

        var elapsed = DateTimeOffset.UtcNow - timestamp.Value;

        if (elapsed.TotalMinutes < 1)
            return "just now";
        if (elapsed.TotalMinutes < 60)
            return $"{(int)elapsed.TotalMinutes}m ago";
        if (elapsed.TotalHours < 24)
            return $"{(int)elapsed.TotalHours}h ago";
        if (elapsed.TotalDays < 30)
            return $"{(int)elapsed.TotalDays}d ago";
        if (elapsed.TotalDays < 365)
            return $"{(int)(elapsed.TotalDays / 30)}mo ago";

        return $"{(int)(elapsed.TotalDays / 365)}y ago";
    }

    /// <summary>
    /// Builds enhanced memory context using hybrid search and pattern analysis.
    /// </summary>
    /// <param name="userId">User ID to build context for.</param>
    /// <param name="currentSituation">Description of the current task/situation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Enhanced formatted memory context string.</returns>
    public async Task<string> BuildEnhancedMemoryContextAsync(
        Guid userId,
        string currentSituation,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Building enhanced memory context for user {UserId}", userId);

        try
        {
            var contextBuilder = new StringBuilder();
            contextBuilder.AppendLine();
            contextBuilder.AppendLine("## Personalization Context");
            contextBuilder.AppendLine();
            contextBuilder.AppendLine("Based on learned patterns, user habits, and historical behavior:");
            contextBuilder.AppendLine();

            // Use hybrid search for relevant patterns
            var relevantPatterns = await RetrieveRelevantPatternsAsync(userId, currentSituation, cancellationToken);

            if (relevantPatterns.Any())
            {
                contextBuilder.AppendLine("### Relevant Past Patterns:");
                foreach (var result in relevantPatterns.Take(5))
                {
                    contextBuilder.AppendLine($"- {result.Memory.Content}");
                    contextBuilder.AppendLine($"  (Relevance: {result.HybridRelevance:P0}, {FormatTimeAgo(result.Memory.LastAccessedAt)})");
                }
                contextBuilder.AppendLine();
            }

            // Get similar day patterns (e.g., "what I usually do on Mondays")
            var similarDayPatterns = await _memoryService.GetSimilarDaysAsync(
                userId,
                DateTimeOffset.UtcNow.DayOfWeek,
                _options.PatternRetrieval.SimilarDaysLookbackWeeks,
                cancellationToken);

            if (similarDayPatterns.Any())
            {
                var dayName = DateTimeOffset.UtcNow.DayOfWeek.ToString();
                contextBuilder.AppendLine($"### Typical {dayName} Patterns:");
                foreach (var pattern in similarDayPatterns.Take(3))
                {
                    contextBuilder.AppendLine($"- {pattern.Content}");
                }
                contextBuilder.AppendLine();
            }

            // Get morning routine if applicable
            var currentHour = DateTimeOffset.UtcNow.Hour;
            if (currentHour >= 6 && currentHour < 12)
            {
                var morningRoutine = await _memoryService.GetMorningRoutineAsync(
                    userId,
                    lookbackDays: 30,
                    cancellationToken);

                if (morningRoutine.Any())
                {
                    contextBuilder.AppendLine("### Morning Routine:");
                    foreach (var routine in morningRoutine.Take(3))
                    {
                        contextBuilder.AppendLine($"- {routine.Content}");
                    }
                    contextBuilder.AppendLine();
                }
            }

            // Get user habits
            var userHabits = await _memoryService.GetUserHabitsAsync(
                userId,
                _options.PatternRetrieval.LookbackDays,
                cancellationToken);

            if (userHabits.Any())
            {
                contextBuilder.AppendLine("### User Habits & Preferences:");
                foreach (var habit in userHabits.Take(5))
                {
                    contextBuilder.AppendLine($"- **{habit.Category}**: {habit.Description}");
                    if (!string.IsNullOrEmpty(habit.Recommendation))
                    {
                        contextBuilder.AppendLine($"  Recommendation: {habit.Recommendation}");
                    }
                }
                contextBuilder.AppendLine();
            }

            // Get high-success task patterns
            var successPatterns = await _memoryService.GetHighSuccessTaskPatternsAsync(
                userId,
                _options.PatternRetrieval.MinSuccessRate,
                lookbackDays: 60,
                cancellationToken);

            if (successPatterns.Any())
            {
                contextBuilder.AppendLine("### High-Success Task Patterns:");
                foreach (var pattern in successPatterns.Take(3))
                {
                    contextBuilder.AppendLine($"- {pattern.Content}");
                }
                contextBuilder.AppendLine();
            }

            // Get recurring patterns
            var recurringPatterns = await _memoryService.GetRecurringPatternsAsync(
                userId,
                _options.PatternRetrieval.LookbackDays,
                cancellationToken);

            if (recurringPatterns.Any())
            {
                contextBuilder.AppendLine("### Recurring Patterns:");
                foreach (var pattern in recurringPatterns.Take(5))
                {
                    contextBuilder.AppendLine($"- **{pattern.Frequency}**: {pattern.Description} (confidence: {pattern.Confidence:P0})");
                }
                contextBuilder.AppendLine();
            }

            // Add personalization guidance
            if (relevantPatterns.Any() || userHabits.Any() || recurringPatterns.Any())
            {
                contextBuilder.AppendLine("---");
                contextBuilder.AppendLine("**Personalization Guidance:**");
                contextBuilder.AppendLine("- Use these learned patterns to tailor task suggestions");
                contextBuilder.AppendLine("- Respect user habits and time preferences");
                contextBuilder.AppendLine("- Prioritize tasks matching high-success patterns");
                contextBuilder.AppendLine("- Consider recurring patterns when scheduling tasks");
                contextBuilder.AppendLine("- If patterns conflict with current context, prioritize current needs");
            }
            else
            {
                contextBuilder.AppendLine("**Note:** Limited personalization data available. Continue learning from user behavior.");
            }

            var context = contextBuilder.ToString();

            _logger.LogInformation(
                "Built enhanced memory context for user {UserId}: {PatternCount} patterns, {HabitCount} habits",
                userId,
                relevantPatterns.Count,
                userHabits.Count);

            return context;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to build enhanced memory context for user {UserId}", userId);

            // Return minimal context to enable graceful degradation
            return @"
## Personalization Context

Memory system temporarily unavailable. Proceeding with default behavior.
";
        }
    }

    /// <summary>
    /// Retrieves relevant patterns using hybrid search for personalization.
    /// </summary>
    private async Task<List<HybridSearchResult>> RetrieveRelevantPatternsAsync(
        Guid userId,
        string currentSituation,
        CancellationToken cancellationToken)
    {
        var request = new PatternRetrievalRequest
        {
            UserId = userId,
            QueryText = currentSituation,
            Keywords = ExtractKeywordsFromSituation(currentSituation),
            PatternTypes = new List<MemoryType>
            {
                MemoryType.Pattern,
                MemoryType.Insight,
                MemoryType.Preference
            },
            TemporalDecayFactor = _options.PatternRetrieval.TemporalDecayFactor,
            MinRelevanceScore = _options.PatternRetrieval.MinHybridRelevance,
            MaxResults = _options.PatternRetrieval.MaxPatternsPerQuery,
            LookbackDays = _options.PatternRetrieval.LookbackDays,
            UseHybridSearch = _options.HybridSearch.EnabledByDefault
        };

        return await _memoryService.RetrieveRelevantPatternsAsync(request, cancellationToken);
    }

    /// <summary>
    /// Extracts keywords from situation description for hybrid search.
    /// </summary>
    private static List<string> ExtractKeywordsFromSituation(string situation)
    {
        var keywords = new List<string>();

        var situationLower = situation.ToLowerInvariant();

        // Task-related keywords
        if (situationLower.Contains("email"))
            keywords.Add("email");
        if (situationLower.Contains("calendar"))
            keywords.Add("calendar");
        if (situationLower.Contains("meeting"))
            keywords.Add("meeting");
        if (situationLower.Contains("todo") || situationLower.Contains("task"))
            keywords.Add("task");
        if (situationLower.Contains("daily"))
            keywords.Add("daily");
        if (situationLower.Contains("morning"))
            keywords.Add("morning");
        if (situationLower.Contains("priority"))
            keywords.Add("priority");
        if (situationLower.Contains("deadline"))
            keywords.Add("deadline");

        return keywords;
    }

    /// <summary>
    /// Builds a morning routine-specific context for task generation.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Morning routine context string.</returns>
    public async Task<string> BuildMorningRoutineContextAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Building morning routine context for user {UserId}", userId);

        try
        {
            var contextBuilder = new StringBuilder();
            contextBuilder.AppendLine("### Morning Routine Context");
            contextBuilder.AppendLine();

            var morningRoutine = await _memoryService.GetMorningRoutineAsync(userId, 30, cancellationToken);
            var mondayPatterns = await _memoryService.GetSimilarDaysAsync(userId, DayOfWeek.Monday, 8, cancellationToken);

            if (morningRoutine.Any())
            {
                contextBuilder.AppendLine("**Typical morning tasks:**");
                foreach (var routine in morningRoutine.Take(5))
                {
                    contextBuilder.AppendLine($"- {routine.Content}");
                }
                contextBuilder.AppendLine();
            }

            if (DateTimeOffset.UtcNow.DayOfWeek == DayOfWeek.Monday && mondayPatterns.Any())
            {
                contextBuilder.AppendLine("**Monday morning patterns:**");
                foreach (var pattern in mondayPatterns.Take(3))
                {
                    contextBuilder.AppendLine($"- {pattern.Content}");
                }
                contextBuilder.AppendLine();
            }

            return contextBuilder.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to build morning routine context");
            return string.Empty;
        }
    }
}
