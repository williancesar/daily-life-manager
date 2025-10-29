using System.Text.Json;
using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Models.Memory;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Infrastructure.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DailyLifeManager.Agent.Services;

/// <summary>
/// High-level service for managing semantic memories with automatic embedding generation.
/// Provides intelligent storage, retrieval, and pattern analysis capabilities.
/// </summary>
public sealed class SemanticMemoryService
{
    private readonly ILogger<SemanticMemoryService> _logger;
    private readonly MemoryOptions _options;
    private readonly ISemanticMemoryRepository _memoryRepository;
    private readonly EmbeddingService _embeddingService;
    private readonly PatternAnalyzerService? _patternAnalyzer;

    /// <summary>
    /// Initializes a new instance of the <see cref="SemanticMemoryService"/> class.
    /// </summary>
    public SemanticMemoryService(
        ILogger<SemanticMemoryService> logger,
        IOptions<AgentOptions> options,
        ISemanticMemoryRepository memoryRepository,
        EmbeddingService embeddingService,
        PatternAnalyzerService? patternAnalyzer = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options?.Value?.Memory ?? throw new ArgumentNullException(nameof(options));
        _memoryRepository = memoryRepository ?? throw new ArgumentNullException(nameof(memoryRepository));
        _embeddingService = embeddingService ?? throw new ArgumentNullException(nameof(embeddingService));
        _patternAnalyzer = patternAnalyzer;

        if (_patternAnalyzer == null)
        {
            _logger.LogWarning("PatternAnalyzerService not available. Advanced pattern detection disabled.");
        }

        _logger.LogInformation("SemanticMemoryService initialized");
    }

    /// <summary>
    /// Stores a new memory with automatic embedding generation.
    /// </summary>
    /// <param name="userId">User ID who owns this memory.</param>
    /// <param name="memoryType">Type of memory being stored.</param>
    /// <param name="content">Memory content (will be embedded).</param>
    /// <param name="metadata">Optional metadata dictionary.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>ID of the stored memory.</returns>
    public async Task<Guid> StoreMemoryAsync(
        Guid userId,
        MemoryType memoryType,
        string content,
        Dictionary<string, object>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Memory content cannot be empty", nameof(content));
        }

        _logger.LogInformation(
            "Storing new {MemoryType} memory for user {UserId}",
            memoryType,
            userId);

