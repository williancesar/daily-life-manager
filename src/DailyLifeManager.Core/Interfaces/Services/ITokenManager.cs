using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Models.Auth;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Service interface for managing OAuth tokens in the database.
/// Handles token storage, retrieval, refresh, and validation.
/// </summary>
public interface ITokenManager
{
    /// <summary>
    /// Stores OAuth tokens securely in the database.
    /// Encrypts sensitive token data before storage.
    /// </summary>
    /// <param name="userId">The user ID who owns the tokens.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="tokenResponse">The token response from the OAuth provider.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="ArgumentNullException">Thrown when tokenResponse is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when encryption fails.</exception>
    Task StoreTokensAsync(
        Guid userId,
        OAuthProvider provider,
        TokenResponse tokenResponse,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a valid, non-expired access token for a user and provider.
    /// Returns null if no valid token exists.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The OAuth token if valid; otherwise, null.</returns>
    Task<OAuthToken?> GetValidTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a token and refreshes it if it's expired or expiring soon.
    /// Returns null if no token exists or refresh fails.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The OAuth token (refreshed if necessary); otherwise, null.</returns>
    Task<OAuthToken?> RefreshTokenIfNeededAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all tokens for a user and provider.
    /// Used when revoking access or during cleanup.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteTokensAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the current authentication status for a user and provider.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The authentication status response.</returns>
    Task<AuthStatusResponse> GetAuthStatusAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Decrypts and returns the access token string.
    /// </summary>
    /// <param name="token">The OAuth token entity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The decrypted access token.</returns>
    /// <exception cref="ArgumentNullException">Thrown when token is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when decryption fails.</exception>
    Task<string> DecryptAccessTokenAsync(
        OAuthToken token,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Decrypts and returns the refresh token string.
    /// </summary>
    /// <param name="token">The OAuth token entity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The decrypted refresh token, or null if no refresh token exists.</returns>
    /// <exception cref="ArgumentNullException">Thrown when token is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when decryption fails.</exception>
    Task<string?> DecryptRefreshTokenAsync(
        OAuthToken token,
        CancellationToken cancellationToken = default);
}
