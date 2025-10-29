using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace DailyLifeManager.Infrastructure.Services.OAuth;

/// <summary>
/// Factory for creating OAuth service instances based on provider type.
/// </summary>
public sealed class OAuthServiceFactory
{
    private readonly IServiceProvider _serviceProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="OAuthServiceFactory"/> class.
    /// </summary>
    /// <param name="serviceProvider">The service provider for resolving OAuth services.</param>
    public OAuthServiceFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    /// <summary>
    /// Gets an OAuth service for the specified provider.
    /// </summary>
    /// <param name="provider">The OAuth provider.</param>
    /// <returns>The OAuth service implementation for the provider.</returns>
    /// <exception cref="NotSupportedException">Thrown when the provider is not supported.</exception>
    public IOAuthService GetService(OAuthProvider provider)
    {
        return provider switch
        {
            OAuthProvider.Google => _serviceProvider.GetRequiredService<GoogleOAuthService>(),
            OAuthProvider.Todoist => _serviceProvider.GetRequiredService<TodoistOAuthService>(),
            OAuthProvider.Outlook => throw new NotSupportedException(
                $"OAuth provider '{provider}' is not yet implemented."),
            OAuthProvider.Slack => throw new NotSupportedException(
                $"OAuth provider '{provider}' is not yet implemented."),
            _ => throw new NotSupportedException($"Unknown OAuth provider: {provider}")
        };
    }

    /// <summary>
    /// Gets all available OAuth services.
    /// </summary>
    /// <returns>A collection of all registered OAuth services.</returns>
    public IEnumerable<IOAuthService> GetAllServices()
    {
        yield return _serviceProvider.GetRequiredService<GoogleOAuthService>();
        yield return _serviceProvider.GetRequiredService<TodoistOAuthService>();
    }

    /// <summary>
    /// Checks if a provider is supported.
    /// </summary>
    /// <param name="provider">The OAuth provider to check.</param>
    /// <returns>True if the provider is supported; otherwise, false.</returns>
    public static bool IsProviderSupported(OAuthProvider provider)
    {
        return provider is OAuthProvider.Google or OAuthProvider.Todoist;
    }
}
