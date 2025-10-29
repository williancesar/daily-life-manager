using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Models.Memory;
using DailyLifeManager.Agent.Services;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Pgvector;
using System.Text.Json;
using Xunit;

namespace DailyLifeManager.Agent.Tests.Services;

/// <summary>
/// Comprehensive tests for SemanticMemoryService.
/// Tests memory storage, retrieval, search, pattern detection, and analytics.
/// </summary>
public sealed class SemanticMemoryServiceTests
{
    private readonly Mock<ILogger<SemanticMemoryService>> _loggerMock;
    private readonly Mock<ISemanticMemoryRepository> _memoryRepositoryMock;
    private readonly Mock<EmbeddingService> _embeddingServiceMock;
    private readonly Mock<PatternAnalyzerService> _patternAnalyzerMock;
    private readonly IOptions<AgentOptions> _options;
    private readonly SemanticMemoryService _sut;
    private readonly Guid _testUserId;

    public SemanticMemoryServiceTests()
    {
        _loggerMock = new Mock<ILogger<SemanticMemoryService>>();
        _memoryRepositoryMock = new Mock<ISemanticMemoryRepository>();
        _embeddingServiceMock = new Mock<EmbeddingService>(MockBehavior.Loose, null, null);
        _patternAnalyzerMock = new Mock<PatternAnalyzerService>(MockBehavior.Loose, null, null, null);
        _testUserId = Guid.NewGuid();

        var agentOptions = new AgentOptions
        {
            Memory = new MemoryOptions
            {
                MaxMemoriesPerQuery = 10,
                MinSimilarityThreshold = 0.7f,
                MemoryRetentionDays = 180
            }
        };

        _options = Options.Create(agentOptions);

        _sut = new SemanticMemoryService(
            _loggerMock.Object,
            _options,
            _memoryRepositoryMock.Object,
            _embeddingServiceMock.Object,
            _patternAnalyzerMock.Object);

        SetupDefaultMocks();
    }

    #region StoreMemoryAsync Tests

    [Fact]
    public async Task StoreMemoryAsync_WithValidContent_StoresMemoryWithEmbedding()
    {
        // Arrange
        var content = "User prefers morning meetings";
        var embedding = CreateTestEmbedding();
        var metadata = new Dictionary<string, object> { ["category"] = "preference" };

        var storedMemory = CreateTestMemory(content, embedding);

        _embeddingServiceMock
            .Setup(e => e.GenerateEmbeddingAsync(content, It.IsAny<CancellationToken>()))
            .ReturnsAsync(embedding);

        _memoryRepositoryMock
            .Setup(r => r.UpsertMemoryAsync(
                _testUserId,
                MemoryType.Preference,
                content,
                embedding,
                It.IsAny<JsonDocument>()))
            .ReturnsAsync(storedMemory);

        // Act
        var result = await _sut.StoreMemoryAsync(
            _testUserId,
            MemoryType.Preference,
            content,
            metadata);

        // Assert
        result.Should().NotBeEmpty();
        _embeddingServiceMock.Verify(
            e => e.GenerateEmbeddingAsync(content, It.IsAny<CancellationToken>()),
            Times.Once);
        _memoryRepositoryMock.Verify(
            r => r.UpsertMemoryAsync(
                _testUserId,
                MemoryType.Preference,
                content,
                embedding,
                It.IsAny<JsonDocument>()),
            Times.Once);
    }

    [Fact]
    public async Task StoreMemoryAsync_WithEmptyContent_ThrowsArgumentException()
    {
        // Act
        Func<Task> act = async () => await _sut.StoreMemoryAsync(
            _testUserId,
            MemoryType.Preference,
            string.Empty);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Memory content cannot be empty*");
    }

    [Fact]
    public async Task StoreMemoryAsync_WithMetadata_IncludesMetadataInStorage()
    {
        // Arrange
        var content = "Test memory";
        var metadata = new Dictionary<string, object>
        {
            ["category"] = "task",
            ["priority"] = "high",
            ["source"] = "email"
        };

        // Act
        await _sut.StoreMemoryAsync(_testUserId, MemoryType.Pattern, content, metadata);

        // Assert
        _memoryRepositoryMock.Verify(
            r => r.UpsertMemoryAsync(
                _testUserId,
                MemoryType.Pattern,
                content,
                It.IsAny<Vector>(),
                It.Is<JsonDocument>(doc => doc != null)),
            Times.Once);
    }

