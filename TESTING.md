# Testing Guide - Daily Life Manager

## Overview

This document provides comprehensive guidelines for testing the Daily Life Manager project. Our testing strategy emphasizes automated unit testing, integration testing, and continuous quality assurance.

## Test Project Structure

```
tests/
├── DailyLifeManager.Core.Tests/
│   ├── Services/
│   │   └── [Core service tests]
│   ├── TestUtilities/
│   │   ├── TestDataBuilder.cs
│   │   └── MockHelper.cs
│   └── DailyLifeManager.Core.Tests.csproj
│
├── DailyLifeManager.Infrastructure.Tests/
│   ├── Services/
│   │   ├── PriorityCalculatorTests.cs
│   │   ├── TokenManagerTests.cs
│   │   └── [Other infrastructure tests]
│   └── DailyLifeManager.Infrastructure.Tests.csproj
│
└── DailyLifeManager.Agent.Tests/
    ├── Services/
    │   ├── SemanticMemoryServiceTests.cs
    │   └── [Other agent tests]
    └── DailyLifeManager.Agent.Tests.csproj
```

## Testing Frameworks and Libraries

### Core Testing Stack

- **xUnit** (v2.x): Primary testing framework
  - Modern, cross-platform testing framework
  - Supports parallel test execution
  - Excellent Visual Studio and CLI integration

- **FluentAssertions** (v8.7.1): Assertion library
  - Readable, expressive assertions
  - Better error messages
  - Chainable syntax

- **Moq** (v4.20.x): Mocking framework
  - Mock interfaces and abstract classes
  - Verify method calls
  - Setup return values and exceptions

- **AutoFixture** (v4.18.1): Test data generation
  - Automatic test data creation
  - Reduces boilerplate code
  - xUnit integration

- **Microsoft.EntityFrameworkCore.InMemory** (v9.0.x): In-memory database
  - Fast integration testing
  - No external dependencies
  - Full EF Core API support

## Running Tests

### Command Line

```bash
# Run all tests
dotnet test

# Run tests in a specific project
dotnet test tests/DailyLifeManager.Infrastructure.Tests/

# Run tests with detailed output
dotnet test --verbosity detailed

# Run tests with code coverage
dotnet test --collect:"XPlat Code Coverage"

# Run specific test by name
dotnet test --filter "FullyQualifiedName~PriorityCalculatorTests"

# Run tests in parallel (default behavior)
dotnet test --parallel
```

### Visual Studio / Rider

1. Open Test Explorer
2. Click "Run All Tests" or select specific tests
3. View results, coverage, and debugging information

## Test Organization Patterns

### Arrange-Act-Assert (AAA) Pattern

All tests follow the AAA pattern for consistency:

```csharp
[Fact]
public async Task MethodName_Scenario_ExpectedResult()
{
    // Arrange - Set up test data and dependencies
    var testData = CreateTestData();
    var serviceMock = new Mock<IService>();
    serviceMock.Setup(s => s.Method()).Returns(expectedValue);

    // Act - Execute the method under test
    var result = await _sut.MethodUnderTest(testData);

    // Assert - Verify the results
    result.Should().NotBeNull();
    result.Value.Should().Be(expectedValue);
    serviceMock.Verify(s => s.Method(), Times.Once);
}
```

### Test Naming Conventions

Use descriptive names that clearly indicate:
1. **Method being tested**
2. **Scenario or condition**
3. **Expected outcome**

**Examples:**
- `CalculateBaseScore_WithHighPriorityCategory_ReturnsHighScore`
- `StoreTokensAsync_WithValidTokenResponse_StoresEncryptedToken`
- `SearchSimilarMemoriesAsync_WithEmptyQuery_ReturnsEmptyList`

**Alternative pattern (Given-When-Then):**
- `GivenOverdueTask_WhenCalculatingUrgency_ThenReturnsThreePointZero`

## Test Utilities

### TestDataBuilder

Located in `tests/DailyLifeManager.Core.Tests/TestUtilities/TestDataBuilder.cs`

Provides fluent API for creating test data:

