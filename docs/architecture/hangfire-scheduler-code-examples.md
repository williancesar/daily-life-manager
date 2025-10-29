# Hangfire Scheduler - Code Examples & Snippets

**Project**: Daily Life Manager
**Purpose**: Implementation reference with production-ready code examples

---

## Program.cs - Complete Setup

```csharp
using DailyLifeManager.Infrastructure;
using DailyLifeManager.Agent;
using DailyLifeManager.Scheduler.Configuration;
using DailyLifeManager.Scheduler.Services;
using DailyLifeManager.Scheduler.BackgroundServices;
using DailyLifeManager.Scheduler.Extensions;
using Hangfire;
using Hangfire.Redis.StackExchange;
using StackExchange.Redis;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .CreateLogger();

builder.Services.AddSerilog();

// Bind configuration options
builder.Services.Configure<HangfireOptions>(
    builder.Configuration.GetSection(HangfireOptions.SectionName));
builder.Services.Configure<SchedulerOptions>(
    builder.Configuration.GetSection(SchedulerOptions.SectionName));

// Add Redis connection
var redisConnectionString = builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException("Redis connection string not configured");

var redisConfiguration = ConfigurationOptions.Parse(redisConnectionString);
redisConfiguration.AbortOnConnectFail = false;
redisConfiguration.ConnectRetry = 3;
redisConfiguration.ConnectTimeout = 5000;

var redis = ConnectionMultiplexer.Connect(redisConfiguration);
builder.Services.AddSingleton<IConnectionMultiplexer>(redis);

// Add database context factory
var dbConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Database connection string not configured");

builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
{
    options.UseNpgsql(dbConnectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
    });
}, poolSize: 128);

// Add Infrastructure services (Agent, Orchestrator, etc.)
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAgent(builder.Configuration);

// Add Scheduler services
builder.Services.AddScoped<IDailyTodoJob, DailyTodoJob>();
builder.Services.AddScoped<IUserScheduleManager, UserScheduleManager>();
builder.Services.AddScoped<IExecutionHistoryService, ExecutionHistoryService>();

// Configure Hangfire
var hangfireOptions = builder.Configuration
    .GetSection(HangfireOptions.SectionName)
    .Get<HangfireOptions>() ?? new HangfireOptions();

builder.Services.AddHangfire(config =>
{
    config
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseRedisStorage(redis, new RedisStorageOptions
        {
            Database = hangfireOptions.Redis.Database,
            Prefix = hangfireOptions.Redis.Prefix,
            ExpiryCheckInterval = TimeSpan.FromHours(1),
            DeletedListSize = 1000,
            SucceededListSize = 1000
        });
});

builder.Services.AddHangfireServer(options =>
{
    options.ServerName = hangfireOptions.ServerName;
    options.WorkerCount = hangfireOptions.WorkerCount;
    options.Queues = hangfireOptions.Queues;
});

// Add background services
builder.Services.AddHostedService<HangfireHostedService>();
builder.Services.AddHostedService<ScheduleSyncService>();

// Add health checks
builder.Services.AddHealthChecks()
    .AddCheck<SchedulerHealthCheck>("scheduler")
    .AddRedis(redisConnectionString, name: "redis")
    .AddNpgSql(dbConnectionString, name: "database");

var host = builder.Build();

// Configure Hangfire dashboard (optional)
if (hangfireOptions.DashboardEnabled)
{
    var dashboardOptions = new DashboardOptions
    {
        Authorization = new[] { new HangfireDashboardAuthorizationFilter() },
        DashboardTitle = "Daily Life Manager - Scheduler",
        StatsPollingInterval = 5000
    };

    // Note: Dashboard requires ASP.NET Core pipeline
    // For Worker Service, consider adding minimal API support
}

await host.RunAsync();
```

---

## Configuration Models

### HangfireOptions.cs

