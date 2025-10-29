# Hangfire Scheduler Architecture
## Daily Life Manager - Scheduled Todo Generation System

**Version:** 1.0
**Last Updated:** 2025-10-20
**Author:** Backend System Architect
**Status:** Design Document

---

## Table of Contents

1. [Executive Summary](#executive-summary)
2. [Architecture Overview](#architecture-overview)
3. [Technology Stack](#technology-stack)
4. [Component Design](#component-design)
5. [Job Scheduling Strategy](#job-scheduling-strategy)
6. [Configuration Design](#configuration-design)
7. [Error Handling & Resilience](#error-handling--resilience)
8. [Monitoring & Observability](#monitoring--observability)
9. [Scalability Considerations](#scalability-considerations)
10. [Security Considerations](#security-considerations)
11. [Implementation Roadmap](#implementation-roadmap)
12. [Appendices](#appendices)

---

## Executive Summary

This document defines the Hangfire-based scheduling architecture for the Daily Life Manager's automated todo generation system. The architecture supports:

- **Multi-user scheduling**: Each user can configure custom execution times (default: 5 AM daily)
- **Redis-backed job storage**: Leverages existing Redis infrastructure for distributed job persistence
- **Resilient execution**: Comprehensive error handling, retry policies, and execution tracking
- **Clean architecture**: Follows SOLID principles with clear separation of concerns
- **Scalability**: Designed for horizontal scaling with distributed job processing

### Key Design Decisions

| Decision | Rationale |
|----------|-----------|
| Hangfire with Redis storage | Mature, battle-tested library with excellent Redis integration for distributed scenarios |
| Worker Service host | Continuous background processing with .NET hosting lifecycle |
| Per-user dynamic scheduling | Flexible scheduling based on user notification preferences |
| Execution history tracking | Comprehensive audit trail using existing ExecutionHistory entity |
| Structured logging | OpenTelemetry-compatible logging for observability |
| Circuit breaker pattern | Prevent cascading failures when external services are degraded |

---

## Architecture Overview

### System Context Diagram

```mermaid
graph TB
    subgraph "External Services"
        Gmail[Gmail API]
        GCal[Google Calendar API]
        Todoist[Todoist API]
        Redis[(Redis<br/>Job Storage)]
        Postgres[(PostgreSQL<br/>Application Data)]
    end

    subgraph "Daily Life Manager"
        Scheduler[Scheduler Worker Service]
        HangfireServer[Hangfire Server]
        JobScheduler[Job Scheduler Service]
        Orchestrator[DailyTodoOrchestrator]

        Scheduler --> HangfireServer
        HangfireServer --> Redis
        HangfireServer --> JobScheduler
        JobScheduler --> Orchestrator
        Orchestrator --> Gmail
        Orchestrator --> GCal
        Orchestrator --> Todoist
        JobScheduler --> Postgres
    end

    User[Users] -.Configure Schedule.-> Postgres
    Postgres -.User Preferences.-> JobScheduler
```

### High-Level Architecture

The scheduler architecture follows a layered approach:

1. **Hosting Layer**: .NET Worker Service that runs as a background service
2. **Job Orchestration Layer**: Hangfire server managing job lifecycle
3. **Business Logic Layer**: Job execution services coordinating workflow
4. **Domain Layer**: DailyTodoOrchestrator performing actual todo generation
5. **Persistence Layer**: Redis (job storage) + PostgreSQL (application data)

### Data Flow

```mermaid
sequenceDiagram
    participant Timer as Hangfire Timer
    participant Server as Hangfire Server
    participant Job as DailyTodoJob
    participant Orchestrator as DailyTodoOrchestrator
    participant History as ExecutionHistory
    participant Redis as Redis Storage

    Timer->>Server: Trigger scheduled job
    Server->>Redis: Check job state
    Redis-->>Server: Job ready
    Server->>Job: Execute(userId, executionContext)
    Job->>History: Create InProgress record
    Job->>Orchestrator: GenerateDailyTodoListAsync(userId)

    alt Success
        Orchestrator-->>Job: DailyTodoResult (Success)
        Job->>History: Update Success status
        Job-->>Server: Job completed
    else Failure
        Orchestrator-->>Job: DailyTodoResult (Failed)
        Job->>History: Update Failed status
        Job-->>Server: Job failed (retry)
    end

    Server->>Redis: Update job state
```

---

## Technology Stack

### NuGet Packages

#### Core Hangfire Packages

```xml
<!-- Hangfire Core and ASP.NET Core Integration -->
<PackageReference Include="Hangfire.Core" Version="1.8.14" />
<PackageReference Include="Hangfire.AspNetCore" Version="1.8.14" />

<!-- Redis Storage for Distributed Scenarios -->
<PackageReference Include="Hangfire.Redis.StackExchange" Version="1.9.3" />

<!-- StackExchange.Redis (dependency) -->
<PackageReference Include="StackExchange.Redis" Version="2.8.16" />
```

#### Supporting Packages

```xml
<!-- Polly for Resilience Patterns -->
<PackageReference Include="Polly" Version="8.4.2" />
<PackageReference Include="Polly.Extensions" Version="8.4.2" />

<!-- OpenTelemetry for Observability -->
<PackageReference Include="OpenTelemetry.Exporter.Console" Version="1.9.0" />
<PackageReference Include="OpenTelemetry.Extensions.Hosting" Version="1.9.0" />
<PackageReference Include="OpenTelemetry.Instrumentation.AspNetCore" Version="1.9.0" />

<!-- Serilog for Structured Logging -->
<PackageReference Include="Serilog.Extensions.Hosting" Version="8.0.0" />
<PackageReference Include="Serilog.Sinks.Console" Version="6.0.0" />
<PackageReference Include="Serilog.Sinks.File" Version="6.0.0" />
<PackageReference Include="Serilog.Enrichers.Environment" Version="3.0.1" />
<PackageReference Include="Serilog.Enrichers.Thread" Version="4.0.0" />
```

### Technology Choices Rationale

| Technology | Purpose | Rationale |
|------------|---------|-----------|
| **Hangfire** | Job scheduling and background processing | Mature, feature-rich, excellent dashboard, Redis support |
| **Redis (StackExchange)** | Distributed job storage | Already in infrastructure, high performance, supports distributed locks |
| **Polly** | Resilience patterns (retry, circuit breaker) | Industry standard for .NET resilience, policy-based approach |
| **Serilog** | Structured logging | Rich ecosystem, structured logging, multiple sinks |
| **OpenTelemetry** | Distributed tracing and metrics | Vendor-neutral observability, industry standard |

---

## Component Design

### Project Structure

```
src/DailyLifeManager.Scheduler/
├── Program.cs                          # Application entry point
├── appsettings.json                    # Configuration
├── appsettings.Development.json        # Dev overrides
├── Configuration/
│   ├── HangfireOptions.cs             # Hangfire configuration model
│   └── SchedulerOptions.cs            # Scheduler-specific options
├── Services/
│   ├── DailyTodoJob.cs                # Main job implementation
│   ├── UserScheduleManager.cs         # User schedule management
│   ├── ExecutionHistoryService.cs     # Execution tracking
│   └── HealthCheckService.cs          # Health monitoring
├── BackgroundServices/
│   ├── HangfireHostedService.cs       # Hangfire server lifecycle
│   └── ScheduleSyncService.cs         # User schedule synchronization
├── Filters/
│   ├── LoggingFilter.cs               # Job execution logging
│   ├── ExecutionHistoryFilter.cs      # Automatic history tracking
│   └── ErrorHandlingFilter.cs         # Global error handling
└── Extensions/
    ├── ServiceCollectionExtensions.cs # DI setup
    └── HangfireExtensions.cs          # Hangfire configuration helpers
```

### Core Components

#### 1. DailyTodoJob

**Responsibility**: Execute daily todo generation for a specific user

```csharp
/// <summary>
/// Hangfire job that executes daily todo list generation for a user.
/// </summary>
public interface IDailyTodoJob
{
    /// <summary>
    /// Executes daily todo generation for the specified user.
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <param name="executionContext">Execution context (job ID, enqueued time, etc.)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task ExecuteAsync(Guid userId, PerformContext executionContext, CancellationToken cancellationToken);
}

/// <summary>
/// Implementation of the daily todo generation job.
/// Orchestrates workflow execution and tracks results in ExecutionHistory.
/// </summary>
public sealed class DailyTodoJob : IDailyTodoJob
{
    private readonly ILogger<DailyTodoJob> _logger;
    private readonly DailyTodoOrchestrator _orchestrator;
    private readonly IExecutionHistoryService _executionHistoryService;
    private readonly IMetrics _metrics;

    // Constructor and implementation details in implementation phase
}
```

**Key Responsibilities**:
- Accept user ID and execution context from Hangfire
- Create ExecutionHistory record with InProgress status
- Invoke DailyTodoOrchestrator.GenerateDailyTodoListAsync()
- Update ExecutionHistory with results (Success/Failed/Partial)
- Emit metrics and structured logs
- Handle exceptions and update error tracking

#### 2. UserScheduleManager

**Responsibility**: Manage per-user recurring job schedules

```csharp
/// <summary>
/// Manages user-specific job schedules based on notification preferences.
/// </summary>
public interface IUserScheduleManager
{
    /// <summary>
    /// Synchronizes all user schedules from database preferences.
    /// </summary>
    Task SynchronizeAllSchedulesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates schedule for a specific user based on their preferences.
    /// </summary>
    Task UpdateUserScheduleAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes schedule for a user (when user is deactivated).
    /// </summary>
    Task RemoveUserScheduleAsync(Guid userId);
}

/// <summary>
/// Implementation manages recurring Hangfire jobs for each user.
/// </summary>
public sealed class UserScheduleManager : IUserScheduleManager
{
    private readonly ILogger<UserScheduleManager> _logger;
    private readonly IRecurringJobManager _recurringJobManager;
    private readonly IServiceProvider _serviceProvider;

    // Implementation creates/updates/removes recurring jobs per user
    // Job ID format: "daily-todo-{userId}"
    // Cron expression derived from user's NotificationPreferences.DailySummary.Time
}
```

**Key Responsibilities**:
- Query database for active users and their notification preferences
- Create/update recurring Hangfire jobs per user with custom schedules
- Use job ID convention: `daily-todo-{userId}`
- Convert time preferences (e.g., "05:00") to cron expressions
- Handle timezone conversions based on user preferences
- Remove jobs for inactive users

#### 3. ExecutionHistoryService

**Responsibility**: Track job execution lifecycle in database

```csharp
/// <summary>
/// Manages ExecutionHistory entity lifecycle for job executions.
/// </summary>
public interface IExecutionHistoryService
{
    /// <summary>
    /// Creates a new execution history record with InProgress status.
    /// </summary>
    Task<Guid> CreateExecutionRecordAsync(Guid userId, string jobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates execution record with success results.
    /// </summary>
    Task UpdateExecutionSuccessAsync(Guid executionId, DailyTodoResult result, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates execution record with failure information.
    /// </summary>
    Task UpdateExecutionFailureAsync(Guid executionId, string errorMessage, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves execution history for a user.
    /// </summary>
    Task<List<ExecutionHistory>> GetUserExecutionHistoryAsync(Guid userId, int count = 10, CancellationToken cancellationToken = default);
}
```

**Key Responsibilities**:
- Create ExecutionHistory records before job execution
- Update records with results from DailyTodoResult
- Map task counts (TotalTasksGenerated, ImportantTasksCount, etc.)
- Store error information in ErrorsEncountered JSONB field
- Track execution metrics (duration, token usage, etc.)

#### 4. ScheduleSyncService

**Responsibility**: Background service that periodically syncs user schedules

```csharp
/// <summary>
/// Background service that periodically synchronizes user schedules.
/// Ensures new users and preference changes are reflected in Hangfire.
/// </summary>
public sealed class ScheduleSyncService : BackgroundService
{
    private readonly ILogger<ScheduleSyncService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IOptions<SchedulerOptions> _options;

    // Runs every N minutes (configurable, default: 5 minutes)
    // Synchronizes all user schedules using UserScheduleManager
}
```

**Key Responsibilities**:
- Run on configurable interval (default: every 5 minutes)
- Invoke UserScheduleManager.SynchronizeAllSchedulesAsync()
- Handle errors gracefully without crashing the service
- Emit heartbeat metrics for monitoring

---

## Job Scheduling Strategy

### Recurring Job Pattern

Hangfire's recurring jobs are used for per-user scheduling:

```csharp
// Job registration pattern
RecurringJob.AddOrUpdate<IDailyTodoJob>(
    recurringJobId: $"daily-todo-{userId}",
    methodCall: job => job.ExecuteAsync(userId, null!, CancellationToken.None),
    cronExpression: cronExpression,
    options: new RecurringJobOptions
    {
        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(userTimezone)
    }
);
```

### Cron Expression Generation

User preferences define execution time in "HH:mm" format (e.g., "05:00"):

```csharp
/// <summary>
/// Converts time string and timezone to cron expression.
/// </summary>
private string GenerateCronExpression(string timeString, string timezone)
{
    // Parse time: "05:00" -> Hour: 5, Minute: 0
    var parts = timeString.Split(':');
    var hour = int.Parse(parts[0]);
    var minute = int.Parse(parts[1]);

    // Generate cron: "0 5 * * *" (daily at 5:00 AM)
    return $"{minute} {hour} * * *";
}
```

### Schedule Synchronization Strategy

**Initial Sync (Startup)**:
1. HangfireHostedService starts Hangfire server
2. ScheduleSyncService queries all active users from database
3. For each user with DailySummary.Enabled = true:
   - Extract schedule time and timezone
   - Create/update recurring job with user-specific cron expression

**Ongoing Sync (Periodic)**:
1. ScheduleSyncService runs every 5 minutes (configurable)
2. Re-synchronizes all user schedules
3. Handles new users, preference updates, and deactivations

**Real-time Updates (Optional Enhancement)**:
- API endpoint triggers immediate schedule update when user changes preferences
- Publishes event to message queue for scheduler to consume

### User Preference Schema

From `UserPreference.NotificationPreferences` JSONB field:

```json
{
  "email": {
    "enabled": true,
    "frequency": "daily"
  },
  "push": {
    "enabled": false
  },
  "summary": {
    "enabled": true,
    "time": "05:00"  // Execution time in HH:mm format
  }
}
```

### Default Schedule

If user preferences are not configured:
- **Default Time**: 05:00 AM
- **Default Timezone**: User's timezone preference (or UTC)
- **Default Frequency**: Daily

---

## Configuration Design

### appsettings.json Structure

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.Hosting.Lifetime": "Information",
      "Hangfire": "Information"
    }
  },

  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=dailylifemanager;Username=dailylifemanager;Password=dev_password_change_in_production",
    "Redis": "localhost:6379"
  },

  "Hangfire": {
    "ServerName": "DailyLifeManager.Scheduler",
    "WorkerCount": 5,
    "Queues": ["default", "critical", "low"],
    "DashboardEnabled": true,
    "DashboardPath": "/hangfire",
    "RetryAttempts": 3,
    "JobExpirationDays": 7,
    "Redis": {
      "Database": 1,
      "Prefix": "dailylife:hangfire:"
    }
  },

  "Scheduler": {
    "SyncIntervalMinutes": 5,
    "EnableScheduleSync": true,
    "DefaultExecutionTime": "05:00",
    "MaxConcurrentJobs": 3,
    "JobTimeoutMinutes": 15
  },

  "Resilience": {
    "RetryPolicy": {
      "MaxRetries": 3,
      "InitialDelaySeconds": 2,
      "BackoffMultiplier": 2.0
    },
    "CircuitBreaker": {
      "FailureThreshold": 5,
      "SamplingDurationSeconds": 60,
      "MinimumThroughput": 10,
      "BreakDurationSeconds": 30
    },
    "Timeout": {
      "JobExecutionTimeoutMinutes": 15,
      "OrchestratorTimeoutMinutes": 10
    }
  },

  "Metrics": {
    "Enabled": true,
    "PrometheusPort": 9090,
    "ExportIntervalSeconds": 10
  },

  "HealthChecks": {
    "Enabled": true,
    "Port": 8080,
    "Path": "/health"
  }
}
```

### Configuration Models

#### HangfireOptions

```csharp
/// <summary>
/// Configuration options for Hangfire.
/// </summary>
public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    /// <summary>
    /// Hangfire server name for identification in dashboard.
    /// </summary>
    public string ServerName { get; set; } = "DailyLifeManager.Scheduler";

    /// <summary>
    /// Number of concurrent worker threads.
    /// </summary>
    public int WorkerCount { get; set; } = 5;

    /// <summary>
    /// Queue names to process (in order of priority).
    /// </summary>
    public string[] Queues { get; set; } = new[] { "default" };

    /// <summary>
    /// Enable Hangfire dashboard.
    /// </summary>
    public bool DashboardEnabled { get; set; } = true;

    /// <summary>
    /// Dashboard URL path.
    /// </summary>
    public string DashboardPath { get; set; } = "/hangfire";

    /// <summary>
    /// Number of automatic retry attempts for failed jobs.
    /// </summary>
    public int RetryAttempts { get; set; } = 3;

    /// <summary>
    /// Number of days to keep job history.
    /// </summary>
    public int JobExpirationDays { get; set; } = 7;

    /// <summary>
    /// Redis-specific configuration.
    /// </summary>
    public RedisOptions Redis { get; set; } = new();

    public sealed class RedisOptions
    {
        /// <summary>
        /// Redis database number for Hangfire.
        /// </summary>
        public int Database { get; set; } = 1;

        /// <summary>
        /// Key prefix for all Hangfire keys in Redis.
        /// </summary>
        public string Prefix { get; set; } = "dailylife:hangfire:";
    }
}
```

#### SchedulerOptions

```csharp
/// <summary>
/// Configuration options for scheduler behavior.
/// </summary>
public sealed class SchedulerOptions
{
    public const string SectionName = "Scheduler";

    /// <summary>
    /// Interval in minutes for synchronizing user schedules.
    /// </summary>
    public int SyncIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Enable automatic schedule synchronization.
    /// </summary>
    public bool EnableScheduleSync { get; set; } = true;

    /// <summary>
    /// Default execution time if user preference not set (HH:mm format).
    /// </summary>
    public string DefaultExecutionTime { get; set; } = "05:00";

    /// <summary>
    /// Maximum number of concurrent job executions.
    /// </summary>
    public int MaxConcurrentJobs { get; set; } = 3;

    /// <summary>
    /// Job execution timeout in minutes.
    /// </summary>
    public int JobTimeoutMinutes { get; set; } = 15;
}
```

### Environment Variable Overrides

Support for containerized deployments:

```bash
# Connection Strings
ConnectionStrings__DefaultConnection="Host=postgres;Port=5432;Database=dailylifemanager;..."
ConnectionStrings__Redis="redis:6379"

# Hangfire
Hangfire__ServerName="Scheduler-Pod-1"
Hangfire__WorkerCount=10

# Scheduler
Scheduler__SyncIntervalMinutes=10
Scheduler__MaxConcurrentJobs=5

# Resilience
Resilience__RetryPolicy__MaxRetries=5
```

---

## Error Handling & Resilience

### Retry Strategy

Hangfire automatic retries + Polly for orchestrator calls:

#### 1. Hangfire-Level Retries

```csharp
[AutomaticRetry(Attempts = 3, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
public async Task ExecuteAsync(Guid userId, PerformContext context, CancellationToken cancellationToken)
{
    // Job implementation
}
```

**Retry Behavior**:
- **Attempts**: 3 (configurable via HangfireOptions.RetryAttempts)
- **Backoff**: Exponential (Hangfire default: 15s, 30s, 60s, etc.)
- **On Exceeded**: Delete job from queue
- **Scope**: Handles transient infrastructure failures (network, database timeouts)

#### 2. Polly Retry Policy

Applied to DailyTodoOrchestrator calls:

```csharp
/// <summary>
/// Retry policy for orchestrator execution.
/// </summary>
private static readonly AsyncRetryPolicy _retryPolicy = Policy
    .Handle<HttpRequestException>()
    .Or<TaskCanceledException>()
    .Or<TimeoutException>()
    .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
        onRetry: (exception, timeSpan, retryCount, context) =>
        {
            // Log retry attempts
        }
    );
```

**Retry Behavior**:
- **Exceptions**: HTTP errors, timeouts, cancellations
- **Backoff**: Exponential (2s, 4s, 8s)
- **Scope**: Handles API call failures (Gmail, Calendar, Todoist)

### Circuit Breaker Pattern

Protect against cascading failures:

```csharp
/// <summary>
/// Circuit breaker for external service calls.
/// </summary>
private static readonly AsyncCircuitBreakerPolicy _circuitBreaker = Policy
    .Handle<HttpRequestException>()
    .Or<TimeoutException>()
    .CircuitBreakerAsync(
        exceptionsAllowedBeforeBreaking: 5,
        durationOfBreak: TimeSpan.FromSeconds(30),
        onBreak: (exception, duration) =>
        {
            // Log circuit opened
        },
        onReset: () =>
        {
            // Log circuit closed
        }
    );
```

**Circuit Breaker Behavior**:
- **Failure Threshold**: 5 consecutive failures
- **Break Duration**: 30 seconds
- **Recovery**: Automatic reset after break duration
- **Scope**: Applied per external service (Gmail, Calendar, Todoist)

### Timeout Policy

Prevent indefinite hangs:

```csharp
/// <summary>
/// Timeout policy for job execution.
/// </summary>
private static readonly AsyncTimeoutPolicy _timeoutPolicy = Policy
    .TimeoutAsync(
        timeout: TimeSpan.FromMinutes(15),
        timeoutStrategy: TimeoutStrategy.Pessimistic,
        onTimeoutAsync: async (context, timeSpan, task) =>
        {
            // Log timeout
        }
    );
```

**Timeout Behavior**:
- **Timeout**: 15 minutes (configurable)
- **Strategy**: Pessimistic (hard cancellation)
- **Scope**: Entire job execution

### Combined Resilience Policy

Wrap all policies together:

```csharp
/// <summary>
/// Combined resilience policy.
/// </summary>
private static readonly IAsyncPolicy _resiliencePolicy = Policy.WrapAsync(
    _timeoutPolicy,
    _circuitBreaker,
    _retryPolicy
);

// Usage in job
var result = await _resiliencePolicy.ExecuteAsync(async () =>
{
    return await _orchestrator.GenerateDailyTodoListAsync(userId, cancellationToken);
});
```

### Error Handling Flow

```mermaid
flowchart TD
    Start[Job Triggered] --> Execute[Execute Job]
    Execute --> Try{Try Execute}

    Try -->|Success| UpdateSuccess[Update ExecutionHistory: Success]
    Try -->|Exception| CheckRetry{Retry Available?}

    CheckRetry -->|Yes| Backoff[Exponential Backoff]
    Backoff --> Execute

    CheckRetry -->|No| CheckCircuit{Circuit Open?}
    CheckCircuit -->|Yes| LogCircuit[Log Circuit Breaker Active]
    CheckCircuit -->|No| UpdateFailed[Update ExecutionHistory: Failed]

    LogCircuit --> UpdateFailed
    UpdateFailed --> NotifyAdmin[Notify Admin/Alerting]

    UpdateSuccess --> End[Job Complete]
    NotifyAdmin --> End
```

### ExecutionHistory Error Tracking

```csharp
/// <summary>
/// Records execution failure in database.
/// </summary>
private async Task RecordExecutionFailureAsync(Guid executionId, Exception exception)
{
    var errorDetails = new
    {
        Message = exception.Message,
        Type = exception.GetType().Name,
        StackTrace = exception.StackTrace,
        InnerException = exception.InnerException?.Message,
        Timestamp = DateTime.UtcNow
    };

    await _executionHistoryService.UpdateExecutionFailureAsync(
        executionId,
        errorDetails
    );
}
```

---

## Monitoring & Observability

### Logging Strategy

#### 1. Structured Logging with Serilog

**Log Enrichers**:
- Machine name
- Thread ID
- Environment (Development/Staging/Production)
- Application version
- Execution context (user ID, job ID, execution ID)

**Log Sinks**:
- Console (development)
- File (rolling, JSON format)
- Seq (optional, for centralized logging)
- Application Insights (optional, for cloud deployments)

**Log Levels**:
- **Trace**: Detailed execution flow (disabled in production)
- **Debug**: Development diagnostics
- **Information**: Job lifecycle events (started, completed, task counts)
- **Warning**: Retries, degraded performance, missing preferences
- **Error**: Job failures, unhandled exceptions
- **Critical**: System-level failures (Redis down, database unavailable)

#### 2. Key Log Events

```csharp
// Job started
_logger.LogInformation(
    "Daily todo job started for user {UserId} (JobId: {JobId}, ExecutionId: {ExecutionId})",
    userId, jobId, executionId
);

// Job completed
_logger.LogInformation(
    "Daily todo job completed for user {UserId}. Created {TaskCount} tasks in {DurationMs}ms",
    userId, result.CreatedTasks.Count, result.DurationMs
);

// Job failed
_logger.LogError(
    exception,
    "Daily todo job failed for user {UserId} after {RetryCount} retries",
    userId, retryCount
);

// Circuit breaker opened
_logger.LogWarning(
    "Circuit breaker opened for service {ServiceName} after {FailureCount} failures",
    serviceName, failureCount
);
```

### Metrics & Instrumentation

#### 1. Prometheus Metrics

**Custom Metrics**:

```csharp
/// <summary>
/// Metrics for daily todo job execution.
/// </summary>
public sealed class DailyTodoMetrics
{
    // Counter: Total jobs executed
    private static readonly Counter JobsExecuted = Metrics.CreateCounter(
        "dailytodo_jobs_executed_total",
        "Total number of daily todo jobs executed",
        new CounterConfiguration
        {
            LabelNames = new[] { "status", "user_id" }
        }
    );

    // Histogram: Job execution duration
    private static readonly Histogram JobDuration = Metrics.CreateHistogram(
        "dailytodo_job_duration_seconds",
        "Duration of daily todo job execution",
        new HistogramConfiguration
        {
            LabelNames = new[] { "user_id" },
            Buckets = Histogram.ExponentialBuckets(1, 2, 10) // 1s, 2s, 4s, ..., 512s
        }
    );

    // Gauge: Tasks created per execution
    private static readonly Gauge TasksCreated = Metrics.CreateGauge(
        "dailytodo_tasks_created",
        "Number of tasks created in last execution",
        new GaugeConfiguration
        {
            LabelNames = new[] { "user_id", "priority" }
        }
    );

    // Counter: Job failures
    private static readonly Counter JobFailures = Metrics.CreateCounter(
        "dailytodo_job_failures_total",
        "Total number of failed daily todo jobs",
        new CounterConfiguration
        {
            LabelNames = new[] { "user_id", "error_type" }
        }
    );

    // Gauge: Active recurring jobs
    private static readonly Gauge ActiveJobs = Metrics.CreateGauge(
        "dailytodo_active_jobs",
        "Number of active recurring jobs"
    );
}
```

**Usage in Job**:

```csharp
public async Task ExecuteAsync(Guid userId, PerformContext context, CancellationToken cancellationToken)
{
    using var timer = JobDuration.WithLabels(userId.ToString()).NewTimer();

    try
    {
        var result = await _orchestrator.GenerateDailyTodoListAsync(userId, cancellationToken);

        JobsExecuted.WithLabels("success", userId.ToString()).Inc();

        TasksCreated
            .WithLabels(userId.ToString(), "critical")
            .Set(result.CreatedTasks.Count(t => t.Priority == 4));

        return result;
    }
    catch (Exception ex)
    {
        JobsExecuted.WithLabels("failed", userId.ToString()).Inc();
        JobFailures.WithLabels(userId.ToString(), ex.GetType().Name).Inc();
        throw;
    }
}
```

#### 2. Hangfire Built-in Metrics

Hangfire dashboard provides:
- Jobs processed per second
- Jobs succeeded/failed ratio
- Queue lengths
- Server status and worker count
- Retry attempts
- Job processing time

### Distributed Tracing

#### OpenTelemetry Integration

```csharp
// Add OpenTelemetry tracing in Program.cs
builder.Services.AddOpenTelemetry()
    .WithTracing(tracerProviderBuilder =>
    {
        tracerProviderBuilder
            .AddSource("DailyLifeManager.Scheduler")
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddEntityFrameworkCoreInstrumentation()
            .AddRedisInstrumentation()
            .AddConsoleExporter();
    });
```

**Trace Spans**:
- `daily-todo-job-execution`: Root span for job execution
- `orchestrator-generate-todo`: DailyTodoOrchestrator execution
- `gmail-fetch`: Gmail API call
- `calendar-fetch`: Google Calendar API call
- `todoist-create-task`: Task creation in Todoist
- `database-query`: ExecutionHistory persistence

### Health Checks

#### 1. Health Check Endpoints

```csharp
/// <summary>
/// Health check service for scheduler components.
/// </summary>
public sealed class SchedulerHealthCheck : IHealthCheck
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IDbContextFactory<ApplicationDbContext> _dbContextFactory;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Check Redis connectivity
            var redisDb = _redis.GetDatabase();
            await redisDb.PingAsync();

            // Check database connectivity
            await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            await dbContext.Database.CanConnectAsync(cancellationToken);

            // Check Hangfire server status
            var monitoringApi = JobStorage.Current.GetMonitoringApi();
            var servers = monitoringApi.Servers();

            if (!servers.Any())
            {
                return HealthCheckResult.Degraded("No Hangfire servers running");
            }

            return HealthCheckResult.Healthy("All scheduler components operational");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Scheduler health check failed", ex);
        }
    }
}
```

**Health Check Endpoint**: `/health`

**Response Format**:
```json
{
  "status": "Healthy",
  "results": {
    "scheduler": {
      "status": "Healthy",
      "description": "All scheduler components operational",
      "duration": "00:00:00.045"
    },
    "redis": {
      "status": "Healthy",
      "description": "Redis connection active",
      "duration": "00:00:00.012"
    },
    "database": {
      "status": "Healthy",
      "description": "Database connection active",
      "duration": "00:00:00.023"
    }
  },
  "totalDuration": "00:00:00.080"
}
```

### Alerting Strategy

#### Alert Conditions

| Alert | Condition | Severity | Action |
|-------|-----------|----------|--------|
| Job Failure Rate High | >10% failures in 1 hour | Warning | Investigate logs |
| Job Failure Rate Critical | >25% failures in 1 hour | Critical | Page on-call |
| Redis Connection Lost | Redis unreachable for >1 minute | Critical | Page on-call |
| Database Connection Lost | PostgreSQL unreachable for >1 minute | Critical | Page on-call |
| Job Execution Timeout | Job exceeds 15 minutes | Warning | Review orchestrator |
| Circuit Breaker Open | External service circuit open | Warning | Check external service |
| No Jobs Scheduled | Zero active recurring jobs | Warning | Check schedule sync |
| Worker Count Zero | No Hangfire workers running | Critical | Restart scheduler |

#### Alert Channels

- **Slack**: Real-time notifications to #daily-life-alerts channel
- **Email**: Digest of warnings sent daily
- **PagerDuty**: Critical alerts trigger on-call escalation
- **Hangfire Dashboard**: Visual alerts in web UI

---

## Scalability Considerations

### Horizontal Scaling Strategy

Hangfire supports distributed processing with Redis storage:

#### 1. Multiple Scheduler Instances

```yaml
# Kubernetes deployment example
apiVersion: apps/v1
kind: Deployment
metadata:
  name: dailylife-scheduler
spec:
  replicas: 3  # Multiple scheduler instances
  selector:
    matchLabels:
      app: dailylife-scheduler
  template:
    metadata:
      labels:
        app: dailylife-scheduler
    spec:
      containers:
      - name: scheduler
        image: dailylife/scheduler:latest
        env:
        - name: Hangfire__ServerName
          valueFrom:
            fieldRef:
              fieldPath: metadata.name
        - name: Hangfire__WorkerCount
          value: "5"
```

**Distributed Processing**:
- Each instance runs Hangfire server with 5 workers
- Redis-based distributed locks prevent duplicate job execution
- Jobs distributed across all available workers
- Automatic failover if instance crashes

#### 2. Worker Scaling

**Vertical Scaling** (Single Instance):
- Increase `Hangfire.WorkerCount` to process more jobs concurrently
- Default: 5 workers per instance
- Recommended: Number of CPU cores × 2

**Horizontal Scaling** (Multiple Instances):
- Deploy multiple scheduler instances
- Total workers = Instances × WorkerCount
- Example: 3 instances × 5 workers = 15 concurrent jobs

#### 3. Queue Prioritization

```csharp
// Critical users (e.g., premium tier) use "critical" queue
RecurringJob.AddOrUpdate<IDailyTodoJob>(
    recurringJobId: $"daily-todo-{userId}",
    methodCall: job => job.ExecuteAsync(userId, null!, CancellationToken.None),
    cronExpression: cronExpression,
    options: new RecurringJobOptions
    {
        TimeZone = timeZone,
        QueueName = "critical"  // Process before "default" queue
    }
);

// Configure server to prioritize queues
services.AddHangfireServer(options =>
{
    options.Queues = new[] { "critical", "default", "low" };
});
```

### Performance Optimization

#### 1. Database Connection Pooling

```csharp
// Configure EF Core connection pooling
services.AddDbContextFactory<ApplicationDbContext>(options =>
{
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.MaxBatchSize(100);
        npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
    });
}, poolSize: 128);  // Connection pool size
```

#### 2. Redis Optimization

```csharp
// Configure Redis with connection pooling
var redisOptions = ConfigurationOptions.Parse(configuration["ConnectionStrings:Redis"]);
redisOptions.AbortOnConnectFail = false;
redisOptions.ConnectRetry = 3;
redisOptions.ConnectTimeout = 5000;
redisOptions.SyncTimeout = 5000;
redisOptions.KeepAlive = 60;

var redis = ConnectionMultiplexer.Connect(redisOptions);
services.AddSingleton<IConnectionMultiplexer>(redis);
```

#### 3. Batch Schedule Updates

```csharp
/// <summary>
/// Efficiently sync all user schedules in batches.
/// </summary>
public async Task SynchronizeAllSchedulesAsync(CancellationToken cancellationToken)
{
    const int batchSize = 100;

    await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

    var totalUsers = await dbContext.UserPreferences
        .Where(u => u.IsActive)
        .CountAsync(cancellationToken);

    for (int skip = 0; skip < totalUsers; skip += batchSize)
    {
        var users = await dbContext.UserPreferences
            .Where(u => u.IsActive)
            .OrderBy(u => u.UserId)
            .Skip(skip)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var user in users)
        {
            await UpdateUserScheduleAsync(user.UserId, cancellationToken);
        }
    }
}
```

### Load Capacity Estimates

| Users | Jobs/Day | Concurrent Workers | Peak Throughput (jobs/min) | Estimated Instances |
|-------|----------|-------------------|----------------------------|---------------------|
| 1,000 | 1,000 | 5 | 5 | 1 |
| 10,000 | 10,000 | 15 (3×5) | 15 | 3 |
| 100,000 | 100,000 | 50 (10×5) | 50 | 10 |
| 1,000,000 | 1,000,000 | 150 (30×5) | 150 | 30 |

**Assumptions**:
- Average job duration: 30 seconds
- Peak execution window: 1 hour (if many users schedule at same time)
- Workers process ~2 jobs/minute each

---

## Security Considerations

### Job Data Protection

#### 1. Sensitive Data Handling

```csharp
/// <summary>
/// Job execution context without sensitive data.
/// </summary>
public sealed class JobExecutionContext
{
    public Guid UserId { get; init; }
    public Guid ExecutionId { get; init; }
    public string JobId { get; init; } = string.Empty;

    // DO NOT include:
    // - OAuth tokens
    // - API keys
    // - Email content
    // - Calendar event details
}
```

**Principles**:
- Jobs receive only user ID, not credentials
- Credentials fetched from secure storage during execution
- No sensitive data stored in Hangfire job arguments
- Execution results sanitized before persistence

#### 2. Redis Security

```csharp
// Redis connection with password (production)
var redisConfiguration = "redis:6379,password=<secure-password>,ssl=true,abortConnect=false";
var redis = ConnectionMultiplexer.Connect(redisConfiguration);
```

**Recommendations**:
- Enable Redis authentication (`requirepass`)
- Use TLS/SSL for Redis connections in production
- Isolate Hangfire database (e.g., DB 1) from application cache (DB 0)
- Network isolation: Redis accessible only from scheduler instances

#### 3. Hangfire Dashboard Security

```csharp
// Secure dashboard with authorization
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[]
    {
        new HangfireDashboardAuthorizationFilter()
    },
    DashboardTitle = "Daily Life Manager - Scheduler",
    StatsPollingInterval = 5000  // 5 seconds
});

