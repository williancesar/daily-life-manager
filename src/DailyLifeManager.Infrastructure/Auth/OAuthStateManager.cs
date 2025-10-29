using System.Security.Cryptography;
using DailyLifeManager.Core.Models.Auth;
using DailyLifeManager.Core.Models.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DailyLifeManager.Infrastructure.Auth;

/// <summary>
/// Manages OAuth state parameters for CSRF protection and PKCE flow.
/// Uses in-memory caching with automatic expiration.
/// </summary>
public sealed class OAuthStateManager
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<OAuthStateManager> _logger;
    private readonly OAuthSecurityConfig _securityConfig;

    /// <summary>
    /// Initializes a new instance of the <see cref="OAuthStateManager"/> class.
    /// </summary>
    /// <param name="cache">The memory cache for storing state data.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="oauthOptions">The OAuth configuration options.</param>
    public OAuthStateManager(
        IMemoryCache cache,
        ILogger<OAuthStateManager> logger,
        IOptions<OAuthOptions> oauthOptions)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _securityConfig = oauthOptions?.Value?.Security
            ?? throw new ArgumentNullException(nameof(oauthOptions));
    }

    /// <summary>
    /// Creates a new OAuth state parameter with associated data.
    /// The state is stored in cache with automatic expiration.
    /// </summary>
    /// <param name="userId">The user ID initiating the OAuth flow.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="codeVerifier">The PKCE code verifier.</param>
    /// <param name="redirectUri">The redirect URI for the OAuth flow.</param>
    /// <returns>A cryptographically secure random state string.</returns>
    public string CreateState(
        Guid userId,
        OAuthProvider provider,
        string codeVerifier,
        string redirectUri)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(codeVerifier))
        {
            throw new ArgumentNullException(nameof(codeVerifier));
        }

        if (string.IsNullOrWhiteSpace(redirectUri))
        {
            throw new ArgumentNullException(nameof(redirectUri));
        }

        // Generate a cryptographically secure random state
        var state = GenerateSecureState();

        var expirationTime = TimeSpan.FromMinutes(_securityConfig.StateExpirationMinutes);
        var expiresAt = DateTimeOffset.UtcNow.Add(expirationTime);

        var stateData = new OAuthStateData
        {
            UserId = userId,
            Provider = provider,
            CodeVerifier = codeVerifier,
            RedirectUri = redirectUri,
            ExpiresAt = expiresAt
        };

        // Store in cache with absolute expiration
        var cacheKey = GetCacheKey(state);
        _cache.Set(cacheKey, stateData, new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = expiresAt
        });

        _logger.LogDebug(
            "Created OAuth state for user {UserId}, provider {Provider}, expires at {ExpiresAt}",
            userId,
            provider,
            expiresAt);

        return state;
    }

    /// <summary>
    /// Validates an OAuth state parameter and retrieves associated data.
    /// The state is removed from cache after validation (one-time use).
    /// </summary>
    /// <param name="state">The state parameter to validate.</param>
    /// <param name="expectedUserId">The expected user ID.</param>
    /// <param name="expectedProvider">The expected OAuth provider.</param>
    /// <returns>The state data if valid; otherwise, null.</returns>
    public OAuthStateData? ValidateAndConsumeState(
        string state,
        Guid expectedUserId,
        OAuthProvider expectedProvider)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            _logger.LogWarning("State parameter is null or empty");
            return null;
        }

        var cacheKey = GetCacheKey(state);

        // Try to retrieve and remove the state data (one-time use)
        if (!_cache.TryGetValue<OAuthStateData>(cacheKey, out var stateData) || stateData == null)
        {
            _logger.LogWarning("State not found in cache or already consumed: {State}", state);
            return null;
        }

        // Remove from cache immediately (one-time use)
        _cache.Remove(cacheKey);

        // Validate the state data
        if (stateData.IsExpired)
        {
            _logger.LogWarning(
                "State has expired. Created: {CreatedAt}, Expired: {ExpiresAt}",
                stateData.CreatedAt,
                stateData.ExpiresAt);
            return null;
        }

        if (stateData.UserId != expectedUserId)
        {
            _logger.LogWarning(
                "User ID mismatch. Expected: {ExpectedUserId}, Actual: {ActualUserId}",
                expectedUserId,
                stateData.UserId);
            return null;
        }

        if (stateData.Provider != expectedProvider)
        {
            _logger.LogWarning(
                "Provider mismatch. Expected: {ExpectedProvider}, Actual: {ActualProvider}",
                expectedProvider,
                stateData.Provider);
            return null;
        }

        _logger.LogDebug(
            "Successfully validated and consumed state for user {UserId}, provider {Provider}",
            stateData.UserId,
            stateData.Provider);

        return stateData;
    }

    /// <summary>
    /// Retrieves state data without validation or consumption.
    /// Used to extract userId and provider from state before full validation.
    /// </summary>
    /// <param name="state">The state parameter to retrieve.</param>
    /// <returns>The state data if found; otherwise, null.</returns>
    public OAuthStateData? GetStateData(string state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return null;
        }

        var cacheKey = GetCacheKey(state);

        if (_cache.TryGetValue<OAuthStateData>(cacheKey, out var stateData))
        {
            return stateData;
        }

        return null;
    }

    /// <summary>
    /// Removes a state parameter from the cache without validation.
    /// Used for cleanup or error scenarios.
    /// </summary>
    /// <param name="state">The state parameter to remove.</param>
    public void RemoveState(string state)
    {
        if (!string.IsNullOrWhiteSpace(state))
        {
            var cacheKey = GetCacheKey(state);
            _cache.Remove(cacheKey);
            _logger.LogDebug("Removed state from cache: {State}", state);
        }
    }

    /// <summary>
    /// Generates a cryptographically secure random state string.
    /// </summary>
    /// <returns>A base64url-encoded random string (32 bytes = 256 bits).</returns>
    private static string GenerateSecureState()
    {
        var randomBytes = new byte[32]; // 256 bits
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);

        return Convert.ToBase64String(randomBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    /// <summary>
    /// Gets the cache key for a state parameter.
    /// </summary>
    /// <param name="state">The state parameter.</param>
    /// <returns>The cache key.</returns>
    private static string GetCacheKey(string state) => $"oauth_state:{state}";
}