```csharp
namespace DailyLifeManager.Scheduler.Configuration;

/// <summary>
/// Configuration options for Hangfire.
/// </summary>
public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    /// <summary>
    /// Hangfire server name for identification.
    /// </summary>
    public string ServerName { get; set; } = "DailyLifeManager.Scheduler";

    /// <summary>
    /// Number of concurrent worker threads.
    /// </summary>
    public int WorkerCount { get; set; } = 5;

    /// <summary>
    /// Queue names to process (in priority order).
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
    /// Number of automatic retry attempts.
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
        /// Key prefix for all Hangfire keys.
        /// </summary>
        public string Prefix { get; set; } = "dailylife:hangfire:";
    }
}
```

### SchedulerOptions.cs

```csharp
namespace DailyLifeManager.Scheduler.Configuration;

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
    /// Default execution time if user preference not set.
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

---

## Core Services Implementation

### DailyTodoJob.cs

```csharp
namespace DailyLifeManager.Scheduler.Services;

/// <summary>
/// Hangfire job that executes daily todo list generation.
/// </summary>
public interface IDailyTodoJob
{
    Task ExecuteAsync(Guid userId, PerformContext context, CancellationToken cancellationToken);
}

/// <summary>
/// Implementation of daily todo generation job.
/// </summary>
public sealed class DailyTodoJob : IDailyTodoJob
{
    private readonly ILogger<DailyTodoJob> _logger;
    private readonly DailyTodoOrchestrator _orchestrator;
    private readonly IExecutionHistoryService _executionHistoryService;

    public DailyTodoJob(
        ILogger<DailyTodoJob> logger,
        DailyTodoOrchestrator orchestrator,
        IExecutionHistoryService executionHistoryService)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _executionHistoryService = executionHistoryService ?? throw new ArgumentNullException(nameof(executionHistoryService));
    }

    [AutomaticRetry(Attempts = 3, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
    public async Task ExecuteAsync(
        Guid userId,
        PerformContext context,
        CancellationToken cancellationToken)
    {
        var jobId = context.BackgroundJob.Id;
        var startedAt = DateTime.UtcNow;

        _logger.LogInformation(
            "Daily todo job started for user {UserId} (JobId: {JobId})",
            userId, jobId);

        // Create execution history record
        var executionId = await _executionHistoryService.CreateExecutionRecordAsync(
            userId,
            jobId,
            cancellationToken);

        try
        {
            // Execute orchestrator with resilience policies
            var result = await ExecuteWithResilienceAsync(userId, cancellationToken);

            // Update execution history with success
            await _executionHistoryService.UpdateExecutionSuccessAsync(
                executionId,
                result,
                cancellationToken);

            _logger.LogInformation(
                "Daily todo job completed for user {UserId}. Created {TaskCount} tasks in {DurationMs}ms",
                userId, result.CreatedTasks.Count, result.DurationMs);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Daily todo job failed for user {UserId} (ExecutionId: {ExecutionId})",
                userId, executionId);

            // Update execution history with failure
            await _executionHistoryService.UpdateExecutionFailureAsync(
                executionId,
                ex.Message,
                cancellationToken);

            throw; // Re-throw for Hangfire retry mechanism
        }
    }

    /// <summary>
    /// Executes orchestrator with Polly resilience policies.
    /// </summary>
    private async Task<DailyTodoResult> ExecuteWithResilienceAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        // Timeout policy: 15 minutes
        var timeoutPolicy = Policy.TimeoutAsync(
            TimeSpan.FromMinutes(15),
            TimeoutStrategy.Pessimistic);

        // Circuit breaker: 5 failures -> 30 second break
        var circuitBreakerPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TimeoutException>()
            .CircuitBreakerAsync(
                exceptionsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (exception, duration) =>
                {
                    _logger.LogWarning(
                        "Circuit breaker opened for {Duration}s due to: {Exception}",
                        duration.TotalSeconds, exception.Message);
                },
                onReset: () =>
                {
                    _logger.LogInformation("Circuit breaker reset");
                });

        // Retry policy: 3 retries with exponential backoff
        var retryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .Or<TimeoutException>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (exception, timeSpan, retryCount, context) =>
                {
                    _logger.LogWarning(
                        "Retry {RetryCount}/3 after {Delay}s due to: {Exception}",
                        retryCount, timeSpan.TotalSeconds, exception.Message);
                });

        // Combine policies: timeout -> circuit breaker -> retry
        var resiliencePolicy = Policy.WrapAsync(timeoutPolicy, circuitBreakerPolicy, retryPolicy);

        // Execute with resilience
        return await resiliencePolicy.ExecuteAsync(async () =>
        {
            return await _orchestrator.GenerateDailyTodoListAsync(userId, cancellationToken);
        });
    }
}
```

### UserScheduleManager.cs

```csharp
namespace DailyLifeManager.Scheduler.Services;

