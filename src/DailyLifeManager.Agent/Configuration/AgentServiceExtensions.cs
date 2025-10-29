using DailyLifeManager.Agent.Agents;
using DailyLifeManager.Agent.Http;
using DailyLifeManager.Agent.Plugins;
using DailyLifeManager.Agent.Services;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Infrastructure.Repositories;
using DailyLifeManager.Infrastructure.Services.Prioritization;
using DailyLifeManager.Infrastructure.Services.Prioritization.Strategies;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Embeddings;

namespace DailyLifeManager.Agent.Configuration;

/// <summary>
/// Extension methods for registering agent services with dependency injection.
/// </summary>
public static class AgentServiceExtensions
{
    /// <summary>
    /// Registers all agent services, plugins, and dependencies with the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAgentServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register configuration options
        services.Configure<AgentOptions>(configuration.GetSection(AgentOptions.SectionName));
        services.Configure<PluginOptions>(configuration.GetSection(PluginOptions.SectionName));

        // Register memory cache for embedding caching
        services.AddMemoryCache(options =>
        {
            options.SizeLimit = 1024; // Limit cache size to 1024 entries
        });

        // Register OpenAI embedding service
        services.AddSingleton<ITextEmbeddingGenerationService>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<ITextEmbeddingGenerationService>>();
            var agentOptions = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AgentOptions>>().Value;

            if (!agentOptions.Memory.Enabled)
            {
                logger.LogWarning("Semantic memory is disabled");
                return null!;
            }

            if (string.IsNullOrWhiteSpace(agentOptions.Memory.OpenAIApiKey))
            {
                logger.LogWarning("OpenAI API key not configured. Semantic memory features will be unavailable.");
                return null!;
            }

            try
            {
                logger.LogInformation("Initializing OpenAI embedding service with model: {Model}",
                    agentOptions.Memory.EmbeddingModel);

                var kernelBuilder = Kernel.CreateBuilder();
                kernelBuilder.AddOpenAITextEmbeddingGeneration(
                    modelId: agentOptions.Memory.EmbeddingModel,
                    apiKey: agentOptions.Memory.OpenAIApiKey);

                var kernel = kernelBuilder.Build();
                var embeddingService = kernel.GetRequiredService<ITextEmbeddingGenerationService>();

                logger.LogInformation("OpenAI embedding service initialized successfully");
                return embeddingService;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to initialize OpenAI embedding service");
                return null!;
            }
        });

        // Register semantic memory services
        services.AddSingleton<EmbeddingService>();
        services.AddSingleton<SemanticMemoryService>();
        services.AddSingleton<MemoryContextBuilder>();
        services.AddSingleton<FeedbackService>();

        // Register semantic memory repository
        services.AddScoped<ISemanticMemoryRepository, SemanticMemoryRepository>();

        // Register AuthenticatedHttpClientFactory for plugin OAuth support
        services.AddSingleton<AuthenticatedHttpClientFactory>();

        // Register Semantic Kernel (plugins will be registered dynamically per-user)
        services.AddSingleton<Kernel>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<Kernel>>();
            logger.LogInformation("Creating Semantic Kernel instance");

            // Create kernel builder
            var builder = Kernel.CreateBuilder();

            // Build the kernel (plugins registered dynamically at runtime)
            var kernel = builder.Build();

            logger.LogInformation("Semantic Kernel instance created successfully");
            return kernel;
        });

        // Register Claude Agent
        services.AddSingleton<ClaudeAgent>();

        // Register orchestrator service
        services.AddSingleton<DailyTodoOrchestrator>();

        // Register task prioritization services
        services.AddScoped<ITaskPrioritizationService, TaskPrioritizationService>();
        services.AddScoped<IPriorityCalculator, PriorityCalculator>();
        services.AddScoped<ICalendarConflictDetector, CalendarConflictDetector>();

        // Register scheduling strategies
        services.AddScoped<FrontLoadStrategy>();
        services.AddScoped<BalancedStrategy>();
        services.AddScoped<EnergyBasedStrategy>();
        services.AddScoped<BatchedStrategy>();

        return services;
    }

    /// <summary>
    /// Validates that all required configuration is present and correct.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown if configuration is invalid.</exception>
    public static IServiceCollection ValidateAgentConfiguration(this IServiceCollection services)
    {
        var serviceProvider = services.BuildServiceProvider();

        try
        {
            var logger = serviceProvider.GetRequiredService<ILogger<AgentOptions>>();

            // Validate AgentOptions
            var agentOptions = serviceProvider.GetService<Microsoft.Extensions.Options.IOptions<AgentOptions>>()?.Value;
            if (agentOptions == null)
            {
                throw new InvalidOperationException(
                    $"AgentOptions not found. Ensure configuration section '{AgentOptions.SectionName}' exists.");
            }

            if (string.IsNullOrWhiteSpace(agentOptions.AnthropicApiKey))
            {
                throw new InvalidOperationException(
                    "AnthropicApiKey is required in AgentOptions configuration.");
            }

            logger.LogInformation("AgentOptions validated successfully");

            // Note: PluginOptions validation removed as plugins now use OAuth 2.0
            // with centralized token management instead of local credentials files
            logger.LogInformation("Configuration validated successfully");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Failed to validate agent configuration", ex);
        }
        finally
        {
            // Dispose the temporary service provider
            if (serviceProvider is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        return services;
    }

    /// <summary>
    /// Adds agent services with configuration validation.
    /// Throws if configuration is invalid.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="validateConfiguration">Whether to validate configuration on startup.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAgentServicesWithValidation(
        this IServiceCollection services,
        IConfiguration configuration,
        bool validateConfiguration = true)
    {
        services.AddAgentServices(configuration);

        if (validateConfiguration)
        {
            services.ValidateAgentConfiguration();
        }

        return services;
    }
}
