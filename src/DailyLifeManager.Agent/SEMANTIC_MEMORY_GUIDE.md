# Semantic Memory Integration Guide

## Overview

The Daily Life Manager now includes semantic memory capabilities powered by **pgvector** and **Semantic Kernel**. This enables the Claude agent to:

- **Learn from patterns** over time
- **Store successful strategies** and user preferences
- **Improve task prioritization** based on historical data
- **Adapt to user behavior** automatically

## Architecture

### Components

1. **EmbeddingService** - Generates vector embeddings using OpenAI's text-embedding models
2. **SemanticMemoryService** - High-level service for storing and retrieving memories
3. **MemoryContextBuilder** - Formats learned patterns into prompts for Claude
4. **FeedbackService** - Records user actions and learns from feedback
5. **SemanticMemoryRepository** - Database layer with pgvector similarity search

### Data Flow

```
User Action → FeedbackService → SemanticMemoryService → Embedding → pgvector Database
                                                                              ↓
Claude Prompt ← MemoryContextBuilder ← Similar Memories ← Vector Search ←────┘
```

## Configuration

### appsettings.json

Add the following to your `appsettings.json`:

```json
{
  "AgentOptions": {
    "AnthropicApiKey": "your-anthropic-key",
    "Model": "claude-3-5-sonnet-20241022",
    "Memory": {
      "OpenAIApiKey": "your-openai-key",
      "EmbeddingModel": "text-embedding-3-small",
      "EmbeddingDimensions": 1536,
      "MaxMemoriesPerQuery": 10,
      "MinSimilarityThreshold": 0.7,
      "MemoryRetentionDays": 90,
      "Enabled": true
    }
  }
}
```

### Environment Variables

Alternatively, use environment variables:

```bash
export AgentOptions__Memory__OpenAIApiKey="sk-..."
export AgentOptions__Memory__Enabled="true"
```

### Embedding Model Options

| Model | Dimensions | Cost (per 1M tokens) | Use Case |
|-------|------------|----------------------|----------|
| `text-embedding-3-small` | 1536 | $0.02 | Default, cost-effective |
| `text-embedding-3-large` | 3072 | $0.13 | Higher quality, better accuracy |
| `text-embedding-ada-002` | 1536 | $0.10 | Legacy, still supported |

**Note:** If you change models, update `EmbeddingDimensions` accordingly.

## Memory Types

The system stores five types of memories:

### 1. Pattern
Learned behavioral patterns:
- "User completes urgent tasks first in the morning"
- "Emails from boss@company.com are always high priority"
- "User prefers 3-4 tasks per day when recovery score < 60%"

### 2. Preference
Explicit user preferences:
- "User prefers workout tasks between 6 AM - 8 AM"
- "User likes tasks grouped by project"
- "User prefers detailed task descriptions"

### 3. Feedback
Direct feedback on actions:
- "User completed 'Write report' task"
- "User increased priority for 'Team meeting' from 2 to 4"

### 4. Insight
Derived insights from pattern analysis:
- "High task completion rate (85%) - maintain current strategy"
- "User tends to increase priorities - suggest higher defaults"

### 5. Correction
When the agent makes mistakes:
- "Instead of creating 10 tasks, create 5 tasks when user is tired"
- "Don't schedule meetings before 9 AM"

## Usage Examples

### 1. Automatic Learning During Workflow

The `DailyTodoOrchestrator` automatically:
- Retrieves relevant memories before analysis
- Includes learned patterns in Claude's context
- Stores execution feedback after successful runs

```csharp
// Memory context is automatically built and included
var result = await orchestrator.GenerateDailyTodoListAsync(userId);
```

### 2. Recording User Feedback

```csharp
// When user completes a task
await feedbackService.RecordTaskCompletionAsync(
    userId: userId,
    taskContent: "Write project proposal",
    completed: true,
    contextMetadata: new Dictionary<string, object>
    {
        ["priority"] = 4,
        ["due_date"] = "2024-01-15"
    });

// When user adjusts priority
await feedbackService.RecordPriorityAdjustmentAsync(
    userId: userId,
    taskContent: "Team standup",
    oldPriority: 2,
    newPriority: 4);
```

### 3. Manual Pattern Analysis

Run periodic analysis to generate insights:

```csharp
var insights = await feedbackService.AnalyzeAndStorePatternsAsync(userId);

foreach (var insight in insights)
{
    Console.WriteLine($"{insight.Type}: {insight.Description}");
    Console.WriteLine($"Confidence: {insight.Confidence:P0}");
    Console.WriteLine($"Suggested Action: {insight.SuggestedAction}");
}
```

### 4. Querying Memory Statistics

