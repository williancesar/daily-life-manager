# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Daily Life Manager is an AI-powered task management system that generates personalized daily todo lists by analyzing Gmail, Google Calendar, and notes using Claude AI. Built with .NET 9.0, it uses Semantic Kernel for AI orchestration, PostgreSQL with pgvector for semantic memory, Redis for caching, and Hangfire for scheduled background jobs.

## Common Commands

### Build and Run

```bash
# Build the entire solution
dotnet build

# Build specific project
dotnet build src/DailyLifeManager.Api
dotnet build src/DailyLifeManager.Scheduler

# Run API (default port 5000)
cd src/DailyLifeManager.Api
dotnet run

# Run Scheduler (default port 5001)
cd src/DailyLifeManager.Scheduler
dotnet run
```

### Database Migrations

```bash
# Add new migration
cd src/DailyLifeManager.Infrastructure
dotnet ef migrations add MigrationName --context DailyLifeManagerDbContext

# Apply migrations
dotnet ef database update --context DailyLifeManagerDbContext

# Remove last migration (if not applied)
dotnet ef migrations remove --context DailyLifeManagerDbContext

# Generate SQL script
dotnet ef migrations script --context DailyLifeManagerDbContext
```

### Testing

```bash
# Run all tests
dotnet test

# Run tests in specific project
dotnet test tests/DailyLifeManager.Infrastructure.Tests
dotnet test tests/DailyLifeManager.Agent.Tests
dotnet test tests/DailyLifeManager.Core.Tests

# Run tests with coverage
dotnet test --collect:"XPlat Code Coverage"

# Run specific test by name filter
dotnet test --filter "FullyQualifiedName~PriorityCalculatorTests"
```

### Docker

```bash
# Start infrastructure (PostgreSQL + Redis)
docker-compose up -d

# Stop infrastructure
docker-compose down

# Start full stack (including API and Scheduler)
docker-compose -f docker-compose.full.yml up --build

# View logs
docker-compose logs -f
docker-compose logs -f postgres
docker-compose logs -f redis
```

### Configuration

```bash
# Initialize user secrets (run from repository root)
./scripts/init-secrets.sh  # Linux/Mac
.\scripts\init-secrets.ps1  # Windows

# Manage user secrets manually
dotnet user-secrets set "OAuth:Google:ClientId" "value" --project src/DailyLifeManager.Api
dotnet user-secrets list --project src/DailyLifeManager.Api
dotnet user-secrets clear --project src/DailyLifeManager.Api
```

## Architecture Overview

### Clean Architecture Layers

The solution follows clean architecture with clear dependency rules:

1. **Core** (`DailyLifeManager.Core`): Domain entities, interfaces, business models. No external dependencies.
2. **Infrastructure** (`DailyLifeManager.Infrastructure`): EF Core, repositories, OAuth services, external API implementations.
3. **Agent** (`DailyLifeManager.Agent`): AI orchestration with Semantic Kernel, Claude integration, plugins, semantic memory.
4. **API** (`DailyLifeManager.Api`): REST endpoints, OAuth flows, health checks.
5. **Scheduler** (`DailyLifeManager.Scheduler`): Hangfire background jobs, per-user scheduling, resilience patterns.
6. **Shared** (`DailyLifeManager.Shared`): Common utilities.

### Key Components

**OAuth Flow (PKCE)**:
- `OAuthStateManager`: Manages CSRF state tokens with one-time use
- `PkceHelper`: Generates code verifier/challenge for OAuth 2.0 PKCE
- `TokenManager`: Encrypts, stores, and automatically refreshes access/refresh tokens
- `OAuthTokenHandler`: Injects tokens into HTTP requests for authenticated API calls

**AI Orchestration**:
- `DailyTodoOrchestrator`: Main workflow coordinator for daily task generation
- `ClaudeAgent`: Wraps Anthropic Claude 3.5 Sonnet via Semantic Kernel
- `AnthropicKernelConnector`: Custom connector for Anthropic API (not built-in to SK)
- Plugins: `GmailPlugin`, `GoogleCalendarPlugin`, `TodoistPlugin` (all use REST APIs with authenticated HTTP clients)

