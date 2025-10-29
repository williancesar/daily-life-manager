using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Infrastructure.Data;
using DailyLifeManager.Scheduler.BackgroundServices;
using DailyLifeManager.Scheduler.Configuration;
using DailyLifeManager.Scheduler.HealthChecks;
using DailyLifeManager.Scheduler.Jobs;
using DailyLifeManager.Scheduler.Resilience;
using DailyLifeManager.Scheduler.Services;
using Hangfire;
using Hangfire.Redis.StackExchange;
using Hangfire.Storage;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;
using StackExchange.Redis;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog for structured logging
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .CreateLogger();

builder.Services.AddSerilog();

try
{
    Log.Information("Starting Daily Life Manager Scheduler");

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

    var redis = await ConnectionMultiplexer.ConnectAsync(redisConfiguration);
    builder.Services.AddSingleton<IConnectionMultiplexer>(redis);

    Log.Information("Redis connection established");

    // Add DbContext
    var dbConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Database connection string not configured");

    builder.Services.AddDbContext<DailyLifeManagerDbContext>(options =>
    {
        options.UseNpgsql(dbConnectionString, npgsqlOptions =>
        {
            npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
        });
    });

    // Add Agent services (DailyTodoOrchestrator and dependencies)
    builder.Services.AddAgentServices(builder.Configuration);

    // Add Infrastructure services
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.IExecutionHistoryService,
        DailyLifeManager.Infrastructure.Services.ExecutionHistoryService>();

    // Add OAuth and Token Management services
    builder.Services.Configure<DailyLifeManager.Core.Models.Configuration.OAuthOptions>(
        builder.Configuration.GetSection("OAuth"));
    builder.Services.AddMemoryCache(); // Required for OAuthStateManager
    builder.Services.AddSingleton<DailyLifeManager.Infrastructure.Services.IEncryptionService,
        DailyLifeManager.Infrastructure.Services.EncryptionService>();
    builder.Services.AddSingleton<DailyLifeManager.Infrastructure.Auth.OAuthStateManager>();
    builder.Services.AddHttpClient(); // Required for OAuth services

    // Register OAuth service implementations
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.IOAuthService,
        DailyLifeManager.Infrastructure.Services.OAuth.GoogleOAuthService>();
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.IOAuthService,
        DailyLifeManager.Infrastructure.Services.OAuth.TodoistOAuthService>();

    // Register OAuth service factory and token manager
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.IOAuthServiceFactory,
        DailyLifeManager.Infrastructure.Services.OAuthServiceFactory>();
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.ITokenManager,
        DailyLifeManager.Infrastructure.Services.TokenManager>();

    // Add Scheduler services
    builder.Services.AddScoped<IDailyTodoJob, DailyTodoJob>();
    builder.Services.AddScoped<ITokenRefreshJob, TokenRefreshJob>();
    builder.Services.AddScoped<IUserScheduleManager, UserScheduleManager>();

    // Add Resilience Policies
    builder.Services.AddSingleton<ResiliencePolicies>();

    // Add Health Checks
    builder.Services.AddHealthChecks()
        // Liveness checks - is the process running?
        .AddCheck("self", () => HealthCheckResult.Healthy("Scheduler is running"))

        // Readiness checks - can it process requests?
        .AddRedis(
            redisConnectionString,
            name: "redis",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "ready", "db" })
        .AddNpgSql(
            dbConnectionString,
            name: "postgresql",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "ready", "db" })
        .AddCheck<HangfireServerHealthCheck>(
            "hangfire_server",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "ready", "hangfire" })
        .AddCheck<ScheduleSyncHealthCheck>(
            "schedule_sync",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "ready", "background" })
        .AddCheck<RecentExecutionHealthCheck>(
            "recent_executions",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "ready", "executions" });

    // Register Hangfire monitoring API for health checks
    builder.Services.AddSingleton<IMonitoringApi>(sp =>
        JobStorage.Current.GetMonitoringApi());

    // Get Hangfire options
    var hangfireOptions = builder.Configuration
        .GetSection(HangfireOptions.SectionName)
        .Get<HangfireOptions>() ?? new HangfireOptions();

    // Configure Hangfire with Redis storage
    builder.Services.AddHangfire(config =>
    {
        config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseRedisStorage(redisConnectionString, new RedisStorageOptions
            {
                Prefix = hangfireOptions.Redis.Prefix,
                ExpiryCheckInterval = TimeSpan.FromHours(1)
            });

        Log.Information(
            "Hangfire configured with Redis storage (Prefix: {Prefix})",
            hangfireOptions.Redis.Prefix);
    });

    // Add Hangfire server
    builder.Services.AddHangfireServer(options =>
    {
        options.ServerName = hangfireOptions.ServerName;
        options.WorkerCount = hangfireOptions.WorkerCount;
        options.Queues = hangfireOptions.Queues;

        Log.Information(
            "Hangfire server configured (Name: {ServerName}, Workers: {WorkerCount}, Queues: {Queues})",
            options.ServerName,
            options.WorkerCount,
            string.Join(", ", options.Queues));
    });

    // Add background services
    builder.Services.AddHostedService<ScheduleSyncService>();

    var app = builder.Build();

    // Configure health check endpoints
    app.MapHealthChecks("/health", new HealthCheckOptions
    {
        ResponseWriter = WriteHealthCheckResponse
    });

    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready"),
        ResponseWriter = WriteHealthCheckResponse
    });

    app.MapHealthChecks("/health/live", new HealthCheckOptions
    {
        Predicate = check => check.Name == "self",
        ResponseWriter = WriteHealthCheckResponse
    });

    // Register recurring Hangfire jobs
    RecurringJob.AddOrUpdate<ITokenRefreshJob>(
        "token-refresh",
        job => job.ExecuteAsync(CancellationToken.None),
        "*/15 * * * *", // Every 15 minutes
        new RecurringJobOptions
        {
            TimeZone = TimeZoneInfo.Utc
        });

    Log.Information("Scheduler configured successfully. Schedule sync service will start shortly.");
    Log.Information("Health check endpoints: /health, /health/ready, /health/live");
    Log.Information("Registered recurring job: token-refresh (every 15 minutes)");

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Scheduler terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>
/// Writes a detailed JSON health check response.
/// </summary>
static async Task WriteHealthCheckResponse(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";

    var response = new
    {
        status = report.Status.ToString(),
        totalDuration = report.TotalDuration.ToString("c"),
        entries = report.Entries.Select(e => new
        {
            name = e.Key,
            status = e.Value.Status.ToString(),
            description = e.Value.Description,
            duration = e.Value.Duration.ToString("c"),
            tags = e.Value.Tags,
            data = e.Value.Data,
            exception = e.Value.Exception?.Message
        })
    };

    var options = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    await context.Response.WriteAsync(
        JsonSerializer.Serialize(response, options));
}