```csharp
// Create a test task
var task = TestDataBuilder.CreateRawTask()
    .WithTitle("Critical Bug Fix")
    .WithCategory("bug-critical")
    .WithDeadlineDaysFromNow(1)
    .AsOverdueTask()
    .Build();

// Create test user preferences
var preferences = TestDataBuilder.CreateUserPreferences()
    .WithUserId("test-user-123")
    .WithWorkingHours("09:00", "17:00", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday")
    .WithCategoryConfig("high", 5, "#FF0000")
    .WithKeywordPriority("urgent", 15m)
    .Build();

// Create calendar events
var meeting = TestDataBuilder.CreateCalendarEvent()
    .WithTitle("Team Standup")
    .StartingIn(2) // 2 hours from now
    .WithDuration(DateTime.Now.AddHours(2), 30)
    .AsMandatory()
    .Build();
```

### MockHelper

Located in `tests/DailyLifeManager.Core.Tests/TestUtilities/MockHelper.cs`

Provides standardized mock creation and verification:

```csharp
// Create logger mock
var logger = MockHelper.CreateLogger<MyService>();

// Verify logging occurred
MockHelper.VerifyErrorLogged(logger, Times.Once());
MockHelper.VerifyInformationLogged(logger);

// Setup async exceptions
MockHelper.SetupAsyncToThrow(
    serviceMock,
    s => s.MethodAsync(),
    new InvalidOperationException("Test exception")
);
```

## Test Coverage by Service

### PriorityCalculatorTests (15+ tests)

Tests the priority calculation algorithm including:
- ✅ Base score calculation from category priorities
- ✅ Urgency multipliers (overdue, today, tomorrow, week, later)
- ✅ Context multipliers based on time of day
- ✅ Email sender boosts (critical, high, medium, low)
- ✅ Keyword boosts with diminishing returns
- ✅ Blocking task detection
- ✅ Calendar conflict penalties
- ✅ Mandatory vs optional event handling
- ✅ Edge cases (null values, empty inputs)

**Key Test Cases:**
```csharp
// Urgency multiplier tests
CalculateUrgencyMultiplier_WhenTaskIsOverdue_ReturnsThreePointZero()
CalculateUrgencyMultiplier_WithVariousDeadlines_ReturnsExpectedMultiplier()

// Boost calculation tests
CalculateBoosts_WithCriticalEmailSender_ReturnsHighBoost()
CalculateBoosts_WithMultipleBoosts_CapsAtFifty()

// Penalty tests
CalculatePenalties_WithPartialCalendarConflict_ReturnsPenalty()
CalculatePenalties_WithMandatoryEventConflict_ReturnsHigherPenalty()
```

### TokenManagerTests (12+ tests)

Tests OAuth token management including:
- ✅ Encrypted token storage
- ✅ Token retrieval with expiration checking
- ✅ Automatic token refresh within 5-minute window
- ✅ Token decryption (access and refresh tokens)
- ✅ Soft delete (mark as invalid)
- ✅ Authentication status reporting
- ✅ Error handling (encryption failures, missing tokens)
- ✅ Database integration (EF Core in-memory)

**Key Test Cases:**
```csharp
// Storage tests
StoreTokensAsync_WithValidTokenResponse_StoresEncryptedToken()
StoreTokensAsync_WithExistingToken_UpdatesExistingRecord()

// Refresh tests
RefreshTokenIfNeededAsync_WithinRefreshWindow_RefreshesToken()
RefreshTokenIfNeededAsync_WhenRefreshFails_MarksTokenInvalid()

// Decryption tests
DecryptAccessTokenAsync_WithValidToken_ReturnsDecryptedToken()
DecryptAccessTokenAsync_WhenDecryptionFails_ThrowsInvalidOperationException()
```

### UserScheduleManagerTests (8+ tests)

Tests Hangfire schedule synchronization:
- ✅ Multi-user schedule synchronization
- ✅ Active vs inactive user handling
- ✅ Enabled vs disabled summary configuration
- ✅ Schedule creation and removal
- ✅ Cron expression generation
- ✅ Timezone handling
- ✅ Job ID conventions