/// <summary>
/// Custom authorization filter for Hangfire dashboard.
/// </summary>
public sealed class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        // Production: Integrate with authentication system
        // Development: Allow localhost only
        var httpContext = context.GetHttpContext();

        if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development")
        {
            return httpContext.Request.Host.Host == "localhost";
        }

        // Production: Check authentication token/cookie
        return httpContext.User?.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("Admin");
    }
}
```

**Dashboard Access Control**:
- Development: Localhost only
- Production: Require authentication + Admin role
- Consider IP whitelisting for additional security
- Use HTTPS in production

#### 4. Secret Management

```csharp
// Load secrets from secure storage (Azure Key Vault, AWS Secrets Manager)
builder.Configuration.AddAzureKeyVault(
    new Uri($"https://{keyVaultName}.vault.azure.net/"),
    new DefaultAzureCredential()
);

// Access secrets in configuration
var redisPassword = configuration["Redis:Password"];
var databasePassword = configuration["Database:Password"];
```

**Best Practices**:
- Never commit secrets to version control
- Use environment variables for local development
- Use managed secret services in production (Key Vault, Secrets Manager)
- Rotate credentials regularly
- Audit secret access

### Network Security

#### 1. Service-to-Service Communication

```
┌─────────────────┐         ┌──────────────┐         ┌─────────────┐
│   Scheduler     │────────▶│    Redis     │────────▶│  PostgreSQL │
│   (Private)     │  TLS    │  (Private)   │  TLS    │  (Private)  │
└─────────────────┘         └──────────────┘         └─────────────┘
         │
         │ HTTPS
         ▼
   ┌─────────────┐
   │ Hangfire    │
   │ Dashboard   │
   │ (Protected) │
   └─────────────┘