/// <summary>
/// Manages user-specific job schedules.
/// </summary>
public interface IUserScheduleManager
{
    Task SynchronizeAllSchedulesAsync(CancellationToken cancellationToken = default);
    Task UpdateUserScheduleAsync(Guid userId, CancellationToken cancellationToken = default);
    Task RemoveUserScheduleAsync(Guid userId);
}

/// <summary>
/// Implementation of user schedule manager.
/// </summary>
public sealed class UserScheduleManager : IUserScheduleManager
{
    private readonly ILogger<UserScheduleManager> _logger;
    private readonly IRecurringJobManager _recurringJobManager;
    private readonly IDbContextFactory<ApplicationDbContext> _dbContextFactory;
    private readonly IOptions<SchedulerOptions> _options;

    public UserScheduleManager(
        ILogger<UserScheduleManager> logger,
        IRecurringJobManager recurringJobManager,
        IDbContextFactory<ApplicationDbContext> dbContextFactory,
        IOptions<SchedulerOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _recurringJobManager = recurringJobManager ?? throw new ArgumentNullException(nameof(recurringJobManager));
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task SynchronizeAllSchedulesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting user schedule synchronization");

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var activeUsers = await dbContext.UserPreferences
            .Where(u => u.IsActive)
            .Select(u => new
            {
                u.UserId,
                u.NotificationPreferences,
                u.Timezone
            })
            .ToListAsync(cancellationToken);

        _logger.LogInformation("Found {Count} active users to synchronize", activeUsers.Count);

        var scheduledCount = 0;
        var skippedCount = 0;

        foreach (var user in activeUsers)
        {
            try
            {
                var (enabled, time) = ExtractScheduleFromPreferences(user.NotificationPreferences);

                if (enabled)
                {
                    var cronExpression = GenerateCronExpression(time, user.Timezone);

                    _recurringJobManager.AddOrUpdate<IDailyTodoJob>(
                        recurringJobId: $"daily-todo-{user.UserId}",
                        methodCall: job => job.ExecuteAsync(user.UserId, null!, CancellationToken.None),
                        cronExpression: cronExpression,
                        options: new RecurringJobOptions
                        {
                            TimeZone = TimeZoneInfo.FindSystemTimeZoneById(user.Timezone)
                        });

                    scheduledCount++;
                    _logger.LogDebug(
                        "Scheduled job for user {UserId} at {Time} ({Timezone})",
                        user.UserId, time, user.Timezone);
                }
                else
                {
                    // Remove job if summary is disabled
                    _recurringJobManager.RemoveIfExists($"daily-todo-{user.UserId}");
                    skippedCount++;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to synchronize schedule for user {UserId}",
                    user.UserId);
            }
        }

        _logger.LogInformation(
            "Schedule synchronization complete. Scheduled: {Scheduled}, Skipped: {Skipped}",
            scheduledCount, skippedCount);
    }