**Task Prioritization**:
- `PriorityCalculator`: Multi-factor scoring algorithm (base score × urgency multiplier × context multiplier + boosts - penalties)
- Urgency multipliers: Overdue (3.0x), Today (2.0x), Tomorrow (1.5x), Week (1.2x), Later (1.0x)
- Boosts: Email sender priority (+30), keywords (+30 with diminishing returns), blocking tasks (+15)
- Penalties: Calendar conflicts (-50), workload exceeded (-20)
- Four scheduling strategies: `FrontLoadStrategy`, `BalancedStrategy`, `EnergyBasedStrategy`, `BatchedStrategy`

**Semantic Memory**:
- `SemanticMemoryService`: Stores and retrieves execution patterns using pgvector similarity search
- `EmbeddingService`: Generates embeddings via OpenAI text-embedding-3-small
- `PatternAnalyzerService`: Detects recurring patterns (daily/weekly/monthly habits)
- `MemoryContextBuilder`: Formats historical patterns as context for Claude prompts
- `FeedbackService`: Analyzes execution outcomes and updates pattern relevance

**Hangfire Scheduling**:
- `UserScheduleManager`: Synchronizes per-user cron schedules from database preferences
- `DailyTodoJob`: Main job that executes `DailyTodoOrchestrator.GenerateDailyTodoAsync()`
- `TokenRefreshJob`: Background job every 15 minutes to refresh OAuth tokens within 5-minute expiry window
- `ScheduleSyncService`: Background service that syncs user schedules every 5 minutes
- Custom health checks: `HangfireServerHealthCheck`, `ScheduleSyncHealthCheck`, `RecentExecutionHealthCheck`

### Data Flow for Daily Todo Generation

1. **Trigger**: Hangfire executes `DailyTodoJob.ExecuteAsync(userId)` at user-configured time
2. **Preferences**: Load user preferences (working hours, priority rules, scheduling strategy, category limits)
3. **Data Collection**: Authenticated HTTP clients fetch Gmail unread emails, Calendar events for today
4. **Semantic Memory**: Retrieve similar past patterns and successful task executions via vector search
5. **AI Reasoning**: Claude analyzes emails, calendar, and memory context to extract actionable tasks
6. **Prioritization**: `PriorityCalculator` scores each task, `SchedulingStrategy` determines order
7. **Conflict Detection**: `CalendarConflictDetector` ensures tasks fit within free time slots
8. **Task Creation**: Create tasks in Todoist via `TodoistPlugin` with priorities and due dates
9. **Memory Storage**: Store execution outcome in semantic memory for future personalization
10. **History Tracking**: Record execution in `ExecutionHistory` table with success/failure metrics

## Important Patterns

### Adding a New OAuth Provider

1. Add provider enum to `Core/Models/Auth/OAuthProvider.cs`
2. Add OAuth options to `Core/Models/Configuration/OAuthOptions.cs`
3. Create service implementing `IOAuthService` in `Infrastructure/Services/OAuth/`
4. Register in `OAuthServiceFactory.GetService()`
5. Add configuration to `appsettings.json` and user secrets
6. Add endpoints to `Api/Controllers/AuthController.cs`

### Adding a New Semantic Kernel Plugin

1. Create plugin class in `Agent/Plugins/` with `[KernelFunction]` decorated methods
2. Create model classes in `Agent/Plugins/Models/` for structured data
3. Register in `Agent/Plugins/PluginRegistrationExtensions.cs`
4. Update `DailyTodoOrchestrator` to use the new plugin
5. If OAuth required: Use `AuthenticatedHttpClientFactory` to create HTTP client with automatic token injection

### Adding a New Scheduling Strategy

1. Create class implementing `ISchedulingStrategy` in `Infrastructure/Services/SchedulingStrategies/`
2. Add enum value to `Core/Models/Preferences/SchedulingStrategyType.cs`
3. Register in `Infrastructure/Services/TaskPrioritizationService.cs` strategy factory
4. Update `DefaultPreferences` if needed