    [Fact]
    public async Task StoreMemoryAsync_WhenEmbeddingFails_ThrowsInvalidOperationException()
    {
        // Arrange
        _embeddingServiceMock
            .Setup(e => e.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Embedding service unavailable"));

        // Act
        Func<Task> act = async () => await _sut.StoreMemoryAsync(
            _testUserId,
            MemoryType.Preference,
            "test content");

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Failed to store semantic memory*");
    }

    #endregion

    #region SearchSimilarMemoriesAsync Tests

    [Fact]
    public async Task SearchSimilarMemoriesAsync_WithValidQuery_ReturnsRelevantMemories()
    {
        // Arrange
        var queryText = "Find preferences about meetings";
        var queryEmbedding = CreateTestEmbedding();
        var similarMemories = CreateTestMemories(3);

        _embeddingServiceMock
            .Setup(e => e.GenerateEmbeddingAsync(queryText, It.IsAny<CancellationToken>()))
            .ReturnsAsync(queryEmbedding);

        _memoryRepositoryMock
            .Setup(r => r.SearchSimilarMemoriesAsync(
                _testUserId,
                queryEmbedding,
                It.IsAny<int>(),
                It.IsAny<float>(),
                null))
            .ReturnsAsync(similarMemories);

        // Act
        var results = await _sut.SearchSimilarMemoriesAsync(_testUserId, queryText);

        // Assert
        results.Should().HaveCount(3);
        results.Should().AllBeOfType<MemorySearchResult>();
        results.Should().AllSatisfy(r => r.Memory.Should().NotBeNull());
    }

    [Fact]
    public async Task SearchSimilarMemoriesAsync_WithEmptyQuery_ReturnsEmptyList()
    {
        // Act
        var results = await _sut.SearchSimilarMemoriesAsync(_testUserId, string.Empty);

        // Assert
        results.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchSimilarMemoriesAsync_WithTypeFilter_FiltersCorrectly()
    {
        // Arrange
        var queryText = "Find task patterns";
        var queryEmbedding = CreateTestEmbedding();
        var taskMemories = CreateTestMemories(2, MemoryType.Pattern);

        _embeddingServiceMock
            .Setup(e => e.GenerateEmbeddingAsync(queryText, It.IsAny<CancellationToken>()))
            .ReturnsAsync(queryEmbedding);

        _memoryRepositoryMock
            .Setup(r => r.SearchSimilarMemoriesAsync(
                _testUserId,
                queryEmbedding,
                It.IsAny<int>(),
                It.IsAny<float>(),
                MemoryType.Pattern))
            .ReturnsAsync(taskMemories);

        // Act
        var results = await _sut.SearchSimilarMemoriesAsync(
            _testUserId,
            queryText,
            filterByType: MemoryType.Pattern);

        // Assert
        _memoryRepositoryMock.Verify(
            r => r.SearchSimilarMemoriesAsync(
                _testUserId,
                queryEmbedding,
                It.IsAny<int>(),
                It.IsAny<float>(),
                MemoryType.Pattern),
            Times.Once);
    }

    [Fact]
    public async Task SearchSimilarMemoriesAsync_WhenSearchFails_ReturnsEmptyList()
    {
        // Arrange
        _embeddingServiceMock
            .Setup(e => e.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Embedding failed"));

        // Act
        var results = await _sut.SearchSimilarMemoriesAsync(_testUserId, "test query");

        // Assert
        results.Should().BeEmpty("should gracefully handle errors and return empty list");
    }

    #endregion

    #region GetRecentPatternsAsync Tests

    [Fact]
    public async Task GetRecentPatternsAsync_WithValidDays_ReturnsRecentMemories()
    {
        // Arrange
        var recentMemories = CreateTestMemories(5);
        _memoryRepositoryMock
            .Setup(r => r.GetActiveMemoriesAsync(_testUserId, null))
            .ReturnsAsync(recentMemories);

        // Act
        var results = await _sut.GetRecentPatternsAsync(_testUserId, days: 30);

        // Assert
        results.Should().NotBeEmpty();
        results.Should().AllSatisfy(m => m.IsActive.Should().BeTrue());
    }

    [Fact]
    public async Task GetRecentPatternsAsync_WithTypeFilter_ReturnsFilteredMemories()
    {
        // Arrange
        var preferenceMemories = CreateTestMemories(3, MemoryType.Preference);
        _memoryRepositoryMock
            .Setup(r => r.GetActiveMemoriesAsync(_testUserId, MemoryType.Preference))
            .ReturnsAsync(preferenceMemories);

        // Act
        var results = await _sut.GetRecentPatternsAsync(
            _testUserId,
            days: 30,
            filterByType: MemoryType.Preference);

        // Assert
        results.Should().AllSatisfy(m => m.MemoryType.Should().Be(MemoryType.Preference));
    }

    [Fact]
    public async Task GetRecentPatternsAsync_WhenRepositoryFails_ReturnsEmptyList()
    {
        // Arrange
        _memoryRepositoryMock
            .Setup(r => r.GetActiveMemoriesAsync(It.IsAny<Guid>(), It.IsAny<MemoryType?>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act
        var results = await _sut.GetRecentPatternsAsync(_testUserId);

        // Assert
        results.Should().BeEmpty();
    }

    #endregion

    #region GetSimilarDaysAsync Tests

    [Fact]
    public async Task GetSimilarDaysAsync_WithSpecificDayOfWeek_ReturnsMatchingMemories()
    {
        // Arrange
        var mondayMemories = CreateTestMemories(4);
        _memoryRepositoryMock
            .Setup(r => r.GetMemoriesByDayOfWeekAsync(_testUserId, DayOfWeek.Monday, 8))
            .ReturnsAsync(mondayMemories);

        // Act
        var results = await _sut.GetSimilarDaysAsync(
            _testUserId,
            dayOfWeek: DayOfWeek.Monday,
            lookbackWeeks: 8);

        // Assert
        results.Should().HaveCount(4);
        _memoryRepositoryMock.Verify(
            r => r.GetMemoriesByDayOfWeekAsync(_testUserId, DayOfWeek.Monday, 8),
            Times.Once);
    }

    [Fact]
    public async Task GetSimilarDaysAsync_WithoutDayOfWeek_UsesCurrentDay()
    {
        // Arrange
        var currentDay = DateTimeOffset.UtcNow.DayOfWeek;
        var memories = CreateTestMemories(2);
        _memoryRepositoryMock
            .Setup(r => r.GetMemoriesByDayOfWeekAsync(_testUserId, currentDay, It.IsAny<int>()))
            .ReturnsAsync(memories);

        // Act
        var results = await _sut.GetSimilarDaysAsync(_testUserId);

        // Assert
        _memoryRepositoryMock.Verify(
            r => r.GetMemoriesByDayOfWeekAsync(_testUserId, currentDay, It.IsAny<int>()),
            Times.Once);
    }

    #endregion

    #region GetMemoryStatsAsync Tests

    [Fact]
    public async Task GetMemoryStatsAsync_WithMemories_ReturnsCorrectStatistics()
    {
        // Arrange
        var allMemories = CreateTestMemories(10);
        allMemories[0].AccessCount = 50;
        allMemories[1].AccessCount = 30;

        _memoryRepositoryMock
            .Setup(r => r.GetAllAsync())
            .ReturnsAsync(allMemories);

        // Act
        var stats = await _sut.GetMemoryStatsAsync(_testUserId);

        // Assert
        stats.Should().NotBeNull();
        stats.UserId.Should().Be(_testUserId);
        stats.TotalActiveMemories.Should().Be(10);
        stats.TopAccessedMemories.Should().NotBeEmpty();
        stats.AverageRelevanceScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task GetMemoryStatsAsync_WithNoMemories_ReturnsZeroStats()
    {
        // Arrange
        _memoryRepositoryMock
            .Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<SemanticMemory>());

        // Act
        var stats = await _sut.GetMemoryStatsAsync(_testUserId);

        // Assert
        stats.TotalActiveMemories.Should().Be(0);
        stats.AverageRelevanceScore.Should().Be(0);
        stats.TopAccessedMemories.Should().BeEmpty();
    }

    #endregion

    #region UpdateRelevanceScoreAsync Tests

    [Fact]
    public async Task UpdateRelevanceScoreAsync_WithValidScore_UpdatesMemory()
    {
        // Arrange
        var memoryId = Guid.NewGuid();
        var memory = CreateTestMemory("test", CreateTestEmbedding());
        memory.MemoryId = memoryId;

        _memoryRepositoryMock
            .Setup(r => r.GetByIdAsync(memoryId))
            .ReturnsAsync(memory);

        // Act
        await _sut.UpdateRelevanceScoreAsync(memoryId, 0.9f);

        // Assert
        _memoryRepositoryMock.Verify(
            r => r.UpdateRelevanceScoresAsync(
                _testUserId,
                It.Is<Dictionary<Guid, float>>(d => d[memoryId] == 0.9f)),
            Times.Once);
    }

    [Fact]
    public async Task UpdateRelevanceScoreAsync_WithInvalidScore_ThrowsArgumentException()
    {
        // Arrange
        var memoryId = Guid.NewGuid();

        // Act & Assert
        Func<Task> actHigh = async () => await _sut.UpdateRelevanceScoreAsync(memoryId, 1.5f);
        Func<Task> actLow = async () => await _sut.UpdateRelevanceScoreAsync(memoryId, -0.5f);

        await actHigh.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Relevance score must be between 0.0 and 1.0*");
        await actLow.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Relevance score must be between 0.0 and 1.0*");
    }

    #endregion

    #region Helper Methods

    private void SetupDefaultMocks()
    {
        _embeddingServiceMock
            .Setup(e => e.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateTestEmbedding());
    }

    private static Vector CreateTestEmbedding()
    {
        var values = new float[384];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = (float)(Random.Shared.NextDouble() * 2 - 1);
        }
        return new Vector(values);
    }

    private SemanticMemory CreateTestMemory(string content, Vector embedding)
    {
        return new SemanticMemory
        {
            MemoryId = Guid.NewGuid(),
            UserId = _testUserId,
            MemoryType = MemoryType.Preference,
            Content = content,
            Embedding = embedding,
            RelevanceScore = 0.8f,
            AccessCount = 0,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    private List<SemanticMemory> CreateTestMemories(int count, MemoryType? type = null)
    {
        var memories = new List<SemanticMemory>();
        for (int i = 0; i < count; i++)
        {
            var memory = CreateTestMemory($"Test memory {i}", CreateTestEmbedding());
            if (type.HasValue)
            {
                memory.MemoryType = type.Value;
            }
            memory.RelevanceScore = 0.7f + (i * 0.01f);
            memory.AccessCount = i * 5;
            memories.Add(memory);
        }
        return memories;
    }

    #endregion
}