    public async Task UpdateUserScheduleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var user = await dbContext.UserPreferences
            .Where(u => u.UserId == userId && u.IsActive)
            .Select(u => new
            {
                u.UserId,
                u.NotificationPreferences,
                u.Timezone
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (user == null)
        {
            _logger.LogWarning("User {UserId} not found or inactive", userId);
            return;
        }

        var (enabled, time) = ExtractScheduleFromPreferences(user.NotificationPreferences);

        if (enabled)
        {
            var cronExpression = GenerateCronExpression(time, user.Timezone);

            _recurringJobManager.AddOrUpdate<IDailyTodoJob>(
                recurringJobId: $"daily-todo-{userId}",
                methodCall: job => job.ExecuteAsync(userId, null!, CancellationToken.None),
                cronExpression: cronExpression,
                options: new RecurringJobOptions
                {
                    TimeZone = TimeZoneInfo.FindSystemTimeZoneById(user.Timezone)
                });

            _logger.LogInformation(
                "Updated schedule for user {UserId} to {Time} ({Timezone})",
                userId, time, user.Timezone);
        }
        else
        {
            _recurringJobManager.RemoveIfExists($"daily-todo-{userId}");
            _logger.LogInformation("Removed schedule for user {UserId} (summary disabled)", userId);
        }
    }

    public Task RemoveUserScheduleAsync(Guid userId)
    {
        _recurringJobManager.RemoveIfExists($"daily-todo-{userId}");
        _logger.LogInformation("Removed schedule for user {UserId}", userId);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Extracts schedule settings from notification preferences JSONB.
    /// </summary>
    private (bool enabled, string time) ExtractScheduleFromPreferences(JsonDocument notificationPrefs)
    {
        try
        {
            if (!notificationPrefs.RootElement.TryGetProperty("summary", out var summaryElement))
            {
                return (false, _options.Value.DefaultExecutionTime);
            }

            var enabled = summaryElement.TryGetProperty("enabled", out var enabledProp)
                && enabledProp.GetBoolean();

            var time = summaryElement.TryGetProperty("time", out var timeProp)
                ? timeProp.GetString() ?? _options.Value.DefaultExecutionTime
                : _options.Value.DefaultExecutionTime;

            return (enabled, time);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract schedule from preferences, using defaults");
            return (false, _options.Value.DefaultExecutionTime);
        }
    }

    /// <summary>
    /// Generates cron expression from time string (HH:mm format).
    /// </summary>
    private string GenerateCronExpression(string timeString, string timezone)
    {
        try
        {
            var parts = timeString.Split(':');
            if (parts.Length != 2)
            {
                throw new ArgumentException($"Invalid time format: {timeString}");
            }

            var hour = int.Parse(parts[0]);
            var minute = int.Parse(parts[1]);

            if (hour < 0 || hour > 23 || minute < 0 || minute > 59)
            {
                throw new ArgumentException($"Invalid time values: {timeString}");
            }

            // Cron format: "minute hour * * *" (daily)
            return $"{minute} {hour} * * *";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to generate cron expression from time {Time}, using default",
                timeString);

            // Fallback to default time
            var parts = _options.Value.DefaultExecutionTime.Split(':');
            return $"{parts[1]} {parts[0]} * * *";
        }
    }
}
```

### ExecutionHistoryService.cs

```csharp
namespace DailyLifeManager.Scheduler.Services;

/// <summary>
/// Manages ExecutionHistory entity lifecycle.
/// </summary>
public interface IExecutionHistoryService
{
    Task<Guid> CreateExecutionRecordAsync(Guid userId, string jobId, CancellationToken cancellationToken = default);
    Task UpdateExecutionSuccessAsync(Guid executionId, DailyTodoResult result, CancellationToken cancellationToken = default);
    Task UpdateExecutionFailureAsync(Guid executionId, string errorMessage, CancellationToken cancellationToken = default);
    Task<List<ExecutionHistory>> GetUserExecutionHistoryAsync(Guid userId, int count = 10, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementation of execution history service.
/// </summary>
public sealed class ExecutionHistoryService : IExecutionHistoryService
{
    private readonly ILogger<ExecutionHistoryService> _logger;
    private readonly IDbContextFactory<ApplicationDbContext> _dbContextFactory;

    public ExecutionHistoryService(
        ILogger<ExecutionHistoryService> logger,
        IDbContextFactory<ApplicationDbContext> dbContextFactory)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }

    public async Task<Guid> CreateExecutionRecordAsync(
        Guid userId,
        string jobId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var executionHistory = new ExecutionHistory
        {
            ExecutionId = Guid.NewGuid(),
            UserId = userId,
            ExecutionTimestamp = DateTimeOffset.UtcNow,
            Status = ExecutionStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        dbContext.ExecutionHistories.Add(executionHistory);
        await dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created execution history record {ExecutionId} for user {UserId}",
            executionHistory.ExecutionId, userId);

        return executionHistory.ExecutionId;
    }

    public async Task UpdateExecutionSuccessAsync(
        Guid executionId,
        DailyTodoResult result,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var executionHistory = await dbContext.ExecutionHistories
            .FindAsync(new object[] { executionId }, cancellationToken);

        if (executionHistory == null)
        {
            _logger.LogWarning("Execution history {ExecutionId} not found", executionId);
            return;
        }

        executionHistory.Status = ExecutionStatus.Success;
        executionHistory.DurationMs = result.DurationMs;
        executionHistory.TotalTasksGenerated = result.CreatedTasks.Count;
        executionHistory.CriticalTasksCount = result.CreatedTasks.Count(t => t.Priority == 4);
        executionHistory.ImportantTasksCount = result.CreatedTasks.Count(t => t.Priority == 3);
        executionHistory.OptionalTasksCount = result.CreatedTasks.Count(t => t.Priority == 1);
        executionHistory.AgentReasoningSummary = result.AnalysisSummary;
        executionHistory.ErrorsEncountered = JsonDocument.Parse("[]");
        executionHistory.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated execution history {ExecutionId} with success (Tasks: {TaskCount})",
            executionId, result.CreatedTasks.Count);
    }

