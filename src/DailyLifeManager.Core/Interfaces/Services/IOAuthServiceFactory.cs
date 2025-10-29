using DailyLifeManager.Core.Models.Auth;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Factory interface for creating OAuth service instances based on provider.
/// </summary>
public interface IOAuthServiceFactory
{
    /// <summary>
    /// Gets the OAuth service implementation for the specified provider.
    /// </summary>
    /// <param name="provider">The OAuth provider.</param>
    /// <returns>The OAuth service implementation.</returns>
    /// <exception cref="NotSupportedException">Thrown when the provider is not supported.</exception>
    IOAuthService GetService(OAuthProvider provider);
}
