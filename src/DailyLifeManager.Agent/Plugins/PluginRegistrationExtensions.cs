using DailyLifeManager.Agent.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace DailyLifeManager.Agent.Plugins;

/// <summary>
/// Extension methods for registering Daily Life Manager plugins with Semantic Kernel.
/// </summary>
public static class PluginRegistrationExtensions
{
    /// <summary>
    /// Registers all Daily Life Manager plugins with the dependency injection container.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddDailyLifeManagerPlugins(this IServiceCollection services)
    {
        // Register HttpClient for TodoistPlugin with a named client
        services.AddHttpClient<TodoistPlugin>()
            .ConfigureHttpClient((sp, client) =>
            {
                // HttpClient configuration is handled in the plugin constructor
                // This is just for DI registration
            });

        // Register plugins as singletons (they maintain state like authenticated sessions)
        services.AddSingleton<GmailPlugin>();
        services.AddSingleton<GoogleCalendarPlugin>();
        services.AddSingleton<TodoistPlugin>();

        return services;
    }

    /// <summary>
    /// Imports all Daily Life Manager plugins into the Semantic Kernel.
    /// </summary>
    /// <param name="kernel">The Semantic Kernel instance.</param>
    /// <param name="serviceProvider">The service provider to resolve plugin instances.</param>
    /// <returns>The kernel for chaining.</returns>
    public static Kernel ImportDailyLifeManagerPlugins(
        this Kernel kernel,
        IServiceProvider serviceProvider)
    {
        var logger = serviceProvider.GetRequiredService<ILogger<GmailPlugin>>();

        try
        {
            // Import Gmail plugin
            var gmailPlugin = serviceProvider.GetRequiredService<GmailPlugin>();
            kernel.ImportPluginFromObject(gmailPlugin, "Gmail");
            logger.LogInformation("Gmail plugin imported successfully");

            // Import Google Calendar plugin
            var calendarPlugin = serviceProvider.GetRequiredService<GoogleCalendarPlugin>();
            kernel.ImportPluginFromObject(calendarPlugin, "GoogleCalendar");
            logger.LogInformation("Google Calendar plugin imported successfully");

            // Import Todoist plugin
            var todoistPlugin = serviceProvider.GetRequiredService<TodoistPlugin>();
            kernel.ImportPluginFromObject(todoistPlugin, "Todoist");
            logger.LogInformation("Todoist plugin imported successfully");

            logger.LogInformation("All Daily Life Manager plugins imported successfully");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to import one or more Daily Life Manager plugins");
            throw;
        }

        return kernel;
    }

    /// <summary>
    /// Creates a Semantic Kernel builder with Daily Life Manager plugins pre-configured.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>A configured kernel builder.</returns>
    public static IKernelBuilder CreateKernelWithPlugins(this IServiceCollection services)
    {
        var builder = services.AddKernel();

        // Plugins will be imported after kernel is built using ImportDailyLifeManagerPlugins
        // This method just sets up the builder with the necessary services

        return builder;
    }
}
