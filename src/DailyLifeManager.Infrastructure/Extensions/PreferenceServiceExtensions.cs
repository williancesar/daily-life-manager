using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

namespace DailyLifeManager.Infrastructure.Extensions;

/// <summary>
/// Extension methods for registering preference services in the DI container.
/// </summary>
public static class PreferenceServiceExtensions
{
    /// <summary>
    /// Adds preference services to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="preferencesDirectory">Optional custom directory for storing preferences.
    /// If not specified, defaults to ~/.dailylifemanager/preferences</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPreferenceServices(
        this IServiceCollection services,
        string? preferencesDirectory = null)
    {
        // Register memory cache if not already registered
        services.AddMemoryCache();

        // Register preference service as singleton for caching benefits
        services.AddSingleton<IPreferenceService>(serviceProvider =>
        {
            var cache = serviceProvider.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
            var logger = serviceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PreferenceService>>();

            return new PreferenceService(cache, logger, preferencesDirectory);
        });

        // Register preference loader as transient
        services.AddTransient<PreferenceLoader>();

        return services;
    }

    /// <summary>
    /// Adds preference services to the service collection with a custom configuration action.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configureOptions">Action to configure preference service options.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPreferenceServices(
        this IServiceCollection services,
        Action<PreferenceServiceOptions> configureOptions)
    {
        var options = new PreferenceServiceOptions();
        configureOptions(options);

        return services.AddPreferenceServices(options.PreferencesDirectory);
    }
}

/// <summary>
/// Configuration options for preference services.
/// </summary>
public sealed class PreferenceServiceOptions
{
    /// <summary>
    /// Gets or sets the directory path for storing preference files.
    /// Defaults to ~/.dailylifemanager/preferences if not specified.
    /// </summary>
    public string? PreferencesDirectory { get; set; }

    /// <summary>
    /// Gets or sets the cache duration for preferences in memory.
    /// Default is 30 minutes.
    /// </summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(30);
}