### Modifying Task Prioritization

The scoring algorithm is in `Infrastructure/Services/PriorityCalculator.cs`:
- `CalculateBaseScore()`: Maps category to base score (1-10)
- `CalculateUrgencyMultiplier()`: Time-based urgency (overdue gets 3.0x)
- `CalculateContextMultiplier()`: Time-of-day multiplier (morning 1.2x)
- `CalculateBoosts()`: Positive adjustments (sender priority, keywords, blocking tasks)
- `CalculatePenalties()`: Negative adjustments (calendar conflicts, workload)

All constants are in `PriorityCalculator.Constants` nested class for easy tuning.

## Configuration Hierarchy

Configuration loads in this priority order (later overrides earlier):

1. `appsettings.json` (base structure)
2. `appsettings.{Environment}.json` (environment-specific)
3. .NET User Secrets (local development, `dotnet user-secrets`)
4. Environment variables (Docker, production)
5. Azure Key Vault / AWS Secrets Manager (production recommended)

**Environment variable format**: Use double underscore for nesting (e.g., `OAuth__Google__ClientId` maps to `OAuth:Google:ClientId` in JSON).

## Testing Guidelines

- Use xUnit, FluentAssertions, Moq, AutoFixture
- Follow AAA pattern (Arrange, Act, Assert)
- Test naming: `MethodName_Scenario_ExpectedResult`
- Use `TestDataBuilder` for consistent test data creation (fluent API)
- Use `MockHelper` for standardized mock creation
- Use EF Core in-memory database for integration tests with unique DB names: `.UseInMemoryDatabase(Guid.NewGuid().ToString())`
- Each test should be independent; use constructor for setup, `IDisposable` for cleanup
- Test both happy paths and error cases

## Key Dependencies

- **Anthropic Claude**: AI reasoning via custom Semantic Kernel connector (`AnthropicKernelConnector`)
- **Semantic Kernel 1.66.0**: AI orchestration framework (note: we use custom Anthropic connector, not built-in)
- **Entity Framework Core 9.0**: ORM with PostgreSQL and pgvector extension
- **Hangfire 1.8.14**: Background job scheduling with Redis storage
- **Polly 8.4.2**: Resilience patterns (retry, circuit breaker, timeout)
- **Serilog**: Structured logging to console and file
- **OpenAI API**: Only for text-embedding-3-small (embeddings), not for completions

## Security Notes

- OAuth tokens are encrypted at rest using AES-256 via `EncryptionService`
- Never commit secrets; use .NET User Secrets for local development
- Encryption key must be 256-bit base64-encoded: `openssl rand -base64 32`
- OAuth uses PKCE (Proof Key for Code Exchange) for enhanced security
- State parameters are one-time use CSRF tokens stored in Redis with 10-minute expiry
- All OAuth redirect URIs must be configured in provider consoles and match exactly

## Common Issues

**"Connection string not configured"**: Ensure `ConnectionStrings:DefaultConnection` is set in user secrets or environment variables.

**"No Hangfire servers available"**: Ensure `DailyLifeManager.Scheduler` is running; check Redis connection.

**"OAuth redirect URI mismatch"**: Verify redirect URI in provider console exactly matches configuration (including protocol, port, trailing slash).

**"pgvector extension not found"**: Use `pgvector/pgvector:pg16` Docker image, not plain PostgreSQL.

**EF migrations fail**: Always run from `src/DailyLifeManager.Infrastructure` directory and specify `--context DailyLifeManagerDbContext`.

**Tests fail with database locked**: Use unique in-memory database names per test: `.UseInMemoryDatabase(Guid.NewGuid().ToString())`.

## Additional Documentation

- **Architecture**: See `docs/architecture/` for detailed design documents on Hangfire scheduler, OAuth flow, and task prioritization
- **Configuration**: See `CONFIGURATION.md` for complete setup guide
- **Testing**: See `TESTING.md` for testing patterns and best practices
- **README**: See `README.md` for quick start and feature overview
