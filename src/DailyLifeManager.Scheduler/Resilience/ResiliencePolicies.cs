using DailyLifeManager.Scheduler.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace DailyLifeManager.Scheduler.Resilience;

/// <summary>
/// Centralized registry of Polly resilience policies for the scheduler.
/// Provides pre-configured pipelines for different scenarios with proper logging and telemetry.
/// </summary>
public sealed class ResiliencePolicies
{
    /// <summary>
    /// Policy name for orchestrator operations (daily todo generation).
    /// </summary>
    public const string OrchestratorPolicy = "orchestrator-policy";

    /// <summary>
    /// Policy name for plugin operations (email, calendar, etc.).
    /// </summary>
    public const string PluginPolicy = "plugin-policy";

    /// <summary>
    /// Policy name for database operations.
    /// </summary>
    public const string DatabasePolicy = "database-policy";

    private readonly ILogger<ResiliencePolicies> _logger;
    private readonly SchedulerOptions _options;
    private readonly Dictionary<string, ResiliencePipeline> _pipelines;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResiliencePolicies"/> class.
    /// Creates and configures all resilience pipelines based on scheduler options.
    /// </summary>
    /// <param name="logger">Logger instance for resilience events.</param>
    /// <param name="options">Scheduler configuration options.</param>
    public ResiliencePolicies(
        ILogger<ResiliencePolicies> logger,
        IOptions<SchedulerOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _pipelines = new Dictionary<string, ResiliencePipeline>();

        InitializePipelines();
    }

    /// <summary>
    /// Gets a resilience pipeline by name.
    /// </summary>
    /// <param name="policyName">Name of the policy to retrieve.</param>
    /// <returns>The configured resilience pipeline.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when policy name is not found.</exception>
    public ResiliencePipeline GetPipeline(string policyName)
    {
        if (!_pipelines.TryGetValue(policyName, out var pipeline))
        {
            throw new KeyNotFoundException($"Resilience policy '{policyName}' not found. Available policies: {string.Join(", ", _pipelines.Keys)}");
        }

        return pipeline;
    }

    /// <summary>
    /// Initializes all resilience pipelines based on configuration.
    /// </summary>
    private void InitializePipelines()
    {
        // Orchestrator policy: comprehensive resilience for main workflow
        _pipelines[OrchestratorPolicy] = CreateOrchestratorPipeline();

        // Plugin policy: lighter weight for plugin calls
        _pipelines[PluginPolicy] = CreatePluginPipeline();

        // Database policy: specific for database operations
        _pipelines[DatabasePolicy] = CreateDatabasePipeline();

        _logger.LogInformation(
            "Resilience policies initialized: {Policies}",
            string.Join(", ", _pipelines.Keys));
    }