**Key Test Cases:**
```csharp
SyncAllUserSchedulesAsync_WithActiveUsers_CreatesSchedules()
SyncAllUserSchedulesAsync_WithMixedUsers_HandlesCorrectly()
SyncUserScheduleAsync_WithDisabledSummary_RemovesSchedule()
GetScheduledUsersAsync_WithEnabledUsers_ReturnsUserIds()
```

### SemanticMemoryServiceTests (8+ tests)

Tests AI-powered semantic memory storage and retrieval:
- ✅ Memory storage with automatic embedding generation
- ✅ Vector similarity search
- ✅ Hybrid search (semantic + keyword)
- ✅ Pattern retrieval by date range
- ✅ Day-of-week pattern matching
- ✅ Memory statistics and analytics
- ✅ Relevance score updates
- ✅ Error handling and graceful degradation

**Key Test Cases:**
```csharp
StoreMemoryAsync_WithValidContent_StoresMemoryWithEmbedding()
SearchSimilarMemoriesAsync_WithValidQuery_ReturnsRelevantMemories()
GetRecentPatternsAsync_WithTypeFilter_ReturnsFilteredMemories()
GetMemoryStatsAsync_WithMemories_ReturnsCorrectStatistics()
```

## Mocking Strategies

### Database Mocking

Use EF Core in-memory database for integration tests:

```csharp
public class ServiceTests : IDisposable
{
    private readonly DailyLifeManagerDbContext _context;

    public ServiceTests()
    {
        var options = new DbContextOptionsBuilder<DailyLifeManagerDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new DailyLifeManagerDbContext(options);
    }

    public void Dispose()
    {
        _context?.Dispose();
        GC.SuppressFinalize(this);
    }
}
```

### Service Mocking

Mock external dependencies:

```csharp
// Mock encryption service
var encryptionMock = new Mock<IEncryptionService>();
encryptionMock
    .Setup(e => e.Encrypt(It.IsAny<string>()))
    .Returns((string input) => Encoding.UTF8.GetBytes(input));

// Mock OAuth service
var oauthMock = new Mock<IOAuthService>();
oauthMock
    .Setup(s => s.RefreshTokenAsync(
        It.IsAny<Guid>(),
        It.IsAny<string>(),
        It.IsAny<CancellationToken>()))
    .ReturnsAsync(new TokenResponse { /* ... */ });
```

### Logger Mocking

Always mock ILogger to avoid null reference exceptions:

```csharp
var loggerMock = new Mock<ILogger<MyService>>();
// Logger doesn't need setup, Moq handles it gracefully
```

## Code Coverage

### Generating Coverage Reports

```bash
# Install coverage tool
dotnet tool install --global dotnet-coverage

# Run tests with coverage
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage

# Generate HTML report (requires ReportGenerator)
dotnet tool install --global dotnet-reportgenerator-globaltool
reportgenerator -reports:"./coverage/**/coverage.cobertura.xml" -targetdir:"./coverage/report" -reporttypes:Html
```

### Coverage Goals

- **Core business logic**: 80%+ coverage
- **Service layer**: 75%+ coverage
- **Infrastructure**: 70%+ coverage
- **API controllers**: 60%+ coverage (integration tests)

## Best Practices

### 1. Test Independence

Each test should be independent and not rely on execution order:

```csharp
// ✅ Good - Each test creates its own data
[Fact]
public async Task Test1()
{
    var testData = CreateTestData();
    // ... test logic
}

[Fact]
public async Task Test2()
{
    var testData = CreateTestData();
    // ... test logic
}

// ❌ Bad - Tests depend on shared state
private static int _sharedCounter = 0;
```

### 2. Use Theory for Parameterized Tests

```csharp
[Theory]
[InlineData(0, 2.0)]   // Due today
[InlineData(1, 1.5)]   // Due tomorrow
[InlineData(7, 1.2)]   // Due this week
[InlineData(30, 1.0)]  // Due later
public void CalculateUrgency_WithVariousDeadlines_ReturnsExpectedMultiplier(
    int daysFromNow,
    decimal expected)
{
    // Test implementation
}
```