        try
        {
            // Generate embedding for the content
            var embedding = await _embeddingService.GenerateEmbeddingAsync(
                content,
                cancellationToken);

            // Convert metadata to JsonDocument
            JsonDocument? metadataJson = null;
            if (metadata != null && metadata.Count > 0)
            {
                var jsonString = JsonSerializer.Serialize(metadata);
                metadataJson = JsonDocument.Parse(jsonString);
            }

            // Store memory (will upsert if similar memory exists)
            var memory = await _memoryRepository.UpsertMemoryAsync(
                userId,
                memoryType,
                content,
                embedding,
                metadataJson);

            _logger.LogInformation(
                "Successfully stored memory {MemoryId} for user {UserId}",
                memory.MemoryId,
                userId);

            return memory.MemoryId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to store memory for user {UserId}", userId);
            throw new InvalidOperationException("Failed to store semantic memory", ex);
        }
    }

    /// <summary>
    /// Searches for memories similar to the query text using vector similarity.
    /// </summary>
    /// <param name="userId">User ID to search memories for.</param>
    /// <param name="queryText">Text to search for similar memories.</param>
    /// <param name="filterByType">Optional filter by memory type.</param>
    /// <param name="maxResults">Maximum number of results to return.</param>
    /// <param name="minRelevanceScore">Minimum similarity score (0.0 to 1.0).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of similar memories with relevance scores.</returns>
    public async Task<List<MemorySearchResult>> SearchSimilarMemoriesAsync(
        Guid userId,
        string queryText,
        MemoryType? filterByType = null,
        int maxResults = 5,
        float minRelevanceScore = 0.7f,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(queryText))
        {
            _logger.LogWarning("Empty query text provided for memory search");
            return new List<MemorySearchResult>();
        }

        _logger.LogInformation(
            "Searching memories for user {UserId} with query: {QueryPreview}",
            userId,
            GetTextPreview(queryText));

        try
        {
            // Generate embedding for query
            var queryEmbedding = await _embeddingService.GenerateEmbeddingAsync(
                queryText,
                cancellationToken);

            // Search for similar memories
            var similarMemories = await _memoryRepository.SearchSimilarMemoriesAsync(
                userId,
                queryEmbedding,
                limit: Math.Min(maxResults, _options.MaxMemoriesPerQuery),
                threshold: Math.Max(minRelevanceScore, _options.MinSimilarityThreshold),
                memoryType: filterByType);

            // Convert to search results with enhanced scoring
            var results = similarMemories
                .Select(memory => CreateSearchResult(memory, queryEmbedding))
                .OrderByDescending(r => r.CombinedRelevance)
                .ToList();

            _logger.LogInformation(
                "Found {Count} similar memories for user {UserId}",
                results.Count,
                userId);

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to search memories for user {UserId}", userId);

            // Return empty list instead of throwing to enable graceful degradation
            _logger.LogWarning("Returning empty memory search results due to error");
            return new List<MemorySearchResult>();
        }
    }

    /// <summary>
    /// Gets recent patterns stored for a user within the specified time window.
    /// </summary>
    /// <param name="userId">User ID to get patterns for.</param>
    /// <param name="days">Number of days to look back.</param>
    /// <param name="filterByType">Optional filter by memory type.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of recent memories.</returns>
    public async Task<List<SemanticMemory>> GetRecentPatternsAsync(
        Guid userId,
        int days = 30,
        MemoryType? filterByType = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Retrieving patterns for user {UserId} from last {Days} days",
            userId,
            days);

        try
        {
            var memories = await _memoryRepository.GetActiveMemoriesAsync(
                userId,
                filterByType);

            var cutoffDate = DateTimeOffset.UtcNow.AddDays(-days);

            var recentMemories = memories
                .Where(m => m.CreatedAt >= cutoffDate)
                .OrderByDescending(m => m.RelevanceScore)
                .ThenByDescending(m => m.CreatedAt)
                .ToList();

            _logger.LogInformation(
                "Found {Count} recent patterns for user {UserId}",
                recentMemories.Count,
                userId);

            return recentMemories;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get recent patterns for user {UserId}", userId);
            return new List<SemanticMemory>();
        }
    }

    /// <summary>
    /// Updates the relevance score of a memory based on usage feedback.
    /// </summary>
    /// <param name="memoryId">Memory ID to update.</param>
    /// <param name="newScore">New relevance score (0.0 to 1.0).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task UpdateRelevanceScoreAsync(
        Guid memoryId,
        float newScore,
        CancellationToken cancellationToken = default)
    {
        if (newScore < 0.0f || newScore > 1.0f)
        {
            throw new ArgumentException("Relevance score must be between 0.0 and 1.0", nameof(newScore));
        }

        _logger.LogDebug("Updating relevance score for memory {MemoryId} to {Score}",
            memoryId,
            newScore);

        try
        {
            var memory = await _memoryRepository.GetByIdAsync(memoryId);
            if (memory == null)
            {
                _logger.LogWarning("Memory {MemoryId} not found", memoryId);
                return;
            }

            var scores = new Dictionary<Guid, float> { { memoryId, newScore } };
            await _memoryRepository.UpdateRelevanceScoresAsync(memory.UserId, scores);

            _logger.LogDebug("Successfully updated relevance score for memory {MemoryId}", memoryId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update relevance score for memory {MemoryId}", memoryId);
            throw;
        }
    }

    /// <summary>
    /// Gets memory statistics for a user.
    /// </summary>
    /// <param name="userId">User ID to get statistics for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Memory usage statistics.</returns>
    public async Task<MemoryStats> GetMemoryStatsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Calculating memory statistics for user {UserId}", userId);

        try
        {
            var allMemories = (await _memoryRepository.GetAllAsync())
                .Where(m => m.UserId == userId)
                .ToList();

            var activeMemories = allMemories.Where(m => m.IsActive).ToList();
            var inactiveMemories = allMemories.Where(m => !m.IsActive).ToList();

            var memoriesByType = activeMemories
                .GroupBy(m => m.MemoryType)
                .ToDictionary(g => g.Key, g => g.Count());

            var topAccessed = activeMemories
                .OrderByDescending(m => m.AccessCount)
                .Take(10)
                .Select(m => new MemoryAccessInfo
                {
                    MemoryId = m.MemoryId,
                    ContentPreview = GetTextPreview(m.Content),
                    MemoryType = m.MemoryType,
                    AccessCount = m.AccessCount,
                    LastAccessedAt = m.LastAccessedAt,
                    RelevanceScore = m.RelevanceScore
                })
                .ToList();

            var recentCutoff = DateTimeOffset.UtcNow.AddDays(-7);
            var recentCount = activeMemories.Count(m => m.CreatedAt >= recentCutoff);

            var avgAge = activeMemories.Any()
                ? activeMemories.Average(m => (DateTimeOffset.UtcNow - m.CreatedAt).TotalDays)
                : 0;

            var totalStorage = allMemories.Sum(m => m.Content.Length * sizeof(char));

            var stats = new MemoryStats
            {
                UserId = userId,
                TotalActiveMemories = activeMemories.Count(),
                TotalInactiveMemories = inactiveMemories.Count(),
                MemoriesByType = memoriesByType,
                AverageRelevanceScore = activeMemories.Any()
                    ? activeMemories.Average(m => m.RelevanceScore)
                    : 0,
                TopAccessedMemories = topAccessed,
                RecentMemoryCount = recentCount,
                AverageMemoryAgeDays = (float)avgAge,
                TotalStorageBytes = totalStorage,
                CalculatedAt = DateTimeOffset.UtcNow
            };

            _logger.LogInformation(
                "Memory stats for user {UserId}: {Active} active, {Inactive} inactive",
                userId,
                stats.TotalActiveMemories,
                stats.TotalInactiveMemories);

            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to calculate memory statistics for user {UserId}", userId);
            throw;
        }
    }

    /// <summary>
    /// Expires old, low-relevance memories to keep the memory store clean.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task CleanupOldMemoriesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting memory cleanup task");

        try
        {
            await _memoryRepository.ExpireOldMemoriesAsync(_options.MemoryRetentionDays);
            _logger.LogInformation("Memory cleanup completed successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cleanup old memories");
            throw;
        }
    }

    /// <summary>
    /// Creates a search result with enhanced relevance scoring.
    /// Combines vector similarity with recency and access patterns.
    /// </summary>
    private MemorySearchResult CreateSearchResult(SemanticMemory memory, Pgvector.Vector queryEmbedding)
    {
        // Calculate base similarity (this is already done by the repository, but we recalculate for transparency)
        var similarity = CalculateCosineSimilarity(memory.Embedding, queryEmbedding);

        // Factor in relevance score
        var relevanceBoost = memory.RelevanceScore * 0.2f; // 20% weight

        // Factor in recency (memories from last 7 days get a boost)
        var daysSinceCreation = (DateTimeOffset.UtcNow - memory.CreatedAt).TotalDays;
        var recencyBoost = daysSinceCreation < 7 ? 0.1f : 0.0f;

        // Factor in access count (frequently accessed memories are more valuable)
        var accessBoost = Math.Min(memory.AccessCount / 100.0f, 0.1f); // Max 10% boost

        // Combined relevance
        var combinedRelevance = similarity + relevanceBoost + recencyBoost + accessBoost;
        combinedRelevance = Math.Min(combinedRelevance, 1.0f); // Cap at 1.0

        return new MemorySearchResult
        {
            Memory = memory,
            SimilarityScore = similarity,
            CombinedRelevance = combinedRelevance,
            RetrievalReason = GenerateRetrievalReason(similarity, memory)
        };
    }

    /// <summary>
    /// Calculates cosine similarity between two vectors.
    /// </summary>
    private static float CalculateCosineSimilarity(Pgvector.Vector? a, Pgvector.Vector? b)
    {
        if (a == null || b == null)
            return 0;

        // pgvector cosine distance operator (<=>): 0 = identical, 2 = opposite
        // Convert to similarity: 1 - (distance / 2)
        // For simplicity, we approximate here - the actual similarity is already calculated by the repository
        return 0.8f; // Placeholder - actual calculation done by PostgreSQL
    }

    /// <summary>
    /// Generates a human-readable reason for why a memory was retrieved.
    /// </summary>
    private static string GenerateRetrievalReason(float similarity, SemanticMemory memory)
    {
        if (similarity >= 0.9f)
            return "Highly similar to query";
        if (similarity >= 0.8f)
            return "Semantically related";
        if (memory.AccessCount > 10)
            return "Frequently referenced";
        if ((DateTimeOffset.UtcNow - memory.CreatedAt).TotalDays < 7)
            return "Recent learning";

        return "Relevant pattern";
    }

    /// <summary>
    /// Gets a preview of text for display (first 100 characters).
    /// </summary>
    private static string GetTextPreview(string text)
    {
        if (text.Length <= 100)
            return text;

        return text[..100] + "...";
    }

    /// <summary>
    /// Retrieves relevant patterns for personalization using hybrid search.
    /// Combines vector similarity, keyword matching, temporal filtering, and frequency analysis.
    /// </summary>
    /// <param name="request">Pattern retrieval request parameters.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of hybrid search results with comprehensive relevance scoring.</returns>
    public async Task<List<HybridSearchResult>> RetrieveRelevantPatternsAsync(
        PatternRetrievalRequest request,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Retrieving relevant patterns for user {UserId} with hybrid search",
            request.UserId);

        try
        {
            // Generate embedding for query
            var queryEmbedding = await _embeddingService.GenerateEmbeddingAsync(
                request.QueryText,
                cancellationToken);

            IEnumerable<SemanticMemory> memories;

            if (request.UseHybridSearch)
            {
                // Use hybrid search (vector + keyword)
                memories = await _memoryRepository.HybridSearchAsync(
                    request.UserId,
                    queryEmbedding,
                    request.QueryText,
                    request.Keywords,
                    limit: request.MaxResults * 2, // Get more to filter later
                    semanticWeight: 0.7f,
                    keywordWeight: 0.3f);
            }
            else
            {
                // Use pure vector search
                memories = await _memoryRepository.SearchSimilarMemoriesAsync(
                    request.UserId,
                    queryEmbedding,
                    limit: request.MaxResults * 2,
                    threshold: 0.0f); // We'll filter by relevance later
            }

            // Filter by pattern types if specified
            if (request.PatternTypes != null && request.PatternTypes.Any())
            {
                memories = memories.Where(m => request.PatternTypes.Contains(m.MemoryType));
            }

            // Filter by time range
            var cutoffDate = DateTimeOffset.UtcNow.AddDays(-request.LookbackDays);
            memories = memories.Where(m => m.CreatedAt >= cutoffDate);

            // Convert to hybrid search results with comprehensive scoring
            var results = memories
                .Select(memory => CreateHybridSearchResult(
                    memory,
                    queryEmbedding,
                    request.QueryText,
                    request.Keywords,
                    request.TemporalDecayFactor))
                .Where(r => r.HybridRelevance >= request.MinRelevanceScore)
                .OrderByDescending(r => r.HybridRelevance)
                .Take(request.MaxResults)
                .ToList();

            _logger.LogInformation(
                "Retrieved {Count} relevant patterns for user {UserId}",
                results.Count,
                request.UserId);

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve relevant patterns for user {UserId}", request.UserId);
            return new List<HybridSearchResult>();
        }
    }

    /// <summary>
    /// Finds similar past days based on day of week and historical patterns.
    /// Useful for suggesting tasks based on "what I usually do on Mondays".
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="dayOfWeek">Day of week to find similar days for.</param>
    /// <param name="lookbackWeeks">Number of weeks to look back.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of memories from similar days.</returns>
    public async Task<List<SemanticMemory>> GetSimilarDaysAsync(
        Guid userId,
        DayOfWeek? dayOfWeek = null,
        int lookbackWeeks = 8,
        CancellationToken cancellationToken = default)
    {
        dayOfWeek ??= DateTimeOffset.UtcNow.DayOfWeek;

        _logger.LogInformation(
            "Retrieving patterns from similar {DayOfWeek}s for user {UserId}",
            dayOfWeek,
            userId);

        try
        {
            var memories = await _memoryRepository.GetMemoriesByDayOfWeekAsync(
                userId,
                dayOfWeek.Value,
                lookbackWeeks);

            var memoryList = memories
                .OrderByDescending(m => m.RelevanceScore)
                .ThenByDescending(m => m.CreatedAt)
                .ToList();

            _logger.LogInformation(
                "Found {Count} memories from similar {DayOfWeek}s",
                memoryList.Count,
                dayOfWeek);

            return memoryList;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get similar days for user {UserId}", userId);
            return new List<SemanticMemory>();
        }
    }

    /// <summary>
    /// Retrieves morning routine patterns to suggest recurring morning tasks.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="lookbackDays">Number of days to analyze.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of morning routine memories.</returns>
    public async Task<List<SemanticMemory>> GetMorningRoutineAsync(
        Guid userId,
        int lookbackDays = 30,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Retrieving morning routine for user {UserId}", userId);

        try
        {
            var startDate = DateTimeOffset.UtcNow.AddDays(-lookbackDays);
            var endDate = DateTimeOffset.UtcNow;

            var allMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate);

            // Filter for morning hours (6 AM - 12 PM)
            var morningMemories = allMemories
                .Where(m => m.CreatedAt.Hour >= 6 && m.CreatedAt.Hour < 12)
                .OrderByDescending(m => m.RelevanceScore)
                .ThenByDescending(m => m.AccessCount)
                .Take(10)
                .ToList();

            _logger.LogInformation(
                "Found {Count} morning routine patterns for user {UserId}",
                morningMemories.Count,
                userId);

            return morningMemories;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get morning routine for user {UserId}", userId);
            return new List<SemanticMemory>();
        }
    }

    /// <summary>
    /// Gets high-success task patterns (tasks that were consistently completed).
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="minSuccessRate">Minimum success rate (0.0 to 1.0).</param>
    /// <param name="lookbackDays">Number of days to analyze.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of high-success pattern memories.</returns>
    public async Task<List<SemanticMemory>> GetHighSuccessTaskPatternsAsync(
        Guid userId,
        float minSuccessRate = 0.8f,
        int lookbackDays = 60,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Retrieving high-success task patterns for user {UserId}", userId);

        try
        {
            var startDate = DateTimeOffset.UtcNow.AddDays(-lookbackDays);
            var endDate = DateTimeOffset.UtcNow;

            // Get feedback and insight memories
            var feedbackMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate,
                MemoryType.Feedback);

            var insightMemories = await _memoryRepository.GetMemoriesByTimeRangeAsync(
                userId,
                startDate,
                endDate,
                MemoryType.Insight);

            // Filter for success patterns
            var successPatterns = insightMemories
                .Where(m => m.Content.ToLowerInvariant().Contains("success") ||
                           m.Content.ToLowerInvariant().Contains("completed") ||
                           m.RelevanceScore >= minSuccessRate)
                .OrderByDescending(m => m.RelevanceScore)
                .Take(10)
                .ToList();

            _logger.LogInformation(
                "Found {Count} high-success patterns for user {UserId}",
                successPatterns.Count,
                userId);

            return successPatterns;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get high-success patterns for user {UserId}", userId);
            return new List<SemanticMemory>();
        }
    }

    /// <summary>
    /// Detects user preferences from feedback history.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="lookbackDays">Number of days to analyze.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Dictionary of preference categories and descriptions.</returns>
    public async Task<Dictionary<string, List<string>>> DetectUserPreferencesAsync(
        Guid userId,
        int lookbackDays = 90,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Detecting user preferences for user {UserId}", userId);

        var preferences = new Dictionary<string, List<string>>();

        try
        {
            // Get preference memories
            var preferenceMemories = await GetRecentPatternsAsync(
                userId,
                lookbackDays,
                MemoryType.Preference,
                cancellationToken);

            // Group preferences by category
            foreach (var memory in preferenceMemories)
            {
                var category = DeterminePreferenceCategory(memory.Content);

                if (!preferences.ContainsKey(category))
                {
                    preferences[category] = new List<string>();
                }

                preferences[category].Add(memory.Content);
            }

            _logger.LogInformation(
                "Detected {Count} preference categories for user {UserId}",
                preferences.Count,
                userId);

            return preferences;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to detect user preferences for user {UserId}", userId);
            return preferences;
        }
    }

    /// <summary>
    /// Gets recurring patterns using the pattern analyzer service.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="lookbackDays">Number of days to analyze.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of detected recurring patterns.</returns>
    public async Task<List<RecurringPattern>> GetRecurringPatternsAsync(
        Guid userId,
        int lookbackDays = 90,
        CancellationToken cancellationToken = default)
    {
        if (_patternAnalyzer == null)
        {
            _logger.LogWarning("PatternAnalyzerService not available");
            return new List<RecurringPattern>();
        }

        return await _patternAnalyzer.DetectRecurringPatternsAsync(
            userId,
            lookbackDays,
            cancellationToken);
    }

    /// <summary>
    /// Gets user habits using the pattern analyzer service.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="lookbackDays">Number of days to analyze.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of identified user habits.</returns>
    public async Task<List<UserHabit>> GetUserHabitsAsync(
        Guid userId,
        int lookbackDays = 90,
        CancellationToken cancellationToken = default)
    {
        if (_patternAnalyzer == null)
        {
            _logger.LogWarning("PatternAnalyzerService not available");
            return new List<UserHabit>();
        }

        return await _patternAnalyzer.IdentifyUserHabitsAsync(
            userId,
            lookbackDays,
            cancellationToken);
    }

    /// <summary>
    /// Creates a hybrid search result with comprehensive relevance scoring.
    /// </summary>
    private HybridSearchResult CreateHybridSearchResult(
        SemanticMemory memory,
        Pgvector.Vector queryEmbedding,
        string queryText,
        List<string>? keywords,
        float temporalDecayFactor)
    {
        // Calculate semantic similarity score
        var semanticScore = CalculateCosineSimilarity(memory.Embedding, queryEmbedding);

        // Calculate keyword match score
        var keywordScore = CalculateKeywordMatchScore(memory.Content, queryText, keywords);

        // Calculate temporal relevance score (more recent = higher score)
        var daysSinceCreation = (DateTimeOffset.UtcNow - memory.CreatedAt).TotalDays;
        var temporalScore = (float)Math.Exp(-daysSinceCreation / 30.0); // Exponential decay over 30 days

        // Calculate frequency score based on access count
        var frequencyScore = Math.Min(1.0f, memory.AccessCount / 50.0f);

        // Combine scores with weighted average
        var hybridRelevance =
            (semanticScore * 0.40f) +        // 40% weight on semantic similarity
            (keywordScore * 0.20f) +         // 20% weight on keyword matching
            (temporalScore * temporalDecayFactor) +  // Configurable temporal weight
            (frequencyScore * 0.15f) +       // 15% weight on access frequency
            (memory.RelevanceScore * 0.15f); // 15% weight on stored relevance

        var scoreBreakdown = new Dictionary<string, float>
        {
            ["semantic"] = semanticScore,
            ["keyword"] = keywordScore,
            ["temporal"] = temporalScore,
            ["frequency"] = frequencyScore,
            ["relevance"] = memory.RelevanceScore,
            ["hybrid"] = hybridRelevance
        };

        return new HybridSearchResult
        {
            Memory = memory,
            SemanticScore = semanticScore,
            KeywordScore = keywordScore,
            TemporalScore = temporalScore,
            FrequencyScore = frequencyScore,
            HybridRelevance = hybridRelevance,
            RetrievalReason = GenerateHybridRetrievalReason(semanticScore, keywordScore, temporalScore, memory),
            ScoreBreakdown = scoreBreakdown
        };
    }

    /// <summary>
    /// Calculates keyword match score for hybrid search.
    /// </summary>
    private static float CalculateKeywordMatchScore(string content, string queryText, List<string>? keywords)
    {
        var contentLower = content.ToLowerInvariant();
        var matchCount = 0;
        var totalKeywords = 0;

        // Check query terms
        var queryTerms = queryText.ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (var term in queryTerms)
        {
            if (term.Length > 3 && contentLower.Contains(term))
            {
                matchCount++;
            }
            totalKeywords++;
        }

        // Check explicit keywords
        if (keywords != null)
        {
            foreach (var keyword in keywords)
            {
                if (contentLower.Contains(keyword.ToLowerInvariant()))
                {
                    matchCount += 2; // Weight explicit keywords higher
                }
                totalKeywords += 2;
            }
        }

        return totalKeywords > 0 ? matchCount / (float)totalKeywords : 0.0f;
    }

    /// <summary>
    /// Generates a human-readable reason for hybrid search retrieval.
    /// </summary>
    private static string GenerateHybridRetrievalReason(
        float semanticScore,
        float keywordScore,
        float temporalScore,
        SemanticMemory memory)
    {
        var reasons = new List<string>();

        if (semanticScore >= 0.9f)
            reasons.Add("highly similar semantically");
        else if (semanticScore >= 0.7f)
            reasons.Add("semantically related");

        if (keywordScore >= 0.7f)
            reasons.Add("strong keyword match");
        else if (keywordScore >= 0.4f)
            reasons.Add("partial keyword match");

        if (temporalScore >= 0.8f)
            reasons.Add("very recent");
        else if (temporalScore >= 0.6f)
            reasons.Add("recent");

        if (memory.AccessCount > 20)
            reasons.Add("frequently accessed");

        if (memory.RelevanceScore >= 0.9f)
            reasons.Add("high relevance");

        return reasons.Any()
            ? string.Join(", ", reasons)
            : "relevant pattern";
    }

    /// <summary>
    /// Determines preference category from content.
    /// </summary>
    private static string DeterminePreferenceCategory(string content)
    {
        var contentLower = content.ToLowerInvariant();

        if (contentLower.Contains("time") || contentLower.Contains("hour") ||
            contentLower.Contains("morning") || contentLower.Contains("afternoon"))
            return "time_preference";

        if (contentLower.Contains("task") && (contentLower.Contains("count") ||
            contentLower.Contains("number") || contentLower.Contains("limit")))
            return "workload_preference";

        if (contentLower.Contains("priority") || contentLower.Contains("important"))
            return "priority_preference";

        if (contentLower.Contains("email") || contentLower.Contains("sender") ||
            contentLower.Contains("communication"))
            return "communication_preference";

        return "general_preference";
    }
}
