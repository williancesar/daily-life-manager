using DailyLifeManager.Core.Models.Auth;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Service interface for OAuth 2.0 authorization flow operations.
/// Handles authorization URL generation, token exchange, refresh, and revocation.
/// </summary>
public interface IOAuthService
{
    /// <summary>
    /// Gets the OAuth provider that this service handles.
    /// </summary>
    OAuthProvider Provider { get; }

    /// <summary>
    /// Generates an authorization URL for the OAuth provider with PKCE support.
    /// </summary>
    /// <param name="request">The authorization request containing user ID, scopes, and redirect URI.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An authorization response containing the URL and state parameter.</returns>
    /// <exception cref="ArgumentNullException">Thrown when request is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when OAuth configuration is missing or invalid.</exception>
    Task<AuthorizeResponse> GetAuthorizationUrlAsync(
        AuthorizeRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges an authorization code for access and refresh tokens.
    /// Validates the state parameter and PKCE code verifier.
    /// </summary>
    /// <param name="request">The token request containing the authorization code and verification data.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A token response containing access token, refresh token, and metadata.</returns>
    /// <exception cref="ArgumentNullException">Thrown when request is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when state validation fails or token exchange fails.</exception>
    /// <exception cref="HttpRequestException">Thrown when the OAuth provider returns an error.</exception>
    Task<TokenResponse> ExchangeCodeForTokensAsync(
        TokenRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Refreshes an expired or expiring access token using the refresh token.
    /// </summary>
    /// <param name="userId">The user ID whose token should be refreshed.</param>
    /// <param name="refreshToken">The refresh token to use.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A token response containing the new access token and metadata.</returns>
    /// <exception cref="ArgumentException">Thrown when userId is empty or refreshToken is null/empty.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the refresh token is invalid or expired.</exception>
    /// <exception cref="HttpRequestException">Thrown when the OAuth provider returns an error.</exception>
    Task<TokenResponse> RefreshTokenAsync(
        Guid userId,
        string refreshToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes the user's access to the OAuth provider.
    /// This invalidates both access and refresh tokens.
    /// </summary>
    /// <param name="userId">The user ID whose access should be revoked.</param>
    /// <param name="accessToken">The access token to revoke.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="ArgumentException">Thrown when userId is empty or accessToken is null/empty.</exception>
    /// <exception cref="HttpRequestException">Thrown when the OAuth provider returns an error.</exception>
    Task RevokeAccessAsync(
        Guid userId,
        string accessToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates an OAuth state parameter.
    /// </summary>
    /// <param name="state">The state parameter to validate.</param>
    /// <param name="expectedUserId">The expected user ID from the state.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if the state is valid and not expired; otherwise, false.</returns>
    Task<bool> ValidateStateAsync(
        string state,
        Guid expectedUserId,
        CancellationToken cancellationToken = default);
}