    public async Task UpdateExecutionFailureAsync(
        Guid executionId,
        string errorMessage,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var executionHistory = await dbContext.ExecutionHistories
            .FindAsync(new object[] { executionId }, cancellationToken);

        if (executionHistory == null)
        {
            _logger.LogWarning("Execution history {ExecutionId} not found", executionId);
            return;
        }

        executionHistory.Status = ExecutionStatus.Failed;
        executionHistory.ErrorsEncountered = JsonDocument.Parse(
            JsonSerializer.Serialize(new[] { new { Message = errorMessage, Timestamp = DateTime.UtcNow } }));
        executionHistory.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated execution history {ExecutionId} with failure: {Error}",
            executionId, errorMessage);
    }

    public async Task<List<ExecutionHistory>> GetUserExecutionHistoryAsync(
        Guid userId,
        int count = 10,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ExecutionHistories
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.ExecutionTimestamp)
            .Take(count)
            .ToListAsync(cancellationToken);
    }
}
```

---

## Background Services

### HangfireHostedService.cs

```csharp
namespace DailyLifeManager.Scheduler.BackgroundServices;

/// <summary>
/// Hosted service that manages Hangfire server lifecycle.
/// </summary>
public sealed class HangfireHostedService : IHostedService
{
    private readonly ILogger<HangfireHostedService> _logger;
    private BackgroundJobServer? _server;

    public HangfireHostedService(ILogger<HangfireHostedService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting Hangfire server");

        _server = new BackgroundJobServer();

        _logger.LogInformation("Hangfire server started successfully");

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping Hangfire server");

        _server?.Dispose();
        _server = null;

        _logger.LogInformation("Hangfire server stopped");

        return Task.CompletedTask;
    }
}
```

### ScheduleSyncService.cs

```csharp
namespace DailyLifeManager.Scheduler.BackgroundServices;

/// <summary>
/// Background service that periodically synchronizes user schedules.
/// </summary>
public sealed class ScheduleSyncService : BackgroundService
{
    private readonly ILogger<ScheduleSyncService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IOptions<SchedulerOptions> _options;

    public ScheduleSyncService(
        ILogger<ScheduleSyncService> logger,
        IServiceProvider serviceProvider,
        IOptions<SchedulerOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Schedule sync service starting");

        // Wait for initial startup
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        // Run initial sync
        await SyncSchedulesAsync(stoppingToken);

        // Run periodic sync
        var interval = TimeSpan.FromMinutes(_options.Value.SyncIntervalMinutes);

        using var timer = new PeriodicTimer(interval);

        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SyncSchedulesAsync(stoppingToken);
        }

        _logger.LogInformation("Schedule sync service stopping");
    }

    private async Task SyncSchedulesAsync(CancellationToken cancellationToken)
    {
        if (!_options.Value.EnableScheduleSync)
        {
            _logger.LogDebug("Schedule sync is disabled");
            return;
        }

        try
        {
            _logger.LogInformation("Starting schedule synchronization");

            using var scope = _serviceProvider.CreateScope();
            var scheduleManager = scope.ServiceProvider.GetRequiredService<IUserScheduleManager>();

            await scheduleManager.SynchronizeAllSchedulesAsync(cancellationToken);

            _logger.LogInformation("Schedule synchronization completed successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Schedule synchronization failed");
        }
    }
}
```

---

## Health Checks

### SchedulerHealthCheck.cs

```csharp
namespace DailyLifeManager.Scheduler.Services;

