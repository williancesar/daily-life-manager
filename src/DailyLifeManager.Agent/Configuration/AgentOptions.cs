namespace DailyLifeManager.Agent.Configuration;

/// <summary>
/// Configuration options for the Claude AI agent.
/// </summary>
public sealed class AgentOptions
{
    /// <summary>
    /// Configuration section name in appsettings.json.
    /// </summary>
    public const string SectionName = "AgentOptions";

    /// <summary>
    /// Anthropic API key for Claude authentication.
    /// </summary>
    public required string AnthropicApiKey { get; init; }

    /// <summary>
    /// Claude model to use for agent reasoning.
    /// Default: claude-3-5-sonnet-20241022 (latest Sonnet).
    /// </summary>
    public string Model { get; init; } = "claude-3-5-sonnet-20241022";

    /// <summary>
    /// Maximum tokens for Claude responses.
    /// Default: 4096.
    /// </summary>
    public int MaxTokens { get; init; } = 4096;

    /// <summary>
    /// Temperature for response generation (0.0-1.0).
    /// Lower values are more deterministic, higher values are more creative.
    /// Default: 0.7.
    /// </summary>
    public double Temperature { get; init; } = 0.7;

    /// <summary>
    /// Maximum number of retries for failed API calls.
    /// Default: 3.
    /// </summary>
    public int MaxRetries { get; init; } = 3;

    /// <summary>
    /// Maximum number of thinking/function calling iterations.
    /// Prevents infinite loops in agent reasoning.
    /// Default: 10.
    /// </summary>
    public int MaxIterations { get; init; } = 10;

    /// <summary>
    /// Timeout for API calls in seconds.
    /// Default: 120 seconds (2 minutes).
    /// </summary>
    public int TimeoutSeconds { get; init; } = 120;

    /// <summary>
    /// Path to the system prompt file.
    /// Default: Agents/Prompts/SystemPrompt.txt.
    /// </summary>
    public string SystemPromptPath { get; init; } = "Agents/Prompts/SystemPrompt.txt";

    /// <summary>
    /// Path to the analysis prompt file.
    /// Default: Agents/Prompts/AnalysisPrompt.txt.
    /// </summary>
    public string AnalysisPromptPath { get; init; } = "Agents/Prompts/AnalysisPrompt.txt";

    /// <summary>
    /// Path to the task creation prompt file.
    /// Default: Agents/Prompts/TaskCreationPrompt.txt.
    /// </summary>
    public string TaskCreationPromptPath { get; init; } = "Agents/Prompts/TaskCreationPrompt.txt";

    /// <summary>
    /// Semantic memory configuration options.
    /// </summary>
    public MemoryOptions Memory { get; init; } = new();
}

/// <summary>
/// Configuration options for semantic memory and embeddings.
/// </summary>
public sealed class MemoryOptions
{
    /// <summary>
    /// OpenAI API key for generating embeddings.
    /// Required for semantic memory functionality.
    /// </summary>
    public string? OpenAIApiKey { get; init; }

    /// <summary>
    /// OpenAI embedding model to use.
    /// Default: text-embedding-3-small (cost-effective, good performance).
    /// Alternative: text-embedding-3-large (higher quality, more expensive).
    /// </summary>
    public string EmbeddingModel { get; init; } = "text-embedding-3-small";

    /// <summary>
    /// Embedding vector dimensions.
    /// Default: 1536 for text-embedding-3-small.
    /// Note: text-embedding-3-large uses 3072 dimensions.
    /// </summary>
    public int EmbeddingDimensions { get; init; } = 1536;

    /// <summary>
    /// Maximum number of memories to retrieve per query.
    /// Default: 10.
    /// </summary>
    public int MaxMemoriesPerQuery { get; init; } = 10;

    /// <summary>
    /// Minimum similarity threshold for memory retrieval (0.0 to 1.0).
    /// Default: 0.7 (70% similarity).
    /// </summary>
    public float MinSimilarityThreshold { get; init; } = 0.7f;

    /// <summary>
    /// Number of days to retain memories before expiring low-relevance ones.
    /// Default: 90 days.
    /// </summary>
    public int MemoryRetentionDays { get; init; } = 90;

    /// <summary>
    /// Whether to enable semantic memory features.
    /// Default: true if OpenAIApiKey is configured.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Hybrid search configuration options.
    /// </summary>
    public HybridSearchOptions HybridSearch { get; init; } = new();

    /// <summary>
    /// Pattern retrieval configuration options.
    /// </summary>
    public PatternRetrievalOptions PatternRetrieval { get; init; } = new();
}

/// <summary>
/// Configuration options for hybrid search (vector + keyword).
/// </summary>
public sealed class HybridSearchOptions
{
    /// <summary>
    /// Weight for semantic similarity in hybrid search (0.0 to 1.0).
    /// Default: 0.7 (70% weight on vector similarity).
    /// </summary>
    public float SemanticWeight { get; init; } = 0.7f;

    /// <summary>
    /// Weight for keyword matching in hybrid search (0.0 to 1.0).
    /// Default: 0.3 (30% weight on keyword matching).
    /// </summary>
    public float KeywordWeight { get; init; } = 0.3f;

    /// <summary>
    /// Whether to enable hybrid search by default.
    /// Default: true.
    /// </summary>
    public bool EnabledByDefault { get; init; } = true;
}

/// <summary>
/// Configuration options for pattern retrieval and personalization.
/// </summary>
public sealed class PatternRetrievalOptions
{
    /// <summary>
    /// Temporal decay factor for recency weighting (0.0 to 1.0).
    /// Higher values give more weight to recent patterns.
    /// Default: 0.3 (30% weight on recency).
    /// </summary>
    public float TemporalDecayFactor { get; init; } = 0.3f;

    /// <summary>
    /// Minimum hybrid relevance score for pattern retrieval (0.0 to 1.0).
    /// Default: 0.6 (60% relevance threshold).
    /// </summary>
    public float MinHybridRelevance { get; init; } = 0.6f;

    /// <summary>
    /// Maximum number of patterns to retrieve for personalization.
    /// Default: 20.
    /// </summary>
    public int MaxPatternsPerQuery { get; init; } = 20;

    /// <summary>
    /// Number of days to look back for patterns.
    /// Default: 90 days.
    /// </summary>
    public int LookbackDays { get; init; } = 90;

    /// <summary>
    /// Number of weeks to look back for similar day patterns.
    /// Default: 8 weeks.
    /// </summary>
    public int SimilarDaysLookbackWeeks { get; init; } = 8;

    /// <summary>
    /// Minimum success rate for high-success task patterns (0.0 to 1.0).
    /// Default: 0.8 (80% success rate).
    /// </summary>
    public float MinSuccessRate { get; init; } = 0.8f;
}
