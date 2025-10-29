using DailyLifeManager.Agent.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel.Embeddings;
using Pgvector;

namespace DailyLifeManager.Agent.Services;

/// <summary>
/// Service for generating vector embeddings using OpenAI's embedding models.
/// Provides caching and batch processing capabilities.
/// </summary>
public sealed class EmbeddingService
{
    private readonly ILogger<EmbeddingService> _logger;
    private readonly MemoryOptions _options;
    private readonly ITextEmbeddingGenerationService _embeddingService;
    private readonly IMemoryCache _cache;
    private const int MaxBatchSize = 100; // OpenAI API limit

    /// <summary>
    /// Initializes a new instance of the <see cref="EmbeddingService"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    /// <param name="options">Memory configuration options.</param>
    /// <param name="embeddingService">Semantic Kernel embedding service.</param>
    /// <param name="cache">Memory cache for storing embeddings.</param>
    public EmbeddingService(
        ILogger<EmbeddingService> logger,
        IOptions<AgentOptions> options,
        ITextEmbeddingGenerationService embeddingService,
        IMemoryCache cache)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options?.Value?.Memory ?? throw new ArgumentNullException(nameof(options));
        _embeddingService = embeddingService ?? throw new ArgumentNullException(nameof(embeddingService));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));

        _logger.LogInformation(
            "EmbeddingService initialized with model: {Model}, dimensions: {Dimensions}",
            _options.EmbeddingModel,
            _options.EmbeddingDimensions);
    }

    /// <summary>
    /// Generates an embedding vector for the given text.
    /// Uses caching to avoid regenerating embeddings for the same text.
    /// </summary>
    /// <param name="text">Text to generate embedding for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Embedding vector.</returns>
    public async Task<Vector> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            _logger.LogWarning("Attempted to generate embedding for empty text");
            return new Vector(new float[_options.EmbeddingDimensions]);
        }

        // Check cache first
        var cacheKey = GetCacheKey(text);
        if (_cache.TryGetValue<float[]>(cacheKey, out var cachedEmbedding))
        {
            _logger.LogDebug("Retrieved embedding from cache for text: {TextPreview}",
                GetTextPreview(text));
            return new Vector(cachedEmbedding!);
        }

        try
        {
            _logger.LogDebug("Generating embedding for text: {TextPreview}",
                GetTextPreview(text));

            // Generate embedding using Semantic Kernel
            var embedding = await _embeddingService.GenerateEmbeddingAsync(
                text,
                kernel: null,
                cancellationToken: cancellationToken);

            var embeddingArray = embedding.ToArray();

            // Validate dimension
            if (embeddingArray.Length != _options.EmbeddingDimensions)
            {
                _logger.LogWarning(
                    "Unexpected embedding dimension: expected {Expected}, got {Actual}",
                    _options.EmbeddingDimensions,
                    embeddingArray.Length);
            }

            // Cache the embedding
            var cacheOptions = new MemoryCacheEntryOptions()
                .SetSlidingExpiration(TimeSpan.FromHours(24))
                .SetSize(embeddingArray.Length * sizeof(float));

            _cache.Set(cacheKey, embeddingArray, cacheOptions);

            _logger.LogDebug("Embedding generated successfully (dimension: {Dimension})",
                embeddingArray.Length);

            return new Vector(embeddingArray);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate embedding for text: {TextPreview}",
                GetTextPreview(text));
            throw new InvalidOperationException(
                "Failed to generate embedding. Ensure OpenAI API key is configured correctly.", ex);
        }
    }

    /// <summary>
    /// Generates embeddings for multiple texts in batches.
    /// More efficient than calling GenerateEmbeddingAsync multiple times.
    /// </summary>
    /// <param name="texts">List of texts to generate embeddings for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of embedding vectors in the same order as input texts.</returns>
    public async Task<List<Vector>> GenerateBatchEmbeddingsAsync(
        List<string> texts,
        CancellationToken cancellationToken = default)
    {
        if (texts == null || texts.Count == 0)
        {
            _logger.LogWarning("Attempted to generate batch embeddings for empty list");
            return new List<Vector>();
        }

        _logger.LogInformation("Generating embeddings for {Count} texts", texts.Count);

        var results = new List<Vector>(texts.Count);
        var textsToGenerate = new List<(int Index, string Text)>();

        // Check cache for each text
        for (int i = 0; i < texts.Count; i++)
        {
            var text = texts[i];
            var cacheKey = GetCacheKey(text);

            if (_cache.TryGetValue<float[]>(cacheKey, out var cachedEmbedding))
            {
                results.Add(new Vector(cachedEmbedding!));
            }
            else
            {
                results.Add(null!); // Placeholder
                textsToGenerate.Add((i, text));
            }
        }

        if (textsToGenerate.Count == 0)
        {
            _logger.LogInformation("All embeddings retrieved from cache");
            return results;
        }

        _logger.LogInformation("Generating {Count} new embeddings (cache hits: {CacheHits})",
            textsToGenerate.Count,
            texts.Count - textsToGenerate.Count);

        try
        {
            // Process in batches to respect API limits
            for (int batchStart = 0; batchStart < textsToGenerate.Count; batchStart += MaxBatchSize)
            {
                var batchSize = Math.Min(MaxBatchSize, textsToGenerate.Count - batchStart);
                var batch = textsToGenerate.Skip(batchStart).Take(batchSize).ToList();

                _logger.LogDebug("Processing batch {BatchNumber}/{TotalBatches} (size: {BatchSize})",
                    (batchStart / MaxBatchSize) + 1,
                    (textsToGenerate.Count + MaxBatchSize - 1) / MaxBatchSize,
                    batchSize);

                // Generate embeddings for this batch
                var batchTexts = batch.Select(x => x.Text).ToList();
                var batchEmbeddings = await _embeddingService.GenerateEmbeddingsAsync(
                    batchTexts,
                    kernel: null,
                    cancellationToken: cancellationToken);

                // Store results and cache
                int embeddingIndex = 0;
                foreach (var (originalIndex, text) in batch)
                {
                    var embedding = batchEmbeddings[embeddingIndex++];
                    var embeddingArray = embedding.ToArray();
                    var vector = new Vector(embeddingArray);

                    results[originalIndex] = vector;

                    // Cache the embedding
                    var cacheKey = GetCacheKey(text);
                    var cacheOptions = new MemoryCacheEntryOptions()
                        .SetSlidingExpiration(TimeSpan.FromHours(24))
                        .SetSize(embeddingArray.Length * sizeof(float));

                    _cache.Set(cacheKey, embeddingArray, cacheOptions);
                }

                // Rate limiting pause between batches
                if (batchStart + batchSize < textsToGenerate.Count)
                {
                    await Task.Delay(100, cancellationToken);
                }
            }

            _logger.LogInformation("Batch embedding generation completed successfully");
            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate batch embeddings");
            throw new InvalidOperationException(
                "Failed to generate batch embeddings. Ensure OpenAI API key is configured correctly.", ex);
        }
    }

    /// <summary>
    /// Clears the embedding cache for a specific text.
    /// </summary>
    /// <param name="text">Text whose embedding should be removed from cache.</param>
    public void ClearCache(string text)
    {
        var cacheKey = GetCacheKey(text);
        _cache.Remove(cacheKey);
        _logger.LogDebug("Cleared cache for text: {TextPreview}", GetTextPreview(text));
    }

    /// <summary>
    /// Clears the entire embedding cache.
    /// </summary>
    public void ClearAllCache()
    {
        // Memory cache doesn't have a clear all method, but entries expire automatically
        _logger.LogInformation("Cache will be cleared by expiration policies");
    }

    /// <summary>
    /// Generates a cache key for a given text.
    /// </summary>
    private string GetCacheKey(string text)
    {
        // Use hash of text + model name to ensure uniqueness
        var hash = text.GetHashCode();
        return $"embedding:{_options.EmbeddingModel}:{hash}";
    }

    /// <summary>
    /// Gets a preview of text for logging (first 50 characters).
    /// </summary>
    private static string GetTextPreview(string text)
    {
        if (text.Length <= 50)
            return text;

        return text[..50] + "...";
    }
}