    /// <summary>
    /// Creates the orchestrator resilience pipeline with timeout, circuit breaker, and retry.
    /// </summary>
    private ResiliencePipeline CreateOrchestratorPipeline()
    {
        return new ResiliencePipelineBuilder()
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromMinutes(_options.Resilience.TimeoutMinutes),
                OnTimeout = args =>
                {
                    _logger.LogWarning(
                        "Orchestrator operation timed out after {Timeout} minutes",
                        _options.Resilience.TimeoutMinutes);
                    return default;
                }
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = _options.Resilience.CircuitBreaker.FailureThreshold / 100.0,
                SamplingDuration = TimeSpan.FromSeconds(_options.Resilience.CircuitBreaker.SamplingDurationSeconds),
                MinimumThroughput = _options.Resilience.CircuitBreaker.MinimumThroughput,
                BreakDuration = TimeSpan.FromSeconds(_options.Resilience.CircuitBreaker.BreakDurationSeconds),
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>()
                    .Handle<TimeoutException>()
                    .Handle<TaskCanceledException>(),
                OnOpened = args =>
                {
                    _logger.LogWarning(
                        "Circuit breaker opened for {Duration}s due to: {Exception}",
                        _options.Resilience.CircuitBreaker.BreakDurationSeconds,
                        args.Outcome.Exception?.Message);
                    return default;
                },
                OnClosed = args =>
                {
                    _logger.LogInformation("Circuit breaker closed (reset to normal operation)");
                    return default;
                },
                OnHalfOpened = args =>
                {
                    _logger.LogInformation("Circuit breaker half-opened (testing if service recovered)");
                    return default;
                }
            })
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = _options.Resilience.Retry.MaxAttempts,
                Delay = TimeSpan.FromSeconds(_options.Resilience.Retry.InitialDelaySeconds),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>()
                    .Handle<TimeoutException>()
                    .Handle<TaskCanceledException>(),
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        "Retry attempt {AttemptNumber}/{MaxAttempts} after {Delay}s due to: {Exception}",
                        args.AttemptNumber,
                        _options.Resilience.Retry.MaxAttempts,
                        args.RetryDelay.TotalSeconds,
                        args.Outcome.Exception?.Message);
                    return default;
                }
            })
            .Build();
    }

    /// <summary>
    /// Creates the plugin resilience pipeline with timeout and retry (no circuit breaker).
    /// </summary>
    private ResiliencePipeline CreatePluginPipeline()
    {
        return new ResiliencePipelineBuilder()
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromMinutes(5), // Shorter timeout for plugins
                OnTimeout = args =>
                {
                    _logger.LogWarning("Plugin operation timed out after 5 minutes");
                    return default;
                }
            })
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 2, // Fewer retries for plugins
                Delay = TimeSpan.FromSeconds(1),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>()
                    .Handle<TimeoutException>(),
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        "Plugin retry attempt {AttemptNumber}/2 after {Delay}s due to: {Exception}",
                        args.AttemptNumber,
                        args.RetryDelay.TotalSeconds,
                        args.Outcome.Exception?.Message);
                    return default;
                }
            })
            .Build();
    }

    /// <summary>
    /// Creates the database resilience pipeline with retry for transient errors.
    /// </summary>
    private ResiliencePipeline CreateDatabasePipeline()
    {
        return new ResiliencePipelineBuilder()
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(30),
                OnTimeout = args =>
                {
                    _logger.LogWarning("Database operation timed out after 30 seconds");
                    return default;
                }
            })
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(500),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder()
                    .Handle<TimeoutException>()
                    .Handle<InvalidOperationException>(ex =>
                        ex.Message.Contains("connection", StringComparison.OrdinalIgnoreCase)),
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        "Database retry attempt {AttemptNumber}/3 after {Delay}ms due to: {Exception}",
                        args.AttemptNumber,
                        args.RetryDelay.TotalMilliseconds,
                        args.Outcome.Exception?.Message);
                    return default;
                }
            })
            .Build();
    }
}

/// <summary>
/// Extension methods for executing operations with resilience policies.
/// </summary>
public static class ResiliencePolicyExtensions
{
    /// <summary>
    /// Executes an async operation with the specified resilience policy.
    /// </summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="policies">Resilience policies registry.</param>
    /// <param name="policyName">Name of the policy to use.</param>
    /// <param name="operation">The operation to execute.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The result of the operation.</returns>
    public static async Task<TResult> ExecuteAsync<TResult>(
        this ResiliencePolicies policies,
        string policyName,
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        var pipeline = policies.GetPipeline(policyName);
        return await pipeline.ExecuteAsync(
            async ct => await operation(ct),
            cancellationToken);
    }

    /// <summary>
    /// Executes an async operation with the specified resilience policy.
    /// </summary>
    /// <param name="policies">Resilience policies registry.</param>
    /// <param name="policyName">Name of the policy to use.</param>
    /// <param name="operation">The operation to execute.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public static async Task ExecuteAsync(
        this ResiliencePolicies policies,
        string policyName,
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        var pipeline = policies.GetPipeline(policyName);
        await pipeline.ExecuteAsync(
            async ct => await operation(ct),
            cancellationToken);
    }
}