```

**Recommendations**:
- Deploy scheduler in private subnet/network
- Redis and PostgreSQL in private network only
- Dashboard accessible via VPN or bastion host
- Use TLS for all network communication

#### 2. Least Privilege Principle

```sql
-- Database user for scheduler (read/write ExecutionHistory only)
CREATE USER scheduler_app WITH PASSWORD 'secure_password';
GRANT SELECT, INSERT, UPDATE ON execution_history TO scheduler_app;
GRANT SELECT ON user_preferences TO scheduler_app;
GRANT SELECT, INSERT, UPDATE ON plugin_execution_logs TO scheduler_app;
GRANT SELECT, INSERT, UPDATE ON generated_tasks TO scheduler_app;
```

**Principles**:
- Scheduler has minimal required permissions
- No DROP/TRUNCATE/DELETE on core tables
- Read-only access to user_preferences
- Audit database access logs

---

## Implementation Roadmap

### Phase 1: Foundation (Week 1)

**Goal**: Basic Hangfire integration and single-user scheduling

#### Tasks

1. **NuGet Package Installation**
   - Add Hangfire.Core, Hangfire.AspNetCore
   - Add Hangfire.Redis.StackExchange
   - Add Polly, Serilog packages

2. **Configuration Setup**
   - Create HangfireOptions and SchedulerOptions models
   - Configure appsettings.json with all required sections
   - Set up connection strings for Redis and PostgreSQL

3. **Hangfire Server Setup**
   - Create HangfireHostedService for server lifecycle
   - Configure Redis storage with prefix and database isolation
   - Register Hangfire services in DI container
   - Enable Hangfire dashboard with basic auth

4. **Basic Job Implementation**
   - Implement DailyTodoJob with ExecuteAsync method
   - Integrate with DailyTodoOrchestrator
   - Add basic error handling and logging

5. **Testing**
   - Manual testing with a single recurring job
   - Verify Redis job storage
   - Validate dashboard access

**Deliverables**:
- Functional Hangfire server running in Scheduler project
- Single test job executing successfully
- Hangfire dashboard accessible

---

### Phase 2: User Schedule Management (Week 2)

**Goal**: Per-user scheduling based on preferences

#### Tasks

1. **UserScheduleManager Implementation**
   - Implement SynchronizeAllSchedulesAsync logic
   - Implement UpdateUserScheduleAsync for individual users
   - Create cron expression generator from time preferences
   - Handle timezone conversions

2. **ScheduleSyncService Implementation**
   - Create background service for periodic sync
   - Configure sync interval (default: 5 minutes)
   - Add error handling for sync failures

3. **User Preference Integration**
   - Query UserPreference.NotificationPreferences JSONB field
   - Parse DailySummary settings (enabled, time)
   - Apply user timezone to recurring jobs

4. **Testing**
   - Create multiple test users with different schedules
   - Verify cron expression generation
   - Validate timezone handling
   - Test schedule updates when preferences change

**Deliverables**:
- User-specific schedules created automatically
- Schedule synchronization running periodically
- Users execute at configured times

---

### Phase 3: Execution Tracking (Week 3)

**Goal**: Comprehensive execution history and monitoring

#### Tasks

1. **ExecutionHistoryService Implementation**
   - Implement CreateExecutionRecordAsync
   - Implement UpdateExecutionSuccessAsync
   - Implement UpdateExecutionFailureAsync
   - Map DailyTodoResult to ExecutionHistory entity

2. **Job Execution Integration**
   - Create ExecutionHistory record before job execution
   - Update with success/failure results
   - Track task counts and metadata
   - Store errors in JSONB field

3. **Hangfire Filters**
   - Implement LoggingFilter for structured logs
   - Implement ExecutionHistoryFilter for automatic tracking
   - Implement ErrorHandlingFilter for global exception handling

4. **Testing**
   - Verify ExecutionHistory records created correctly
   - Test success and failure scenarios
   - Validate error tracking in database

**Deliverables**:
- Complete execution history in database
- Automatic tracking for all job executions
- Error details persisted for troubleshooting

---

### Phase 4: Resilience & Error Handling (Week 4)

**Goal**: Production-grade error handling and resilience

#### Tasks

1. **Polly Policy Configuration**
   - Implement retry policy for transient failures
   - Implement circuit breaker for external services
   - Implement timeout policy for long-running operations
   - Combine policies into resilience pipeline

2. **Hangfire Retry Configuration**
   - Configure automatic retry attempts
   - Set up exponential backoff
   - Define retry limits

3. **Error Scenarios Testing**
   - Simulate network failures
   - Simulate API rate limits
   - Simulate database unavailability
   - Validate retry and circuit breaker behavior

4. **Graceful Degradation**
   - Handle missing user preferences
   - Handle partial failures (some tasks created, others failed)
   - Ensure jobs complete even with non-critical errors

**Deliverables**:
- Resilient job execution with retries
- Circuit breaker protecting external services
- Graceful handling of failure scenarios

---

### Phase 5: Monitoring & Observability (Week 5)

**Goal**: Production-ready monitoring and alerting

#### Tasks

1. **Structured Logging**
   - Configure Serilog with enrichers
   - Set up file and console sinks
   - Add correlation IDs to all log events
   - Implement log levels appropriately

2. **Metrics Implementation**
   - Implement Prometheus metrics (counters, histograms, gauges)
   - Expose metrics endpoint
   - Create Grafana dashboards

3. **Health Checks**
   - Implement SchedulerHealthCheck
   - Add Redis health check
   - Add database health check
   - Expose /health endpoint

4. **Distributed Tracing**
   - Configure OpenTelemetry
   - Add trace spans for job execution
   - Integrate with Jaeger or Application Insights

5. **Alerting Setup**
   - Define alert conditions
   - Configure Prometheus Alertmanager
   - Integrate with Slack/Email/PagerDuty

**Deliverables**:
- Comprehensive logging for all operations
- Metrics exposed and visualized in Grafana
- Health checks for operational monitoring
- Alerts configured for critical failures

---

### Phase 6: Production Hardening (Week 6)

**Goal**: Security, scalability, and deployment readiness

#### Tasks

1. **Security Hardening**
   - Secure Hangfire dashboard with authentication
   - Enable Redis authentication and TLS
   - Implement secret management (Key Vault/Secrets Manager)
   - Apply least privilege database permissions

2. **Performance Optimization**
   - Tune connection pool sizes
   - Optimize batch operations
   - Configure worker counts for expected load
   - Load testing with production-like data

3. **Deployment Configuration**
   - Create Docker image for Scheduler
   - Update docker-compose.yml with scheduler service
   - Create Kubernetes deployment manifests (optional)
   - Configure environment variables for different environments

4. **Documentation**
   - Operational runbook
   - Troubleshooting guide
   - Deployment guide
   - Configuration reference

5. **Final Testing**
   - End-to-end testing with multiple users
   - Failover testing (Redis/database restarts)
   - Load testing (simulate 10,000 users)
   - Security testing (penetration testing)

**Deliverables**:
- Production-ready scheduler service
- Secure configuration for all environments
- Complete operational documentation
- Successful load and failover testing

---

## Appendices

### Appendix A: Sample Job Execution Flow

```mermaid
sequenceDiagram
    participant HC as Hangfire Cron
    participant HS as Hangfire Server
    participant JE as DailyTodoJob
    participant EH as ExecutionHistoryService
    participant ORC as DailyTodoOrchestrator
    participant DB as PostgreSQL
    participant Redis as Redis

    Note over HC,Redis: Daily execution at user-configured time

    HC->>HS: Trigger recurring job (user-123)
    HS->>Redis: Acquire distributed lock
    Redis-->>HS: Lock acquired

    HS->>JE: ExecuteAsync(userId, context, ct)
    JE->>EH: CreateExecutionRecordAsync(userId, jobId)
    EH->>DB: INSERT INTO execution_history (status=InProgress)
    DB-->>EH: execution_id

    JE->>ORC: GenerateDailyTodoListAsync(userId, ct)

    Note over ORC: Fetch Gmail, Calendar, Generate Tasks

    alt Success
        ORC-->>JE: DailyTodoResult (Success=true, TaskCount=5)
        JE->>EH: UpdateExecutionSuccessAsync(executionId, result)
        EH->>DB: UPDATE execution_history (status=Success, tasks=5)
        JE-->>HS: Job completed
    else Failure
        ORC-->>JE: DailyTodoResult (Success=false, Error)
        JE->>EH: UpdateExecutionFailureAsync(executionId, error)
        EH->>DB: UPDATE execution_history (status=Failed, errors=[...])
        JE-->>HS: Job failed
        HS->>HS: Schedule retry (if attempts remaining)
    end

    HS->>Redis: Release distributed lock
    Redis-->>HS: Lock released