```csharp
var stats = await memoryService.GetMemoryStatsAsync(userId);

Console.WriteLine($"Active Memories: {stats.TotalActiveMemories}");
Console.WriteLine($"Average Relevance: {stats.AverageRelevanceScore:P0}");
Console.WriteLine($"Recent Memories (7d): {stats.RecentMemoryCount}");

foreach (var memory in stats.TopAccessedMemories)
{
    Console.WriteLine($"- {memory.ContentPreview} (accessed {memory.AccessCount}x)");
}
```

### 5. Storing Custom Preferences

```csharp
await feedbackService.RecordUserPreferenceAsync(
    userId: userId,
    preferenceDescription: "User prefers tasks with actionable verbs (e.g., 'Draft', 'Review', 'Send')",
    preferenceMetadata: new Dictionary<string, object>
    {
        ["category"] = "task_naming",
        ["confidence"] = 0.9
    });
```

## How It Works

### 1. Memory Storage

When storing a memory:

1. **Text → Embedding**: Content is converted to a 1536-dimensional vector using OpenAI
2. **Vector Storage**: Embedding is stored in PostgreSQL with pgvector extension
3. **Metadata**: Additional context stored as JSONB
4. **Caching**: Embeddings are cached to reduce API calls

```csharp
await memoryService.StoreMemoryAsync(
    userId,
    MemoryType.Pattern,
    "User completes urgent tasks in the morning",
    metadata: new Dictionary<string, object>
    {
        ["time_of_day"] = "morning",
        ["priority_threshold"] = 3
    });
```

### 2. Memory Retrieval

When querying memories:

1. **Query → Embedding**: Query text is converted to vector
2. **Similarity Search**: PostgreSQL finds similar vectors using cosine distance
3. **Scoring**: Results are ranked by:
   - Vector similarity (70% weight)
   - Relevance score (20% weight)
   - Recency (5% weight)
   - Access frequency (5% weight)
4. **Filtering**: Only results above threshold are returned

```csharp
var memories = await memoryService.SearchSimilarMemoriesAsync(
    userId,
    queryText: "How should I prioritize tasks today?",
    filterByType: MemoryType.Pattern,
    maxResults: 5,
    minRelevanceScore: 0.7f);
```

### 3. Context Building

The `MemoryContextBuilder` creates formatted text for Claude:

```
## Learned Patterns and User Preferences

Based on previous interactions, here are relevant insights about the user:

### Relevant Past Learnings:
- User completes urgent tasks first in the morning
  (Confidence: 85%, Last used: 2d ago)
- Emails from boss@company.com are always high priority
  (Confidence: 92%, Last used: 5h ago)

### Time-Based Patterns:
- User prefers workout tasks between 6 AM - 8 AM
- Morning tasks have 30% higher completion rate

### Priority Patterns:
- Tasks with "urgent" keyword are always P1
- Meeting tasks are typically P2-P3

**Important:** Use these learned patterns to inform your decisions.
```

This context is automatically appended to Claude's prompts.

## Performance Optimization

### 1. Embedding Caching

Embeddings are cached in memory for 24 hours:

```csharp
// First call: Generates embedding via OpenAI API
var embedding1 = await embeddingService.GenerateEmbeddingAsync("text");

// Second call: Retrieved from cache (instant)
var embedding2 = await embeddingService.GenerateEmbeddingAsync("text");
```

### 2. Batch Processing

Generate multiple embeddings efficiently:

```csharp
var texts = new List<string> { "text1", "text2", "text3" };
var embeddings = await embeddingService.GenerateBatchEmbeddingsAsync(texts);
// Processes in batches of 100 to respect OpenAI limits
```

### 3. Memory Cleanup

Expire old, low-relevance memories automatically:

```csharp
// Run this periodically (e.g., nightly via background job)
await memoryService.CleanupOldMemoriesAsync();
```

Memories are expired if:
- Not accessed in 90 days (configurable)
- Relevance score < 0.5
- Still marked as active

### 4. Database Indexing

pgvector uses HNSW indexing for fast similarity search:

```sql
CREATE INDEX ON semantic_memory USING hnsw (embedding vector_cosine_ops);
```

This enables sub-millisecond searches even with millions of vectors.

## Monitoring and Debugging

### 1. Memory Statistics

Check memory usage regularly:

```csharp
var stats = await memoryService.GetMemoryStatsAsync(userId);
Console.WriteLine($"Storage: {stats.TotalStorageBytes / 1024}KB");
Console.WriteLine($"Avg Age: {stats.AverageMemoryAgeDays} days");
```

### 2. Logging

All memory operations are logged:

```
[Information] Building memory context for user abc123
[Information] Found 5 similar memories for user abc123
[Debug] Retrieved embedding from cache for text: "How should I..."
[Warning] OpenAI API key not configured. Semantic memory features will be unavailable.
```

