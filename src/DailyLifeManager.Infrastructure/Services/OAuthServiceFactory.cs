using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace DailyLifeManager.Infrastructure.Services;

/// <summary>
/// Factory for creating OAuth service instances based on provider type.
/// Uses dependency injection to resolve the appropriate service implementation.
/// </summary>
public sealed class OAuthServiceFactory : IOAuthServiceFactory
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

    /// <inheritdoc/>
    public IOAuthService GetService(OAuthProvider provider)
    {
        // Get all registered OAuth services
        var services = _serviceProvider.GetServices<IOAuthService>();

        // Find the service that matches the requested provider
        var service = services.FirstOrDefault(s => s.Provider == provider);

        if (service == null)
        {
            throw new NotSupportedException(
                $"OAuth provider '{provider}' is not supported. " +
                $"Ensure the appropriate OAuth service is registered in dependency injection.");
        }

        return service;
    }
}
