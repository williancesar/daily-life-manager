using System.Text.Json;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using DailyLifeManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services;

/// <summary>
/// Service for managing OAuth tokens including encryption, storage, retrieval, and automatic refresh.
/// </summary>
public sealed class TokenManager : ITokenManager
{
    private readonly DailyLifeManagerDbContext _context;
    private readonly IEncryptionService _encryptionService;
    private readonly IOAuthServiceFactory _oauthServiceFactory;
    private readonly ILogger<TokenManager> _logger;

    /// <summary>
    /// Token refresh window in minutes. Tokens expiring within this window will be refreshed.
    /// </summary>
    private const int RefreshWindowMinutes = 5;

    /// <summary>
    /// Initializes a new instance of the <see cref="TokenManager"/> class.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="encryptionService">The encryption service for securing tokens.</param>
    /// <param name="oauthServiceFactory">The OAuth service factory.</param>
    /// <param name="logger">The logger.</param>
    public TokenManager(
        DailyLifeManagerDbContext context,
        IEncryptionService encryptionService,
        IOAuthServiceFactory oauthServiceFactory,
        ILogger<TokenManager> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _encryptionService = encryptionService ?? throw new ArgumentNullException(nameof(encryptionService));
        _oauthServiceFactory = oauthServiceFactory ?? throw new ArgumentNullException(nameof(oauthServiceFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task StoreTokensAsync(
        Guid userId,
        OAuthProvider provider,
        TokenResponse tokenResponse,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenResponse);

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _logger.LogInformation(
            "Storing OAuth tokens for user {UserId}, provider {Provider}",
            userId,
            provider);

        try
        {
            // Encrypt tokens
            var encryptedAccessToken = _encryptionService.Encrypt(tokenResponse.AccessToken);
            var encryptedRefreshToken = tokenResponse.RefreshToken != null
                ? _encryptionService.Encrypt(tokenResponse.RefreshToken)
                : null;

            // Calculate expiration time
            var expiresAt = tokenResponse.IssuedAt.AddSeconds(tokenResponse.ExpiresIn);

            // Serialize scopes to JSON
            var scopesJson = JsonDocument.Parse(JsonSerializer.Serialize(tokenResponse.Scopes));

            // Check if token already exists
            var existingToken = await _context.OAuthTokens
                .FirstOrDefaultAsync(
                    t => t.UserId == userId && t.Provider == provider,
                    cancellationToken);

            if (existingToken != null)
            {
                // Update existing token
                existingToken.AccessTokenEncrypted = encryptedAccessToken;
                existingToken.RefreshTokenEncrypted = encryptedRefreshToken;
                existingToken.TokenExpiry = expiresAt;
                existingToken.Scopes = scopesJson;
                existingToken.IsValid = true;
                existingToken.ProviderUserId = tokenResponse.ProviderUserId;
                existingToken.UpdatedAt = DateTimeOffset.UtcNow;
                existingToken.LastError = null;

                _logger.LogDebug(
                    "Updated existing token for user {UserId}, provider {Provider}",
                    userId,
                    provider);
            }
            else
            {
                // Create new token
                var newToken = new OAuthToken
                {
                    UserId = userId,
                    Provider = provider,
                    AccessTokenEncrypted = encryptedAccessToken,
                    RefreshTokenEncrypted = encryptedRefreshToken,
                    TokenExpiry = expiresAt,
                    Scopes = scopesJson,
                    ProviderUserId = tokenResponse.ProviderUserId,
                    IsValid = true,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                };

                await _context.OAuthTokens.AddAsync(newToken, cancellationToken);

                _logger.LogDebug(
                    "Created new token for user {UserId}, provider {Provider}",
                    userId,
                    provider);
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Successfully stored OAuth tokens for user {UserId}, provider {Provider}, expires at {ExpiresAt}",
                userId,
                provider,
                expiresAt);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to store OAuth tokens for user {UserId}, provider {Provider}",
                userId,
                provider);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<OAuthToken?> GetValidTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        var token = await _context.OAuthTokens
            .FirstOrDefaultAsync(
                t => t.UserId == userId && t.Provider == provider && t.IsValid,
                cancellationToken);

        if (token == null)
        {
            _logger.LogDebug(
                "No token found for user {UserId}, provider {Provider}",
                userId,
                provider);
            return null;
        }

        // Check if token is expired
        if (token.IsExpired)
        {
            _logger.LogDebug(
                "Token is expired for user {UserId}, provider {Provider}",
                userId,
                provider);
            return null;
        }

        _logger.LogDebug(
            "Retrieved valid token for user {UserId}, provider {Provider}, expires at {ExpiresAt}",
            userId,
            provider,
            token.TokenExpiry);

        return token;
    }

    /// <inheritdoc/>
    public async Task<OAuthToken?> RefreshTokenIfNeededAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        var token = await _context.OAuthTokens
            .FirstOrDefaultAsync(
                t => t.UserId == userId && t.Provider == provider && t.IsValid,
                cancellationToken);

        if (token == null)
        {
            _logger.LogDebug(
                "No token found for user {UserId}, provider {Provider}",
                userId,
                provider);
            return null;
        }

        // Check if token needs refresh (within 5 minute window or already expired)
        if (!token.RequiresRefresh && !token.IsExpired)
        {
            _logger.LogDebug(
                "Token does not need refresh for user {UserId}, provider {Provider}",
                userId,
                provider);
            return token;
        }

        // Check if refresh token exists
        if (token.RefreshTokenEncrypted == null || token.RefreshTokenEncrypted.Length == 0)
        {
            _logger.LogWarning(
                "Token needs refresh but no refresh token available for user {UserId}, provider {Provider}",
                userId,
                provider);
            return null;
        }

        try
        {
            _logger.LogInformation(
                "Refreshing token for user {UserId}, provider {Provider}",
                userId,
                provider);

            // Decrypt refresh token
            var refreshToken = _encryptionService.Decrypt(token.RefreshTokenEncrypted);

            // Get OAuth service and refresh
            var oauthService = _oauthServiceFactory.GetService(provider);
            var newTokenResponse = await oauthService.RefreshTokenAsync(
                userId,
                refreshToken,
                cancellationToken);

            // Update token in database
            var encryptedAccessToken = _encryptionService.Encrypt(newTokenResponse.AccessToken);
            var encryptedRefreshToken = newTokenResponse.RefreshToken != null
                ? _encryptionService.Encrypt(newTokenResponse.RefreshToken)
                : token.RefreshTokenEncrypted; // Keep existing if no new refresh token

            var expiresAt = newTokenResponse.IssuedAt.AddSeconds(newTokenResponse.ExpiresIn);
            var scopesJson = JsonDocument.Parse(JsonSerializer.Serialize(newTokenResponse.Scopes));

            token.AccessTokenEncrypted = encryptedAccessToken;
            token.RefreshTokenEncrypted = encryptedRefreshToken;
            token.TokenExpiry = expiresAt;
            token.Scopes = scopesJson;
            token.ProviderUserId = newTokenResponse.ProviderUserId ?? token.ProviderUserId;
            token.MarkAsRefreshed();
            token.UpdatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Successfully refreshed token for user {UserId}, provider {Provider}, new expiry {ExpiresAt}",
                userId,
                provider,
                expiresAt);

            return token;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to refresh token for user {UserId}, provider {Provider}",
                userId,
                provider);

            // Mark token with error
            token.MarkAsInvalid($"Refresh failed: {ex.Message}");
            await _context.SaveChangesAsync(cancellationToken);

            return null;
        }
    }

    /// <inheritdoc/>
    public async Task DeleteTokensAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _logger.LogInformation(
            "Deleting tokens for user {UserId}, provider {Provider}",
            userId,
            provider);

        var token = await _context.OAuthTokens
            .FirstOrDefaultAsync(
                t => t.UserId == userId && t.Provider == provider,
                cancellationToken);

        if (token != null)
        {
            // Soft delete by marking as invalid
            token.IsValid = false;
            token.UpdatedAt = DateTimeOffset.UtcNow;
            token.LastError = "Token deleted by user";

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Successfully deleted tokens for user {UserId}, provider {Provider}",
                userId,
                provider);
        }
        else
        {
            _logger.LogDebug(
                "No token found to delete for user {UserId}, provider {Provider}",
                userId,
                provider);
        }
    }

    /// <inheritdoc/>
    public async Task<AuthStatusResponse> GetAuthStatusAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        var token = await _context.OAuthTokens
            .FirstOrDefaultAsync(
                t => t.UserId == userId && t.Provider == provider && t.IsValid,
                cancellationToken);

        if (token == null)
        {
            return new AuthStatusResponse
            {
                IsAuthenticated = false,
                Provider = provider,
                ExpiresAt = null,
                Scopes = Array.Empty<string>(),
                LastRefreshed = null,
                NeedsRefresh = false,
                ProviderUserId = null,
                RefreshCount = 0,
                LastError = null
            };
        }

        // Parse scopes from JSON
        string[] scopes = Array.Empty<string>();
        try
        {
            scopes = JsonSerializer.Deserialize<string[]>(token.Scopes.RootElement.GetRawText())
                ?? Array.Empty<string>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to parse scopes for user {UserId}, provider {Provider}",
                userId,
                provider);
        }

        return new AuthStatusResponse
        {
            IsAuthenticated = true,
            Provider = provider,
            ExpiresAt = token.TokenExpiry,
            Scopes = scopes,
            LastRefreshed = token.LastRefreshedAt,
            NeedsRefresh = token.RequiresRefresh,
            ProviderUserId = token.ProviderUserId,
            RefreshCount = token.RefreshCount,
            LastError = token.LastError
        };
    }

    /// <inheritdoc/>
    public async Task<string> DecryptAccessTokenAsync(
        OAuthToken token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);

        await Task.CompletedTask; // Make async

        try
        {
            return _encryptionService.Decrypt(token.AccessTokenEncrypted);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to decrypt access token for user {UserId}, provider {Provider}",
                token.UserId,
                token.Provider);
            throw new InvalidOperationException("Failed to decrypt access token", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<string?> DecryptRefreshTokenAsync(
        OAuthToken token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);

        await Task.CompletedTask; // Make async

        if (token.RefreshTokenEncrypted == null || token.RefreshTokenEncrypted.Length == 0)
        {
            return null;
        }

        try
        {
            return _encryptionService.Decrypt(token.RefreshTokenEncrypted);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to decrypt refresh token for user {UserId}, provider {Provider}",
                token.UserId,
                token.Provider);
            throw new InvalidOperationException("Failed to decrypt refresh token", ex);
        }
    }
}