### 3. Error Handling

Memory services use graceful degradation:

```csharp
// If embedding generation fails, system continues without memory features
var context = await memoryContextBuilder.BuildMemoryContextAsync(userId, situation);
// Returns minimal context if memory service unavailable
```

## Cost Estimation

### Embedding API Costs

**text-embedding-3-small** @ $0.02 per 1M tokens:

| Operation | Avg Tokens | Cost |
|-----------|------------|------|
| Store 1 memory | 50 | $0.000001 |
| Search query | 20 | $0.0000004 |
| Daily workflow (10 memories) | 500 | $0.00001 |

**Monthly estimate** (30 daily workflows): ~$0.0003 per user

### Storage Costs

PostgreSQL with pgvector:

- 1536-dim vector = ~6KB per memory
- 1000 memories = ~6MB storage
- Negligible cost on most hosting plans

## Best Practices

### 1. Memory Quality

- Store **meaningful patterns**, not individual events
- Include **context metadata** for better retrieval
- Use **descriptive content** that will match future queries

✅ Good: "User prefers tasks with specific deadlines over vague timeframes"
❌ Bad: "Task created"

### 2. Relevance Scoring

Update relevance scores based on usage:

```csharp
// If a pattern proves useful, increase its score
await memoryService.UpdateRelevanceScoreAsync(memoryId, 0.95f);

// If a pattern is wrong, decrease its score
await memoryService.UpdateRelevanceScoreAsync(memoryId, 0.3f);
```

### 3. Pattern Analysis

Run pattern analysis weekly:

```csharp
// Scheduled job
var insights = await feedbackService.AnalyzeAndStorePatternsAsync(userId);
// Automatically stores high-confidence insights
```

### 4. Privacy

All memories are user-scoped:

- Memories are never shared between users
- Vector searches are filtered by user_id
- No cross-user learning or data leakage

## Troubleshooting

### Issue: "OpenAI API key not configured"

**Solution**: Add OpenAI API key to configuration:

```json
{
  "AgentOptions": {
    "Memory": {
      "OpenAIApiKey": "sk-..."
    }
  }
}
```

### Issue: "Unexpected embedding dimension"

**Solution**: Ensure dimensions match your model:

```json
{
  "AgentOptions": {
    "Memory": {
      "EmbeddingModel": "text-embedding-3-large",
      "EmbeddingDimensions": 3072  // Not 1536!
    }
  }
}
```

### Issue: Slow similarity searches

**Solution**: Ensure pgvector index exists:

```sql
CREATE INDEX semantic_memory_embedding_idx
ON semantic_memory
USING hnsw (embedding vector_cosine_ops);
```

### Issue: Too many API calls

**Solution**: Embeddings are cached. If still high:

1. Check cache configuration
2. Reduce `MaxMemoriesPerQuery`
3. Increase `MinSimilarityThreshold` to return fewer results

## Advanced Features

### Custom Insight Types

Extend `InsightType` enum for domain-specific patterns:

```csharp
public enum InsightType
{
    // ... existing types
    EnergyLevelPattern,    // Custom: Energy-based task selection
    CollaborationPattern,  // Custom: Team interaction preferences
}
```

### Multi-Modal Memories

Store images, documents, or other data:

```csharp
var metadata = new Dictionary<string, object>
{
    ["image_url"] = "https://...",
    ["document_id"] = "doc-123"
};

await memoryService.StoreMemoryAsync(
    userId,
    MemoryType.Pattern,
    "User prefers visual task boards",
    metadata);
```

### Memory Export/Import

Export user memories for backup or transfer:

```csharp
var memories = await memoryRepository.GetActiveMemoriesAsync(userId);
var json = JsonSerializer.Serialize(memories);
File.WriteAllText("backup.json", json);
```

## Roadmap

Future enhancements planned:

- [ ] **Fine-tuned embeddings** for domain-specific similarity
- [ ] **Graph-based memory** linking related patterns
- [ ] **Temporal decay** for automatic relevance adjustment
- [ ] **Multi-user insights** (privacy-preserving)
- [ ] **Memory visualization** dashboard
- [ ] **A/B testing** with/without memory features

## References

- [pgvector Documentation](https://github.com/pgvector/pgvector)
- [Semantic Kernel](https://learn.microsoft.com/en-us/semantic-kernel/)
- [OpenAI Embeddings Guide](https://platform.openai.com/docs/guides/embeddings)
- [Vector Database Best Practices](https://www.pinecone.io/learn/vector-database/)

## Support

For issues or questions:

1. Check logs for error messages
2. Verify configuration settings
3. Test with sample data
4. Review this guide's troubleshooting section
5. Open an issue on GitHub with relevant logs