/// <summary>
/// Health check for scheduler components.
/// </summary>
public sealed class SchedulerHealthCheck : IHealthCheck
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IDbContextFactory<ApplicationDbContext> _dbContextFactory;

    public SchedulerHealthCheck(
        IConnectionMultiplexer redis,
        IDbContextFactory<ApplicationDbContext> dbContextFactory)
    {
        _redis = redis ?? throw new ArgumentNullException(nameof(redis));
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }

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

            var data = new Dictionary<string, object>
            {
                ["redis_status"] = "connected",
                ["database_status"] = "connected",
                ["hangfire_servers"] = servers.Count,
                ["hangfire_workers"] = servers.Sum(s => s.WorkersCount)
            };

            return HealthCheckResult.Healthy("All scheduler components operational", data);
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Scheduler health check failed", ex);
        }
    }
}
```

---

## Dashboard Authorization

### HangfireDashboardAuthorizationFilter.cs

```csharp
namespace DailyLifeManager.Scheduler.Filters;

/// <summary>
/// Authorization filter for Hangfire dashboard.
/// </summary>
public sealed class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();

        // Development: Allow localhost only
        if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development")
        {
            return httpContext.Request.Host.Host == "localhost"
                || httpContext.Request.Host.Host == "127.0.0.1";
        }

        // Production: Require authentication + Admin role
        return httpContext.User?.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("Admin");
    }
}
```

---

## Hangfire Filters

### LoggingFilter.cs

```csharp
namespace DailyLifeManager.Scheduler.Filters;

/// <summary>
/// Global filter for logging job execution.
/// </summary>
public sealed class LoggingFilter : IServerFilter
{
    private readonly ILogger<LoggingFilter> _logger;

    public LoggingFilter(ILogger<LoggingFilter> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void OnPerforming(PerformingContext context)
    {
        _logger.LogInformation(
            "Job {JobId} ({JobType}) is starting",
            context.BackgroundJob.Id,
            context.BackgroundJob.Job.Type.Name);
    }

    public void OnPerformed(PerformedContext context)
    {
        if (context.Exception != null)
        {
            _logger.LogError(
                context.Exception,
                "Job {JobId} failed with exception",
                context.BackgroundJob.Id);
        }
        else
        {
            _logger.LogInformation(
                "Job {JobId} completed successfully",
                context.BackgroundJob.Id);
        }
    }
}
```

---

## Testing Examples

### Integration Test: Job Execution

```csharp
public class DailyTodoJobTests : IClassFixture<SchedulerTestFixture>
{
    private readonly SchedulerTestFixture _fixture;

    public DailyTodoJobTests(SchedulerTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ExecuteAsync_WithValidUser_CreatesExecutionHistoryAndTasks()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var job = _fixture.ServiceProvider.GetRequiredService<IDailyTodoJob>();
        var historyService = _fixture.ServiceProvider.GetRequiredService<IExecutionHistoryService>();

        // Act
        await job.ExecuteAsync(userId, CreateMockPerformContext(), CancellationToken.None);

        // Assert
        var history = await historyService.GetUserExecutionHistoryAsync(userId, 1);
        Assert.Single(history);
        Assert.Equal(ExecutionStatus.Success, history[0].Status);
        Assert.True(history[0].TotalTasksGenerated > 0);
    }

    private PerformContext CreateMockPerformContext()
    {
        // Mock PerformContext for testing
        var backgroundJob = new BackgroundJob("test-job-id", Mock.Of<Job>(), DateTime.UtcNow);
        return new PerformContext(
            Mock.Of<IJobPerformanceProcess>(),
            Mock.Of<IJobCancellationToken>());
    }
}
```

---

These code examples provide production-ready implementations that can be directly used by the C# Pro agent for implementation.