### 3. Test Both Happy and Sad Paths

```csharp
// Happy path
[Fact]
public async Task Method_WithValidInput_ReturnsSuccess()

// Sad paths
[Fact]
public async Task Method_WithNullInput_ThrowsArgumentNullException()

[Fact]
public async Task Method_WithInvalidData_ThrowsValidationException()

[Fact]
public async Task Method_WhenServiceFails_HandlesGracefully()
```

### 4. Use Descriptive Assertions

```csharp
// ✅ Good - Clear intent and better error messages
result.Should().NotBeNull("because the service should always return a result");
result.Value.Should().Be(42, "because the calculation should sum to 42");
result.Items.Should().HaveCount(3, "because three items were added");

// ❌ Bad - Generic assertions
Assert.NotNull(result);
Assert.Equal(42, result.Value);
Assert.Equal(3, result.Items.Count);
```

### 5. Clean Up Resources

```csharp
public class ServiceTests : IDisposable
{
    private readonly DbContext _context;
    private readonly HttpClient _httpClient;

    public void Dispose()
    {
        _context?.Dispose();
        _httpClient?.Dispose();
        GC.SuppressFinalize(this);
    }
}
```

## Continuous Integration

### GitHub Actions Example

```yaml
name: Tests

on: [push, pull_request]

jobs:
  test:
    runs-on: ubuntu-latest

    steps:
    - uses: actions/checkout@v3

    - name: Setup .NET
      uses: actions/setup-dotnet@v3
      with:
        dotnet-version: '9.0.x'

    - name: Restore dependencies
      run: dotnet restore

    - name: Build
      run: dotnet build --no-restore

    - name: Test
      run: dotnet test --no-build --verbosity normal --collect:"XPlat Code Coverage"

    - name: Upload coverage
      uses: codecov/codecov-action@v3
      with:
        files: ./coverage/**/coverage.cobertura.xml
```

## Troubleshooting

### Common Issues

**Issue: Tests fail with "Database is locked"**
```csharp
// Solution: Use unique database names
.UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
```

**Issue: Async tests hanging**
```csharp
// Solution: Always await async calls
var result = await service.MethodAsync(); // ✅
var result = service.MethodAsync().Result; // ❌ Can deadlock
```

**Issue: Mock not being called**
```csharp
// Solution: Verify setup matches call
mock.Setup(m => m.Method(It.IsAny<string>())); // Setup
mock.Verify(m => m.Method(It.IsAny<string>()), Times.Once); // Verify must match
```

**Issue: FluentAssertions ambiguous**
```csharp
// Solution: Be specific about collection assertions
result.Should().BeEquivalentTo(expected); // Deep comparison
result.Should().Equal(expected); // Sequence comparison
```

## Additional Resources

- [xUnit Documentation](https://xunit.net/)
- [FluentAssertions Documentation](https://fluentassertions.com/)
- [Moq Quickstart](https://github.com/moq/moq4/wiki/Quickstart)
- [AutoFixture Cheat Sheet](https://github.com/AutoFixture/AutoFixture/wiki/Cheat-Sheet)
- [EF Core Testing](https://learn.microsoft.com/en-us/ef/core/testing/)

## Contributing

When adding new tests:

1. Follow the existing patterns and naming conventions
2. Add tests to the appropriate test project
3. Ensure tests are independent and repeatable
4. Include both positive and negative test cases
5. Document complex test scenarios
6. Run all tests locally before committing
7. Maintain or improve code coverage

## Summary

The Daily Life Manager test suite provides comprehensive coverage of core business logic with:

- **50+ unit tests** across critical services
- **Modern testing stack** (xUnit, FluentAssertions, Moq, AutoFixture)
- **Test utilities** for consistent data creation
- **In-memory database testing** for fast feedback
- **CI/CD integration** ready
- **Well-documented patterns** and best practices

Regular testing ensures code quality, prevents regressions, and enables confident refactoring.