```

### Appendix B: Redis Key Structure

Hangfire uses the following Redis key patterns:

```
dailylife:hangfire:servers:{serverId}
dailylife:hangfire:queues:{queueName}
dailylife:hangfire:recurring-jobs
dailylife:hangfire:job:{jobId}
dailylife:hangfire:job:{jobId}:state
dailylife:hangfire:set:succeeded
dailylife:hangfire:set:failed
dailylife:hangfire:set:retries
```

**Key Prefixes**:
- `dailylife:hangfire:` - All Hangfire keys isolated with prefix
- Database 1 used for Hangfire (Database 0 for application cache)

**Key Expiration**:
- Succeeded jobs: 24 hours (configurable)
- Failed jobs: 7 days (configurable)
- Job locks: Auto-released on timeout

### Appendix C: Database Schema Updates

#### ExecutionHistory Entity Mapping

```csharp
/// <summary>
/// Maps DailyTodoResult to ExecutionHistory entity.
/// </summary>
private ExecutionHistory MapToExecutionHistory(Guid executionId, DailyTodoResult result)
{
    return new ExecutionHistory
    {
        ExecutionId = executionId,
        UserId = result.UserId,
        ExecutionTimestamp = result.ExecutedAt,
        Status = result.Success ? ExecutionStatus.Success : ExecutionStatus.Failed,
        DurationMs = result.DurationMs,
        TotalTasksGenerated = result.CreatedTasks.Count,
        ImportantTasksCount = result.CreatedTasks.Count(t => t.Priority == 3),
        CriticalTasksCount = result.CreatedTasks.Count(t => t.Priority == 4),
        ErrorsEncountered = result.Success
            ? JsonDocument.Parse("[]")
            : JsonDocument.Parse(JsonSerializer.Serialize(new[] { result.ErrorMessage })),
        ErrorCount = result.Success ? 0 : 1,
        AgentReasoningSummary = result.AnalysisSummary,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };
}
```

#### UserPreference.NotificationPreferences Schema

```json
{
  "email": {
    "enabled": true,
    "frequency": "daily"
  },
  "push": {
    "enabled": false
  },
  "summary": {
    "enabled": true,
    "time": "05:00"  // HH:mm format in user's timezone
  }
}
```

**Schedule Extraction Logic**:

```csharp
private (bool enabled, string time) ExtractScheduleFromPreferences(JsonDocument notificationPrefs)
{
    if (!notificationPrefs.RootElement.TryGetProperty("summary", out var summaryElement))
        return (false, "05:00");  // Default

    var enabled = summaryElement.TryGetProperty("enabled", out var enabledProp)
        && enabledProp.GetBoolean();

    var time = summaryElement.TryGetProperty("time", out var timeProp)
        ? timeProp.GetString() ?? "05:00"
        : "05:00";

    return (enabled, time);
}
```

### Appendix D: Deployment Checklist

#### Pre-Deployment

- [ ] All NuGet packages installed and referenced
- [ ] Configuration files updated (appsettings.json, appsettings.Production.json)
- [ ] Environment variables configured in deployment environment
- [ ] Secrets stored in secure vault (Key Vault, Secrets Manager)
- [ ] Database migrations applied (if any schema changes)
- [ ] Redis authentication enabled
- [ ] Hangfire dashboard authentication configured

#### Deployment

- [ ] Build Docker image for Scheduler
- [ ] Push image to container registry
- [ ] Update docker-compose.yml or Kubernetes manifests
- [ ] Deploy scheduler service
- [ ] Verify Hangfire server starts successfully
- [ ] Verify Redis connection established
- [ ] Verify database connection established
- [ ] Check health endpoint (/health) returns Healthy

#### Post-Deployment

- [ ] Verify recurring jobs created for active users
- [ ] Monitor logs for errors
- [ ] Check Hangfire dashboard for job status
- [ ] Verify ExecutionHistory records created
- [ ] Monitor metrics in Grafana
- [ ] Test manual job trigger for a test user
- [ ] Verify alerts are being sent to configured channels
- [ ] Document any deployment-specific configurations

#### Rollback Plan

- [ ] Keep previous Docker image version tagged
- [ ] Document rollback procedure
- [ ] Test rollback in staging environment
- [ ] Monitor for issues requiring rollback (e.g., >25% failure rate)

### Appendix E: Troubleshooting Guide

#### Common Issues

**Issue**: Jobs not executing

- **Symptoms**: Hangfire dashboard shows recurring jobs but no executions
- **Diagnosis**:
  - Check Hangfire server status in dashboard
  - Verify worker count > 0
  - Check Redis connectivity
  - Review logs for connection errors
- **Resolution**:
  - Restart Hangfire server
  - Verify Redis is accessible
  - Check firewall rules

**Issue**: High job failure rate

- **Symptoms**: Many jobs showing "Failed" status
- **Diagnosis**:
  - Check ExecutionHistory table for error details
  - Review logs for exception stack traces
  - Check external service availability (Gmail, Calendar, Todoist)
- **Resolution**:
  - If external service issue: Wait for service recovery (circuit breaker will handle)
  - If code issue: Deploy hotfix
  - If configuration issue: Update settings and restart

**Issue**: Redis connection failures

- **Symptoms**: Logs show "Redis connection timeout" or "Unable to connect to Redis"
- **Diagnosis**:
  - Verify Redis container/service is running
  - Check network connectivity
  - Verify connection string and credentials
- **Resolution**:
  - Restart Redis service
  - Verify Redis is listening on expected port
  - Check Redis authentication settings

**Issue**: Database connection pool exhausted

- **Symptoms**: "Timeout waiting for connection from pool"
- **Diagnosis**:
  - Check connection pool size in configuration
  - Review number of concurrent jobs
  - Check for connection leaks in code
- **Resolution**:
  - Increase connection pool size
  - Reduce concurrent worker count
  - Ensure proper disposal of DbContext instances

**Issue**: Jobs taking too long

- **Symptoms**: Jobs exceeding timeout (15 minutes)
- **Diagnosis**:
  - Check DailyTodoOrchestrator logs for slow operations
  - Review external API response times
  - Check for large data volumes (many emails/events)
- **Resolution**:
  - Optimize API calls (pagination, filtering)
  - Increase timeout if justified
  - Investigate performance bottlenecks in orchestrator

### Appendix F: Configuration Reference

#### Complete appsettings.json

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.Hosting.Lifetime": "Information",
      "Microsoft.EntityFrameworkCore": "Warning",
      "Hangfire": "Information",
      "System.Net.Http.HttpClient": "Warning"
    }
  },

  "AllowedHosts": "*",

  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=dailylifemanager;Username=dailylifemanager;Password=dev_password_change_in_production",
    "Redis": "localhost:6379"
  },

  "Hangfire": {
    "ServerName": "DailyLifeManager.Scheduler",
    "WorkerCount": 5,
    "Queues": ["default", "critical", "low"],
    "DashboardEnabled": true,
    "DashboardPath": "/hangfire",
    "RetryAttempts": 3,
    "JobExpirationDays": 7,
    "Redis": {
      "Database": 1,
      "Prefix": "dailylife:hangfire:"
    }
  },

  "Scheduler": {
    "SyncIntervalMinutes": 5,
    "EnableScheduleSync": true,
    "DefaultExecutionTime": "05:00",
    "MaxConcurrentJobs": 3,
    "JobTimeoutMinutes": 15
  },

  "Resilience": {
    "RetryPolicy": {
      "MaxRetries": 3,
      "InitialDelaySeconds": 2,
      "BackoffMultiplier": 2.0
    },
    "CircuitBreaker": {
      "FailureThreshold": 5,
      "SamplingDurationSeconds": 60,
      "MinimumThroughput": 10,
      "BreakDurationSeconds": 30
    },
    "Timeout": {
      "JobExecutionTimeoutMinutes": 15,
      "OrchestratorTimeoutMinutes": 10
    }
  },

  "Metrics": {
    "Enabled": true,
    "PrometheusPort": 9090,
    "ExportIntervalSeconds": 10
  },

  "HealthChecks": {
    "Enabled": true,
    "Port": 8080,
    "Path": "/health"
  },

  "Serilog": {
    "Using": ["Serilog.Sinks.Console", "Serilog.Sinks.File"],
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "System": "Warning",
        "Hangfire": "Information"
      }
    },
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
        }
      },
      {
        "Name": "File",
        "Args": {
          "path": "logs/scheduler-.log",
          "rollingInterval": "Day",
          "rollOnFileSizeLimit": true,
          "fileSizeLimitBytes": 10485760,
          "retainedFileCountLimit": 7,
          "outputTemplate": "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
        }
      }
    ],
    "Enrich": ["FromLogContext", "WithMachineName", "WithThreadId"]
  }
}
```

---

## Conclusion

This architecture provides a robust, scalable, and maintainable solution for scheduling daily todo generation in the Daily Life Manager system. Key strengths:

1. **Reliability**: Comprehensive error handling, retries, and circuit breakers
2. **Scalability**: Horizontal scaling with Redis-backed distributed job processing
3. **Observability**: Rich logging, metrics, tracing, and health checks
4. **Flexibility**: Per-user schedules with timezone support
5. **Maintainability**: Clean architecture with clear separation of concerns

The implementation roadmap provides a structured approach to building this system incrementally over 6 weeks, with each phase delivering tangible value.

---

**Document Status**: Ready for Implementation
**Next Steps**: Begin Phase 1 implementation with C# Pro agent
**Questions**: Contact backend system architect for clarifications
