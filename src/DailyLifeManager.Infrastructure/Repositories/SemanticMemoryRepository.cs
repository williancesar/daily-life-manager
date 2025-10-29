using System.Text.Json;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Interfaces.Repositories;
using DailyLifeManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace DailyLifeManager.Infrastructure.Repositories;

/// <summary>
/// Specialized repository for semantic memory with vector similarity search
/// </summary>
public interface ISemanticMemoryRepository : IRepository<SemanticMemory>
{
    Task<IEnumerable<SemanticMemory>> SearchSimilarMemoriesAsync(
        Guid userId,
        Vector queryEmbedding,
        int limit = 10,
        float threshold = 0.7f,
        MemoryType? memoryType = null);

    Task<IEnumerable<SemanticMemory>> HybridSearchAsync(
        Guid userId,
        Vector queryEmbedding,
        string queryText,
        List<string>? keywords = null,
        int limit = 10,
        float semanticWeight = 0.7f,
        float keywordWeight = 0.3f,
        MemoryType? memoryType = null);

    Task<IEnumerable<SemanticMemory>> GetActiveMemoriesAsync(
        Guid userId,
        MemoryType? memoryType = null);

    Task<IEnumerable<SemanticMemory>> GetMemoriesByTimeRangeAsync(
        Guid userId,
        DateTimeOffset startDate,
        DateTimeOffset endDate,
        MemoryType? memoryType = null);

    Task<IEnumerable<SemanticMemory>> GetMemoriesByDayOfWeekAsync(
        Guid userId,
        DayOfWeek dayOfWeek,
        int lookbackWeeks = 4);

    Task UpdateRelevanceScoresAsync(
        Guid userId,
        Dictionary<Guid, float> memoryScores);

    Task ExpireOldMemoriesAsync(int daysOld = 180);

    Task<SemanticMemory> UpsertMemoryAsync(
        Guid userId,
        MemoryType memoryType,
        string content,
        Vector embedding,
        JsonDocument? metadata = null);
}

public class SemanticMemoryRepository : Repository<SemanticMemory>, ISemanticMemoryRepository
{
    public SemanticMemoryRepository(DailyLifeManagerDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<SemanticMemory>> SearchSimilarMemoriesAsync(
        Guid userId,
        Vector queryEmbedding,
        int limit = 10,
        float threshold = 0.7f,
        MemoryType? memoryType = null)
    {
        // Use raw SQL for pgvector similarity search
        // The <=> operator calculates cosine distance (0 = identical, 2 = opposite)
        // Convert to similarity score: 1 - distance
        var sql = @"
            SELECT memory_id, user_id, memory_type, content, embedding,
                   relevance_score, access_count, last_accessed_at, version,
                   metadata, is_active, created_at, updated_at,
                   (1 - (embedding <=> @p0)) as similarity
            FROM semantic_memories
            WHERE user_id = @p1 AND is_active = true
            {0}
            AND (1 - (embedding <=> @p0)) >= @p2
            ORDER BY similarity DESC
            LIMIT @p3";

        var memoryTypeFilter = memoryType.HasValue
            ? "AND memory_type = @p4"
            : "";

        sql = string.Format(sql, memoryTypeFilter);

        var parameters = memoryType.HasValue
            ? new object[] { queryEmbedding, userId, threshold, limit, memoryType.Value }
            : new object[] { queryEmbedding, userId, threshold, limit };

        var results = await _dbSet
            .FromSqlRaw(sql, parameters)
            .ToListAsync();

        // Update access counts
        foreach (var result in results)
        {
            result.RecordAccess();
        }

        await _context.SaveChangesAsync();

        return results;
    }

    public async Task<IEnumerable<SemanticMemory>> GetActiveMemoriesAsync(
        Guid userId,
        MemoryType? memoryType = null)
    {
        var query = _dbSet
            .Where(m => m.UserId == userId && m.IsActive);

        if (memoryType.HasValue)
            query = query.Where(m => m.MemoryType == memoryType.Value);

        return await query
            .OrderByDescending(m => m.RelevanceScore)
            .ThenByDescending(m => m.CreatedAt)
            .ToListAsync();
    }

    public async Task UpdateRelevanceScoresAsync(
        Guid userId,
        Dictionary<Guid, float> memoryScores)
    {
        var memoryIds = memoryScores.Keys.ToList();
        var memories = await _dbSet
            .Where(m => m.UserId == userId && memoryIds.Contains(m.MemoryId))
            .ToListAsync();

        foreach (var memory in memories)
        {
            if (memoryScores.TryGetValue(memory.MemoryId, out var newScore))
            {
                memory.RelevanceScore = Math.Min(1.0f, Math.Max(0.0f, newScore));
            }
        }

        await _context.SaveChangesAsync();
    }

    public async Task ExpireOldMemoriesAsync(int daysOld = 180)
    {
        var cutoffDate = DateTimeOffset.UtcNow.AddDays(-daysOld);

        await _dbSet
            .Where(m => m.LastAccessedAt < cutoffDate &&
                       m.RelevanceScore < 0.5f &&
                       m.IsActive)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.IsActive, false)
                .SetProperty(m => m.UpdatedAt, DateTimeOffset.UtcNow));
    }

    public async Task<SemanticMemory> UpsertMemoryAsync(
        Guid userId,
        MemoryType memoryType,
        string content,
        Vector embedding,
        JsonDocument? metadata = null)
    {
        // Check if similar memory already exists
        var existingMemory = await _dbSet
            .Where(m => m.UserId == userId &&
                       m.MemoryType == memoryType &&
                       m.Content == content)
            .FirstOrDefaultAsync();

        if (existingMemory != null)
        {
            // Update existing memory
            existingMemory.Embedding = embedding;
            existingMemory.Version++;
            existingMemory.UpdatedAt = DateTimeOffset.UtcNow;
            existingMemory.RecordAccess();

            if (metadata != null)
                existingMemory.Metadata = metadata;

            await _context.SaveChangesAsync();
            return existingMemory;
        }
        else
        {
            // Create new memory
            var newMemory = new SemanticMemory
            {
                UserId = userId,
                MemoryType = memoryType,
                Content = content,
                Embedding = embedding,
                Metadata = metadata ?? JsonDocument.Parse("{}"),
                IsActive = true
            };

            await _dbSet.AddAsync(newMemory);
            await _context.SaveChangesAsync();
            return newMemory;
        }
    }

    public async Task<IEnumerable<SemanticMemory>> HybridSearchAsync(
        Guid userId,
        Vector queryEmbedding,
        string queryText,
        List<string>? keywords = null,
        int limit = 10,
        float semanticWeight = 0.7f,
        float keywordWeight = 0.3f,
        MemoryType? memoryType = null)
    {
        // Build keyword search pattern
        var searchTerms = new List<string>();
        if (!string.IsNullOrWhiteSpace(queryText))
        {
            searchTerms.AddRange(queryText.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
        if (keywords != null && keywords.Any())
        {
            searchTerms.AddRange(keywords);
        }

        // If no keywords, fall back to pure semantic search
        if (!searchTerms.Any())
        {
            return await SearchSimilarMemoriesAsync(userId, queryEmbedding, limit, 0.0f, memoryType);
        }

        // Combine semantic similarity with keyword matching
        // Using PostgreSQL full-text search with ts_vector
        var memoryTypeFilter = memoryType.HasValue ? "AND memory_type = @p4" : "";
        var sql = $@"
            SELECT m.*,
                   (1 - (m.embedding <=> @p0)) * @p5 as semantic_score,
                   ts_rank(to_tsvector('english', m.content), plainto_tsquery('english', @p6)) * @p7 as keyword_score,
                   ((1 - (m.embedding <=> @p0)) * @p5 +
                    ts_rank(to_tsvector('english', m.content), plainto_tsquery('english', @p6)) * @p7) as hybrid_score
            FROM semantic_memories m
            WHERE m.user_id = @p1 AND m.is_active = true
            {memoryTypeFilter}
            ORDER BY hybrid_score DESC
            LIMIT @p3";

        var keywordQuery = string.Join(" | ", searchTerms.Distinct());

        var parameters = memoryType.HasValue
            ? new object[] { queryEmbedding, userId, limit, memoryType.Value, semanticWeight, keywordQuery, keywordWeight }
            : new object[] { queryEmbedding, userId, limit, semanticWeight, keywordQuery, keywordWeight };

        var results = await _dbSet
            .FromSqlRaw(sql, parameters)
            .ToListAsync();

        // Update access counts
        foreach (var result in results)
        {
            result.RecordAccess();
        }

        await _context.SaveChangesAsync();

        return results;
    }

    public async Task<IEnumerable<SemanticMemory>> GetMemoriesByTimeRangeAsync(
        Guid userId,
        DateTimeOffset startDate,
        DateTimeOffset endDate,
        MemoryType? memoryType = null)
    {
        var query = _dbSet
            .Where(m => m.UserId == userId &&
                       m.IsActive &&
                       m.CreatedAt >= startDate &&
                       m.CreatedAt <= endDate);

        if (memoryType.HasValue)
            query = query.Where(m => m.MemoryType == memoryType.Value);

        return await query
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<SemanticMemory>> GetMemoriesByDayOfWeekAsync(
        Guid userId,
        DayOfWeek dayOfWeek,
        int lookbackWeeks = 4)
    {
        var cutoffDate = DateTimeOffset.UtcNow.AddDays(-7 * lookbackWeeks);

        var memories = await _dbSet
            .Where(m => m.UserId == userId &&
                       m.IsActive &&
                       m.CreatedAt >= cutoffDate)
            .ToListAsync();

        // Filter by day of week in memory (can't do this in SQL easily with DateTimeOffset)
        return memories
            .Where(m => m.CreatedAt.DayOfWeek == dayOfWeek)
            .OrderByDescending(m => m.CreatedAt)
            .ToList();
    }
}
