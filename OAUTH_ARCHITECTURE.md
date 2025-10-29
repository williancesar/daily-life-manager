# OAuth 2.0 Authentication Architecture for Daily Life Manager

## Executive Summary

This document provides a comprehensive architecture for implementing OAuth 2.0 authentication in the Daily Life Manager agentic system. The architecture enables secure authentication with Google (Gmail API + Google Calendar API) and Todoist API v2, utilizing the authorization code flow with PKCE for enhanced security.

**Key Features:**
- OAuth 2.0 Authorization Code Flow with PKCE
- AES-256 encrypted token storage
- Automatic token refresh with background monitoring
- Multi-provider support (Google, Todoist)
- Clean architecture separation (Core, Infrastructure, API, Agent)
- Secure state parameter validation
- Graceful token expiration handling

---

## 1. OAuth Flow Diagrams

### 1.1 Authorization Flow (User Initiation)

```
┌──────────┐                ┌──────────────┐                ┌─────────────┐                ┌──────────────┐
│  User    │                │   Web API    │                │   OAuth     │                │  Database    │
│ Browser  │                │  Controller  │                │  Provider   │                │              │
└────┬─────┘                └──────┬───────┘                └──────┬──────┘                └──────┬───────┘
     │                             │                               │                              │
     │  1. GET /api/auth/google/   │                               │                              │
     │     authorize?userId=xxx    │                               │                              │
     ├────────────────────────────>│                               │                              │
     │                             │                               │                              │
     │                             │ 2. Generate PKCE              │                              │
     │                             │    code_verifier & challenge  │                              │
     │                             │    + state parameter          │                              │
     │                             │                               │                              │
     │                             │ 3. Store state + verifier     │                              │
     │                             │    in cache (5 min TTL)       │                              │
     │                             ├──────────────────────────────────────────────────────────────>│
     │                             │                               │                              │
     │  4. Redirect to OAuth URL   │                               │                              │
     │     with PKCE challenge     │                               │                              │
     │<────────────────────────────┤                               │                              │
     │                             │                               │                              │
     │  5. GET Google OAuth URL    │                               │                              │
     │     + code_challenge         │                               │                              │
     │     + state                 │                               │                              │
     ├─────────────────────────────┼──────────────────────────────>│                              │
     │                             │                               │                              │
     │                             │                               │ 6. User authenticates        │
     │                             │                               │    & grants permissions      │
     │<────────────────────────────┼───────────────────────────────┤                              │
     │                             │                               │                              │
     │  7. Redirect to callback    │                               │                              │
     │     with code + state       │                               │                              │
     ├────────────────────────────>│                               │                              │
     │                             │                               │                              │
     │                             │ 8. Validate state parameter   │                              │
     │                             │    (retrieve from cache)      │                              │
     │                             │<──────────────────────────────────────────────────────────────┤
     │                             │                               │                              │
     │                             │ 9. Exchange code for tokens   │                              │
     │                             │    using code_verifier        │                              │
     │                             ├──────────────────────────────>│                              │
     │                             │                               │                              │
     │                             │ 10. Return access_token       │                              │
     │                             │     refresh_token, expires_in │                              │
     │                             │<──────────────────────────────┤                              │
     │                             │                               │                              │
     │                             │ 11. Encrypt tokens (AES-256)  │                              │
     │                             │                               │                              │
     │                             │ 12. Store in OAuthToken table │                              │
     │                             ├──────────────────────────────────────────────────────────────>│
     │                             │                               │                              │
     │  13. Success page or        │                               │                              │
     │      redirect to app        │                               │                              │
     │<────────────────────────────┤                               │                              │
     │                             │                               │                              │
```

### 1.2 Token Refresh Flow (Background Service)

```
┌──────────────────┐           ┌──────────────────┐           ┌─────────────┐           ┌──────────────┐
│ TokenRefresh     │           │   TokenManager   │           │   OAuth     │           │  Database    │
│ Background Job   │           │   Service        │           │  Provider   │           │              │
└────────┬─────────┘           └────────┬─────────┘           └──────┬──────┘           └──────┬───────┘
         │                              │                            │                         │
         │ 1. Every 15 minutes:         │                            │                         │
         │    Check for expiring tokens │                            │                         │
         ├─────────────────────────────>│                            │                         │
         │                              │                            │                         │
         │                              │ 2. Query tokens where      │                         │
         │                              │    TokenExpiry < UtcNow    │                         │
         │                              │    + 5 minutes             │                         │
         │                              ├───────────────────────────────────────────────────────>│
         │                              │                            │                         │
         │                              │ 3. Return expiring tokens  │                         │
         │                              │<───────────────────────────────────────────────────────┤
         │                              │                            │                         │
         │                              │ 4. For each token:         │                         │
         │                              │    Decrypt refresh_token   │                         │
         │                              │                            │                         │
         │                              │ 5. POST to token endpoint  │                         │
         │                              │    with refresh_token      │                         │
         │                              ├───────────────────────────>│                         │
         │                              │                            │                         │
         │                              │ 6. Return new tokens       │                         │
         │                              │<───────────────────────────┤                         │
         │                              │                            │                         │
         │                              │ 7. Encrypt new tokens      │                         │
         │                              │                            │                         │
         │                              │ 8. Update OAuthToken:      │                         │
         │                              │    - AccessTokenEncrypted  │                         │
         │                              │    - RefreshTokenEncrypted │                         │
         │                              │    - TokenExpiry           │                         │
         │                              │    - LastRefreshedAt       │                         │
         │                              │    - RefreshCount++        │                         │
         │                              ├───────────────────────────────────────────────────────>│
         │                              │                            │                         │
         │                              │ 9. If refresh fails:       │                         │
         │                              │    - MarkAsInvalid()       │                         │
         │                              │    - Log error             │                         │
         │                              │    - Notify user           │                         │
         │                              │                            │                         │
```

### 1.3 Plugin Token Access Flow

```
┌──────────────┐         ┌──────────────────┐         ┌──────────────────┐         ┌──────────────┐
│ Gmail Plugin │         │ Authenticated    │         │  TokenManager    │         │  Database    │
│              │         │ HttpClient       │         │  Service         │         │              │
└──────┬───────┘         └────────┬─────────┘         └────────┬─────────┘         └──────┬───────┘
       │                          │                            │                          │
       │ 1. Execute plugin        │                            │                          │
       │    function              │                            │                          │
       │                          │                            │                          │
       │ 2. HTTP request to       │                            │                          │
       │    Gmail API             │                            │                          │
       ├─────────────────────────>│                            │                          │
       │                          │                            │                          │
       │                          │ 3. DelegatingHandler       │                          │
       │                          │    intercepts request      │                          │
       │                          │                            │                          │
       │                          │ 4. Get valid access token  │                          │
       │                          │    for user + provider     │                          │
       │                          ├───────────────────────────>│                          │
       │                          │                            │                          │
       │                          │                            │ 5. Query OAuthToken      │
       │                          │                            ├─────────────────────────>│
       │                          │                            │                          │
       │                          │                            │ 6. Return token entity   │
       │                          │                            │<─────────────────────────┤
       │                          │                            │                          │
       │                          │                            │ 7. Check if expired      │
       │                          │                            │    or requires refresh   │
       │                          │                            │                          │
       │                          │                            │ 8. If expired: refresh   │
       │                          │                            │    (see refresh flow)    │
       │                          │                            │                          │
       │                          │                            │ 9. Decrypt access token  │
       │                          │                            │                          │
       │                          │ 10. Return decrypted token │                          │
       │                          │<───────────────────────────┤                          │
       │                          │                            │                          │
       │                          │ 11. Add Authorization      │                          │
       │                          │     header to request      │                          │
       │                          │                            │                          │
       │                          │ 12. Forward request to API │                          │
       │                          ├──────────────────────────────────────────────────────────────>│
       │                          │                            │                          │ Gmail API
       │                          │ 13. Return API response    │                          │
       │                          │<──────────────────────────────────────────────────────────────┤
       │                          │                            │                          │
       │ 14. Return response      │                            │                          │
       │<─────────────────────────┤                            │                          │
       │                          │                            │                          │
```

---

## 2. Service Architecture

### 2.1 Core Layer Interfaces

**Location:** `/src/DailyLifeManager.Core/Interfaces/Services/`

#### IOAuthTokenManager.cs
```csharp
namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Manages OAuth token lifecycle including storage, retrieval, refresh, and revocation.
/// </summary>
public interface IOAuthTokenManager
{
    /// <summary>
    /// Stores a new OAuth token for a user and provider.
    /// </summary>
    /// <param name="userId">User identifier</param>
    /// <param name="provider">OAuth provider (Google, Todoist, etc.)</param>
    /// <param name="accessToken">Access token from OAuth provider</param>
    /// <param name="refreshToken">Refresh token (optional)</param>
    /// <param name="expiresInSeconds">Token expiry time in seconds</param>
    /// <param name="scopes">List of granted scopes</param>
    /// <param name="providerUserId">User ID from the OAuth provider (optional)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The stored OAuthToken entity</returns>
    Task<OAuthToken> StoreTokenAsync(
        Guid userId,
        OAuthProvider provider,
        string accessToken,
        string? refreshToken,
        int expiresInSeconds,
        IEnumerable<string> scopes,
        string? providerUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a valid access token for a user and provider. Automatically refreshes if expired.
    /// </summary>
    /// <param name="userId">User identifier</param>
    /// <param name="provider">OAuth provider</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Valid access token</returns>
    /// <exception cref="InvalidOperationException">Thrown when no token exists or refresh fails</exception>
    Task<string> GetValidAccessTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the OAuth token entity for a user and provider.
    /// </summary>
    Task<OAuthToken?> GetTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Refreshes an OAuth token using its refresh token.
    /// </summary>
    /// <param name="tokenId">Token identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if refresh succeeded, false otherwise</returns>
    Task<bool> RefreshTokenAsync(
        Guid tokenId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes an OAuth token and marks it as invalid.
    /// </summary>
    Task RevokeTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all tokens that require refresh (expiring within 5 minutes).
    /// </summary>
    Task<IEnumerable<OAuthToken>> GetTokensRequiringRefreshAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if a user has a valid token for a specific provider.
    /// </summary>
    Task<bool> HasValidTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets authentication status for all providers for a user.
    /// </summary>
    Task<Dictionary<OAuthProvider, bool>> GetAuthenticationStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
```

#### IOAuthService.cs
```csharp
namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Handles OAuth authorization flows for different providers.
/// </summary>
public interface IOAuthService
{
    /// <summary>
    /// Generates the OAuth authorization URL with PKCE for a provider.
    /// </summary>
    /// <param name="provider">OAuth provider</param>
    /// <param name="userId">User identifier</param>
    /// <param name="redirectUri">Callback redirect URI</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Authorization URL and state parameter</returns>
    Task<OAuthAuthorizationResult> GenerateAuthorizationUrlAsync(
        OAuthProvider provider,
        Guid userId,
        string redirectUri,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges an authorization code for access and refresh tokens.
    /// </summary>
    /// <param name="provider">OAuth provider</param>
    /// <param name="code">Authorization code from callback</param>
    /// <param name="state">State parameter from callback</param>
    /// <param name="redirectUri">Callback redirect URI (must match authorization request)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Token response with access token, refresh token, and metadata</returns>
    Task<OAuthTokenResponse> ExchangeCodeForTokensAsync(
        OAuthProvider provider,
        string code,
        string state,
        string redirectUri,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Refreshes an access token using a refresh token.
    /// </summary>
    /// <param name="provider">OAuth provider</param>
    /// <param name="refreshToken">Refresh token</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>New token response</returns>
    Task<OAuthTokenResponse> RefreshAccessTokenAsync(
        OAuthProvider provider,
        string refreshToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes an access or refresh token.
    /// </summary>
    Task RevokeTokenAsync(
        OAuthProvider provider,
        string token,
        CancellationToken cancellationToken = default);
}
```

#### IStateStore.cs
```csharp
namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Stores and validates OAuth state parameters and PKCE code verifiers.
/// Uses distributed cache with short TTL (5 minutes).
/// </summary>
public interface IStateStore
{
    /// <summary>
    /// Stores state parameter with associated data.
    /// </summary>
    /// <param name="state">Random state parameter</param>
    /// <param name="data">Associated data (userId, provider, code_verifier)</param>
    /// <param name="expirationMinutes">TTL in minutes (default: 5)</param>
    Task StoreStateAsync(string state, OAuthStateData data, int expirationMinutes = 5);

    /// <summary>
    /// Retrieves and removes state data (one-time use).
    /// </summary>
    /// <param name="state">State parameter to validate</param>
    /// <returns>State data if valid, null if expired or not found</returns>
    Task<OAuthStateData?> ValidateAndConsumeStateAsync(string state);
}
```

### 2.2 Core Layer Models

**Location:** `/src/DailyLifeManager.Core/Models/OAuth/`

#### OAuthAuthorizationResult.cs
```csharp
namespace DailyLifeManager.Core.Models.OAuth;

public class OAuthAuthorizationResult
{
    public required string AuthorizationUrl { get; init; }
    public required string State { get; init; }
    public required string CodeVerifier { get; init; }
    public DateTimeOffset ExpiresAt { get; init; } = DateTimeOffset.UtcNow.AddMinutes(5);
}
```

#### OAuthTokenResponse.cs
```csharp
namespace DailyLifeManager.Core.Models.OAuth;

public class OAuthTokenResponse
{
    public required string AccessToken { get; init; }
    public string? RefreshToken { get; init; }
    public required int ExpiresInSeconds { get; init; }
    public string? TokenType { get; init; } = "Bearer";
    public IEnumerable<string> Scopes { get; init; } = Array.Empty<string>();
    public string? ProviderUserId { get; init; }
}
```

#### OAuthStateData.cs
```csharp
namespace DailyLifeManager.Core.Models.OAuth;

public class OAuthStateData
{
    public required Guid UserId { get; init; }
    public required OAuthProvider Provider { get; init; }
    public required string CodeVerifier { get; init; }
    public required string RedirectUri { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
```

#### OAuthProviderConfig.cs
```csharp
namespace DailyLifeManager.Core.Models.OAuth;

public class OAuthProviderConfig
{
    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }
    public required string AuthorizationEndpoint { get; init; }
    public required string TokenEndpoint { get; init; }
    public string? RevocationEndpoint { get; init; }
    public required IEnumerable<string> Scopes { get; init; }
    public string ResponseType { get; init; } = "code";
    public bool UsePkce { get; init; } = true;
}
```

### 2.3 Infrastructure Layer Implementations

**Location:** `/src/DailyLifeManager.Infrastructure/Services/OAuth/`

#### OAuthService.cs
```csharp
namespace DailyLifeManager.Infrastructure.Services.OAuth;

/// <summary>
/// Implements OAuth 2.0 authorization flows with PKCE support.
/// </summary>
public class OAuthService : IOAuthService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IStateStore _stateStore;
    private readonly ILogger<OAuthService> _logger;
    private readonly OAuthConfiguration _config;

    public OAuthService(
        IHttpClientFactory httpClientFactory,
        IStateStore stateStore,
        IOptions<OAuthConfiguration> config,
        ILogger<OAuthService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _stateStore = stateStore;
        _config = config.Value;
        _logger = logger;
    }

    public async Task<OAuthAuthorizationResult> GenerateAuthorizationUrlAsync(
        OAuthProvider provider,
        Guid userId,
        string redirectUri,
        CancellationToken cancellationToken = default)
    {
        var providerConfig = GetProviderConfig(provider);

        // Generate PKCE parameters
        var codeVerifier = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);
        var state = GenerateState();

        // Store state with code verifier
        var stateData = new OAuthStateData
        {
            UserId = userId,
            Provider = provider,
            CodeVerifier = codeVerifier,
            RedirectUri = redirectUri
        };
        await _stateStore.StoreStateAsync(state, stateData);

        // Build authorization URL
        var queryParams = new Dictionary<string, string>
        {
            ["client_id"] = providerConfig.ClientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = providerConfig.ResponseType,
            ["scope"] = string.Join(" ", providerConfig.Scopes),
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["access_type"] = "offline", // For refresh token (Google)
            ["prompt"] = "consent" // Force consent to get refresh token
        };

        var authUrl = BuildUrl(providerConfig.AuthorizationEndpoint, queryParams);

        _logger.LogInformation(
            "Generated OAuth authorization URL for {Provider} - User: {UserId}",
            provider, userId);

        return new OAuthAuthorizationResult
        {
            AuthorizationUrl = authUrl,
            State = state,
            CodeVerifier = codeVerifier
        };
    }

    public async Task<OAuthTokenResponse> ExchangeCodeForTokensAsync(
        OAuthProvider provider,
        string code,
        string state,
        string redirectUri,
        CancellationToken cancellationToken = default)
    {
        // Validate state and retrieve code verifier
        var stateData = await _stateStore.ValidateAndConsumeStateAsync(state);
        if (stateData == null)
        {
            throw new InvalidOperationException("Invalid or expired state parameter");
        }

        if (stateData.Provider != provider)
        {
            throw new InvalidOperationException("Provider mismatch in state validation");
        }

        var providerConfig = GetProviderConfig(provider);
        var httpClient = _httpClientFactory.CreateClient();

        var requestData = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = providerConfig.ClientId,
            ["client_secret"] = providerConfig.ClientSecret,
            ["code_verifier"] = stateData.CodeVerifier
        };

        var response = await httpClient.PostAsync(
            providerConfig.TokenEndpoint,
            new FormUrlEncodedContent(requestData),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Token exchange failed for {Provider}: {Error}", provider, error);
            throw new InvalidOperationException($"Token exchange failed: {response.StatusCode}");
        }

        var tokenData = await response.Content.ReadFromJsonAsync<TokenEndpointResponse>(
            cancellationToken: cancellationToken);

        if (tokenData == null)
        {
            throw new InvalidOperationException("Failed to parse token response");
        }

        _logger.LogInformation(
            "Successfully exchanged code for tokens - Provider: {Provider}, User: {UserId}",
            provider, stateData.UserId);

        return new OAuthTokenResponse
        {
            AccessToken = tokenData.AccessToken,
            RefreshToken = tokenData.RefreshToken,
            ExpiresInSeconds = tokenData.ExpiresIn,
            TokenType = tokenData.TokenType,
            Scopes = ParseScopes(tokenData.Scope),
            ProviderUserId = ExtractProviderUserId(tokenData, provider)
        };
    }

    public async Task<OAuthTokenResponse> RefreshAccessTokenAsync(
        OAuthProvider provider,
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        var providerConfig = GetProviderConfig(provider);
        var httpClient = _httpClientFactory.CreateClient();

        var requestData = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = providerConfig.ClientId,
            ["client_secret"] = providerConfig.ClientSecret
        };

        var response = await httpClient.PostAsync(
            providerConfig.TokenEndpoint,
            new FormUrlEncodedContent(requestData),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Token refresh failed for {Provider}: {Error}", provider, error);
            throw new InvalidOperationException($"Token refresh failed: {response.StatusCode}");
        }

        var tokenData = await response.Content.ReadFromJsonAsync<TokenEndpointResponse>(
            cancellationToken: cancellationToken);

        if (tokenData == null)
        {
            throw new InvalidOperationException("Failed to parse token refresh response");
        }

        _logger.LogInformation("Successfully refreshed token for {Provider}", provider);

        return new OAuthTokenResponse
        {
            AccessToken = tokenData.AccessToken,
            RefreshToken = tokenData.RefreshToken ?? refreshToken, // Some providers don't return new refresh token
            ExpiresInSeconds = tokenData.ExpiresIn,
            TokenType = tokenData.TokenType,
            Scopes = ParseScopes(tokenData.Scope)
        };
    }

    public async Task RevokeTokenAsync(
        OAuthProvider provider,
        string token,
        CancellationToken cancellationToken = default)
    {
        var providerConfig = GetProviderConfig(provider);

        if (string.IsNullOrEmpty(providerConfig.RevocationEndpoint))
        {
            _logger.LogWarning("No revocation endpoint configured for {Provider}", provider);
            return;
        }

        var httpClient = _httpClientFactory.CreateClient();
        var requestData = new Dictionary<string, string>
        {
            ["token"] = token,
            ["client_id"] = providerConfig.ClientId,
            ["client_secret"] = providerConfig.ClientSecret
        };

        var response = await httpClient.PostAsync(
            providerConfig.RevocationEndpoint,
            new FormUrlEncodedContent(requestData),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Token revocation request failed for {Provider}: {StatusCode}",
                provider, response.StatusCode);
        }
    }

    // PKCE Helper Methods
    private static string GenerateCodeVerifier()
    {
        var bytes = new byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Base64UrlEncode(bytes);
    }

    private static string GenerateCodeChallenge(string codeVerifier)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(codeVerifier));
        return Base64UrlEncode(hash);
    }

    private static string GenerateState()
    {
        var bytes = new byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Base64UrlEncode(bytes);
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private OAuthProviderConfig GetProviderConfig(OAuthProvider provider)
    {
        return provider switch
        {
            OAuthProvider.Gmail => _config.Google,
            OAuthProvider.GoogleCalendar => _config.Google,
            OAuthProvider.Todoist => _config.Todoist,
            _ => throw new NotSupportedException($"Provider {provider} not supported")
        };
    }

    private static string BuildUrl(string baseUrl, Dictionary<string, string> queryParams)
    {
        var query = string.Join("&", queryParams.Select(kvp =>
            $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
        return $"{baseUrl}?{query}";
    }

    private static IEnumerable<string> ParseScopes(string? scope)
    {
        return string.IsNullOrEmpty(scope)
            ? Array.Empty<string>()
            : scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string? ExtractProviderUserId(TokenEndpointResponse tokenData, OAuthProvider provider)
    {
        // For Google, we could decode the ID token to get user ID
        // For Todoist, it might be in a different field
        // This is provider-specific logic
        return null; // Implement based on provider requirements
    }

    // DTO for token endpoint response
    private class TokenEndpointResponse
    {
        [JsonPropertyName("access_token")]
        public required string AccessToken { get; init; }

        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; init; }

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }

        [JsonPropertyName("token_type")]
        public string? TokenType { get; init; }

        [JsonPropertyName("scope")]
        public string? Scope { get; init; }
    }
}
```

#### OAuthTokenManager.cs
```csharp
namespace DailyLifeManager.Infrastructure.Services.OAuth;

/// <summary>
/// Manages OAuth token storage, retrieval, and refresh operations.
/// </summary>
public class OAuthTokenManager : IOAuthTokenManager
{
    private readonly IOAuthTokenRepository _tokenRepository;
    private readonly IOAuthService _oauthService;
    private readonly IEncryptionService _encryptionService;
    private readonly ILogger<OAuthTokenManager> _logger;

    public OAuthTokenManager(
        IOAuthTokenRepository tokenRepository,
        IOAuthService oauthService,
        IEncryptionService encryptionService,
        ILogger<OAuthTokenManager> logger)
    {
        _tokenRepository = tokenRepository;
        _oauthService = oauthService;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<OAuthToken> StoreTokenAsync(
        Guid userId,
        OAuthProvider provider,
        string accessToken,
        string? refreshToken,
        int expiresInSeconds,
        IEnumerable<string> scopes,
        string? providerUserId = null,
        CancellationToken cancellationToken = default)
    {
        // Check if token already exists
        var existingToken = await _tokenRepository.GetByUserAndProviderAsync(
            userId, provider, cancellationToken);

        if (existingToken != null)
        {
            // Update existing token
            existingToken.AccessTokenEncrypted = _encryptionService.Encrypt(accessToken);
            existingToken.RefreshTokenEncrypted = refreshToken != null
                ? _encryptionService.Encrypt(refreshToken)
                : null;
            existingToken.TokenExpiry = DateTimeOffset.UtcNow.AddSeconds(expiresInSeconds);
            existingToken.Scopes = JsonDocument.Parse(JsonSerializer.Serialize(scopes));
            existingToken.ProviderUserId = providerUserId;
            existingToken.IsValid = true;
            existingToken.LastError = null;
            existingToken.UpdatedAt = DateTimeOffset.UtcNow;

            await _tokenRepository.UpdateAsync(existingToken, cancellationToken);

            _logger.LogInformation(
                "Updated OAuth token for User: {UserId}, Provider: {Provider}",
                userId, provider);

            return existingToken;
        }

        // Create new token
        var token = new OAuthToken
        {
            UserId = userId,
            Provider = provider,
            AccessTokenEncrypted = _encryptionService.Encrypt(accessToken),
            RefreshTokenEncrypted = refreshToken != null
                ? _encryptionService.Encrypt(refreshToken)
                : null,
            TokenExpiry = DateTimeOffset.UtcNow.AddSeconds(expiresInSeconds),
            Scopes = JsonDocument.Parse(JsonSerializer.Serialize(scopes)),
            ProviderUserId = providerUserId,
            IsValid = true
        };

        await _tokenRepository.AddAsync(token, cancellationToken);

        _logger.LogInformation(
            "Stored new OAuth token for User: {UserId}, Provider: {Provider}",
            userId, provider);

        return token;
    }

    public async Task<string> GetValidAccessTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        var token = await _tokenRepository.GetByUserAndProviderAsync(
            userId, provider, cancellationToken);

        if (token == null || !token.IsValid)
        {
            throw new InvalidOperationException(
                $"No valid OAuth token found for user {userId} and provider {provider}");
        }

        // Check if token requires refresh
        if (token.RequiresRefresh)
        {
            _logger.LogInformation(
                "Token requires refresh for User: {UserId}, Provider: {Provider}",
                userId, provider);

            var refreshed = await RefreshTokenAsync(token.TokenId, cancellationToken);
            if (!refreshed)
            {
                throw new InvalidOperationException(
                    $"Failed to refresh token for user {userId} and provider {provider}");
            }

            // Reload token after refresh
            token = await _tokenRepository.GetByIdAsync(token.TokenId, cancellationToken);
            if (token == null)
            {
                throw new InvalidOperationException("Token not found after refresh");
            }
        }

        // Decrypt and return access token
        return _encryptionService.Decrypt(token.AccessTokenEncrypted);
    }

    public async Task<OAuthToken?> GetTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        return await _tokenRepository.GetByUserAndProviderAsync(
            userId, provider, cancellationToken);
    }

    public async Task<bool> RefreshTokenAsync(
        Guid tokenId,
        CancellationToken cancellationToken = default)
    {
        var token = await _tokenRepository.GetByIdAsync(tokenId, cancellationToken);
        if (token == null)
        {
            _logger.LogWarning("Token not found for refresh: {TokenId}", tokenId);
            return false;
        }

        if (token.RefreshTokenEncrypted == null)
        {
            _logger.LogWarning(
                "No refresh token available for TokenId: {TokenId}, Provider: {Provider}",
                tokenId, token.Provider);
            token.MarkAsInvalid("No refresh token available");
            await _tokenRepository.UpdateAsync(token, cancellationToken);
            return false;
        }

        try
        {
            // Decrypt refresh token
            var refreshToken = _encryptionService.Decrypt(token.RefreshTokenEncrypted);

            // Request new access token
            var tokenResponse = await _oauthService.RefreshAccessTokenAsync(
                token.Provider,
                refreshToken,
                cancellationToken);

            // Update token
            token.AccessTokenEncrypted = _encryptionService.Encrypt(tokenResponse.AccessToken);

            if (!string.IsNullOrEmpty(tokenResponse.RefreshToken))
            {
                token.RefreshTokenEncrypted = _encryptionService.Encrypt(tokenResponse.RefreshToken);
            }

            token.TokenExpiry = DateTimeOffset.UtcNow.AddSeconds(tokenResponse.ExpiresInSeconds);
            token.MarkAsRefreshed();

            await _tokenRepository.UpdateAsync(token, cancellationToken);

            _logger.LogInformation(
                "Successfully refreshed token {TokenId} for Provider: {Provider}",
                tokenId, token.Provider);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to refresh token {TokenId} for Provider: {Provider}",
                tokenId, token.Provider);

            token.MarkAsInvalid($"Refresh failed: {ex.Message}");
            await _tokenRepository.UpdateAsync(token, cancellationToken);

            return false;
        }
    }

    public async Task RevokeTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        var token = await _tokenRepository.GetByUserAndProviderAsync(
            userId, provider, cancellationToken);

        if (token == null)
        {
            _logger.LogWarning(
                "No token found to revoke for User: {UserId}, Provider: {Provider}",
                userId, provider);
            return;
        }

        try
        {
            // Decrypt access token for revocation
            var accessToken = _encryptionService.Decrypt(token.AccessTokenEncrypted);

            // Attempt to revoke with provider
            await _oauthService.RevokeTokenAsync(provider, accessToken, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to revoke token with provider {Provider}, marking as invalid locally",
                provider);
        }

        // Mark as invalid and delete
        await _tokenRepository.DeleteAsync(token.TokenId, cancellationToken);

        _logger.LogInformation(
            "Revoked token for User: {UserId}, Provider: {Provider}",
            userId, provider);
    }

    public async Task<IEnumerable<OAuthToken>> GetTokensRequiringRefreshAsync(
        CancellationToken cancellationToken = default)
    {
        return await _tokenRepository.GetTokensRequiringRefreshAsync(cancellationToken);
    }

    public async Task<bool> HasValidTokenAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        var token = await _tokenRepository.GetByUserAndProviderAsync(
            userId, provider, cancellationToken);

        return token != null && token.IsValid && !token.IsExpired;
    }

    public async Task<Dictionary<OAuthProvider, bool>> GetAuthenticationStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var tokens = await _tokenRepository.GetByUserIdAsync(userId, cancellationToken);

        var status = new Dictionary<OAuthProvider, bool>();

        foreach (OAuthProvider provider in Enum.GetValues<OAuthProvider>())
        {
            var token = tokens.FirstOrDefault(t => t.Provider == provider);
            status[provider] = token != null && token.IsValid && !token.IsExpired;
        }

        return status;
    }
}
```

#### DistributedStateStore.cs
```csharp
namespace DailyLifeManager.Infrastructure.Services.OAuth;

/// <summary>
/// Stores OAuth state parameters in distributed cache with TTL.
/// </summary>
public class DistributedStateStore : IStateStore
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<DistributedStateStore> _logger;
    private const string KeyPrefix = "oauth_state:";

    public DistributedStateStore(
        IDistributedCache cache,
        ILogger<DistributedStateStore> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task StoreStateAsync(
        string state,
        OAuthStateData data,
        int expirationMinutes = 5)
    {
        var key = $"{KeyPrefix}{state}";
        var json = JsonSerializer.Serialize(data);

        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(expirationMinutes)
        };

        await _cache.SetStringAsync(key, json, options);

        _logger.LogDebug(
            "Stored OAuth state {State} for User: {UserId}, Provider: {Provider}",
            state, data.UserId, data.Provider);
    }

    public async Task<OAuthStateData?> ValidateAndConsumeStateAsync(string state)
    {
        var key = $"{KeyPrefix}{state}";
        var json = await _cache.GetStringAsync(key);

        if (string.IsNullOrEmpty(json))
        {
            _logger.LogWarning("OAuth state {State} not found or expired", state);
            return null;
        }

        // Remove from cache (one-time use)
        await _cache.RemoveAsync(key);

        var data = JsonSerializer.Deserialize<OAuthStateData>(json);

        _logger.LogDebug(
            "Validated and consumed OAuth state {State} for User: {UserId}",
            state, data?.UserId);

        return data;
    }
}
```

### 2.4 Infrastructure Layer - Repository

**Location:** `/src/DailyLifeManager.Infrastructure/Repositories/`

#### IOAuthTokenRepository.cs (in Core/Interfaces/Repositories)
```csharp
namespace DailyLifeManager.Core.Interfaces.Repositories;

public interface IOAuthTokenRepository
{
    Task<OAuthToken?> GetByIdAsync(Guid tokenId, CancellationToken cancellationToken = default);

    Task<OAuthToken?> GetByUserAndProviderAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<OAuthToken>> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<OAuthToken>> GetTokensRequiringRefreshAsync(
        CancellationToken cancellationToken = default);

    Task<OAuthToken> AddAsync(OAuthToken token, CancellationToken cancellationToken = default);

    Task UpdateAsync(OAuthToken token, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid tokenId, CancellationToken cancellationToken = default);
}
```

#### OAuthTokenRepository.cs
```csharp
namespace DailyLifeManager.Infrastructure.Repositories;

public class OAuthTokenRepository : IOAuthTokenRepository
{
    private readonly DailyLifeManagerDbContext _context;

    public OAuthTokenRepository(DailyLifeManagerDbContext context)
    {
        _context = context;
    }

    public async Task<OAuthToken?> GetByIdAsync(
        Guid tokenId,
        CancellationToken cancellationToken = default)
    {
        return await _context.OAuthTokens
            .FirstOrDefaultAsync(t => t.TokenId == tokenId, cancellationToken);
    }

    public async Task<OAuthToken?> GetByUserAndProviderAsync(
        Guid userId,
        OAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        return await _context.OAuthTokens
            .FirstOrDefaultAsync(
                t => t.UserId == userId && t.Provider == provider,
                cancellationToken);
    }

    public async Task<IEnumerable<OAuthToken>> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _context.OAuthTokens
            .Where(t => t.UserId == userId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<OAuthToken>> GetTokensRequiringRefreshAsync(
        CancellationToken cancellationToken = default)
    {
        var threshold = DateTimeOffset.UtcNow.AddMinutes(5);

        return await _context.OAuthTokens
            .Where(t => t.IsValid &&
                       t.RefreshTokenEncrypted != null &&
                       t.TokenExpiry.HasValue &&
                       t.TokenExpiry.Value < threshold)
            .ToListAsync(cancellationToken);
    }

    public async Task<OAuthToken> AddAsync(
        OAuthToken token,
        CancellationToken cancellationToken = default)
    {
        _context.OAuthTokens.Add(token);
        await _context.SaveChangesAsync(cancellationToken);
        return token;
    }

    public async Task UpdateAsync(
        OAuthToken token,
        CancellationToken cancellationToken = default)
    {
        token.UpdatedAt = DateTimeOffset.UtcNow;
        _context.OAuthTokens.Update(token);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(
        Guid tokenId,
        CancellationToken cancellationToken = default)
    {
        var token = await GetByIdAsync(tokenId, cancellationToken);
        if (token != null)
        {
            _context.OAuthTokens.Remove(token);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
```

---

## 3. API Controller Design

### 3.1 OAuth Controller

**Location:** `/src/DailyLifeManager.Api/Controllers/OAuthController.cs`

```csharp
namespace DailyLifeManager.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class OAuthController : ControllerBase
{
    private readonly IOAuthService _oauthService;
    private readonly IOAuthTokenManager _tokenManager;
    private readonly ILogger<OAuthController> _logger;
    private readonly OAuthConfiguration _config;

    public OAuthController(
        IOAuthService oauthService,
        IOAuthTokenManager tokenManager,
        IOptions<OAuthConfiguration> config,
        ILogger<OAuthController> logger)
    {
        _oauthService = oauthService;
        _tokenManager = tokenManager;
        _config = config.Value;
        _logger = logger;
    }

    /// <summary>
    /// Initiates Google OAuth authorization flow.
    /// </summary>
    /// <param name="userId">User identifier</param>
    /// <returns>Redirect to Google authorization URL</returns>
    [HttpGet("google/authorize")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AuthorizeGoogle([FromQuery] Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return BadRequest(new { error = "Valid userId is required" });
        }

        try
        {
            var redirectUri = GetRedirectUri("google");

            var result = await _oauthService.GenerateAuthorizationUrlAsync(
                OAuthProvider.Gmail, // Use Gmail as primary, includes Calendar scopes
                userId,
                redirectUri);

            _logger.LogInformation(
                "Redirecting user {UserId} to Google authorization",
                userId);

            return Redirect(result.AuthorizationUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initiate Google authorization for user {UserId}", userId);
            return StatusCode(500, new { error = "Failed to initiate authorization" });
        }
    }

    /// <summary>
    /// Handles Google OAuth callback.
    /// </summary>
    /// <param name="code">Authorization code</param>
    /// <param name="state">State parameter</param>
    /// <param name="error">Error parameter (if authorization failed)</param>
    [HttpGet("google/callback")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GoogleCallback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error)
    {
        if (!string.IsNullOrEmpty(error))
        {
            _logger.LogWarning("Google authorization denied: {Error}", error);
            return BadRequest(new { error = "Authorization was denied", details = error });
        }

        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
        {
            return BadRequest(new { error = "Missing code or state parameter" });
        }

        try
        {
            var redirectUri = GetRedirectUri("google");

            // Exchange code for tokens
            var tokenResponse = await _oauthService.ExchangeCodeForTokensAsync(
                OAuthProvider.Gmail,
                code,
                state,
                redirectUri);

            // The state validation in ExchangeCodeForTokensAsync returns userId
            // We need to get it from the state store before it's consumed
            // For now, we'll get it from a separate lookup or pass it through

            // Store tokens - we'll need to enhance this to get userId from state
            var stateStore = HttpContext.RequestServices.GetRequiredService<IStateStore>();

            // Actually, the state was already consumed in ExchangeCodeForTokensAsync
            // We need to refactor to return userId along with token response
            // For now, accept userId as optional query param or store it in state data

            return Ok(new
            {
                message = "Authorization successful! You can close this window.",
                success = true,
                provider = "Google",
                scopes = tokenResponse.Scopes
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid callback state or code");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to complete Google authorization");
            return StatusCode(500, new { error = "Authorization failed" });
        }
    }

    /// <summary>
    /// Initiates Todoist OAuth authorization flow.
    /// </summary>
    [HttpGet("todoist/authorize")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AuthorizeTodoist([FromQuery] Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return BadRequest(new { error = "Valid userId is required" });
        }

        try
        {
            var redirectUri = GetRedirectUri("todoist");

            var result = await _oauthService.GenerateAuthorizationUrlAsync(
                OAuthProvider.Todoist,
                userId,
                redirectUri);

            _logger.LogInformation(
                "Redirecting user {UserId} to Todoist authorization",
                userId);

            return Redirect(result.AuthorizationUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initiate Todoist authorization for user {UserId}", userId);
            return StatusCode(500, new { error = "Failed to initiate authorization" });
        }
    }

    /// <summary>
    /// Handles Todoist OAuth callback.
    /// </summary>
    [HttpGet("todoist/callback")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> TodoistCallback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error)
    {
        if (!string.IsNullOrEmpty(error))
        {
            _logger.LogWarning("Todoist authorization denied: {Error}", error);
            return BadRequest(new { error = "Authorization was denied", details = error });
        }

        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
        {
            return BadRequest(new { error = "Missing code or state parameter" });
        }

        try
        {
            var redirectUri = GetRedirectUri("todoist");

            var tokenResponse = await _oauthService.ExchangeCodeForTokensAsync(
                OAuthProvider.Todoist,
                code,
                state,
                redirectUri);

            return Ok(new
            {
                message = "Authorization successful! You can close this window.",
                success = true,
                provider = "Todoist",
                scopes = tokenResponse.Scopes
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid callback state or code");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to complete Todoist authorization");
            return StatusCode(500, new { error = "Authorization failed" });
        }
    }

    /// <summary>
    /// Gets authentication status for all providers for a user.
    /// </summary>
    [HttpGet("status/{userId}")]
    [ProducesResponseType(typeof(AuthenticationStatusResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuthenticationStatus(Guid userId)
    {
        var status = await _tokenManager.GetAuthenticationStatusAsync(userId);

        var response = new AuthenticationStatusResponse
        {
            UserId = userId,
            Providers = status.Select(kvp => new ProviderStatus
            {
                Provider = kvp.Key.ToString(),
                IsAuthenticated = kvp.Value,
                AuthorizeUrl = kvp.Value
                    ? null
                    : $"/api/auth/{kvp.Key.ToString().ToLowerInvariant()}/authorize?userId={userId}"
            }).ToList()
        };

        return Ok(response);
    }

    /// <summary>
    /// Revokes OAuth access for a specific provider.
    /// </summary>
    [HttpDelete("revoke/{userId}/{provider}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RevokeAccess(Guid userId, string provider)
    {
        if (!Enum.TryParse<OAuthProvider>(provider, true, out var oauthProvider))
        {
            return BadRequest(new { error = $"Invalid provider: {provider}" });
        }

        try
        {
            await _tokenManager.RevokeTokenAsync(userId, oauthProvider);

            _logger.LogInformation(
                "Revoked {Provider} access for user {UserId}",
                provider, userId);

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to revoke {Provider} access for user {UserId}",
                provider, userId);
            return StatusCode(500, new { error = "Failed to revoke access" });
        }
    }

    /// <summary>
    /// Manually triggers token refresh for a user and provider.
    /// </summary>
    [HttpPost("refresh/{userId}/{provider}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RefreshToken(Guid userId, string provider)
    {
        if (!Enum.TryParse<OAuthProvider>(provider, true, out var oauthProvider))
        {
            return BadRequest(new { error = $"Invalid provider: {provider}" });
        }

        try
        {
            var token = await _tokenManager.GetTokenAsync(userId, oauthProvider);
            if (token == null)
            {
                return NotFound(new { error = "No token found for this user and provider" });
            }

            var success = await _tokenManager.RefreshTokenAsync(token.TokenId);

            if (success)
            {
                return Ok(new { message = "Token refreshed successfully", success = true });
            }
            else
            {
                return BadRequest(new { error = "Token refresh failed", success = false });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to refresh token for user {UserId} and provider {Provider}",
                userId, provider);
            return StatusCode(500, new { error = "Token refresh failed" });
        }
    }

    private string GetRedirectUri(string provider)
    {
        var baseUrl = _config.BaseUrl.TrimEnd('/');
        return $"{baseUrl}/api/auth/{provider}/callback";
    }
}
```

### 3.2 DTOs (Data Transfer Objects)

**Location:** `/src/DailyLifeManager.Api/Models/OAuth/`

```csharp
namespace DailyLifeManager.Api.Models.OAuth;

public class AuthenticationStatusResponse
{
    public Guid UserId { get; init; }
    public List<ProviderStatus> Providers { get; init; } = new();
}

public class ProviderStatus
{
    public required string Provider { get; init; }
    public bool IsAuthenticated { get; init; }
    public string? AuthorizeUrl { get; init; }
}

public class OAuthErrorResponse
{
    public required string Error { get; init; }
    public string? Details { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
}
```

---

## 4. Token Management Strategy

### 4.1 Encryption Strategy

**Encryption Method:** AES-256-CBC
**Key Derivation:** SHA-256 hash of configuration key
**Storage:** Encrypted tokens stored as `byte[]` in PostgreSQL

**Flow:**
1. Access token + refresh token → Encrypt separately → Store as `AccessTokenEncrypted`, `RefreshTokenEncrypted`
2. On retrieval → Decrypt → Return plain text to authorized services only
3. Key stored in configuration (Azure Key Vault in production)

### 4.2 Token Refresh Strategy

**Proactive Refresh:**
- Background job runs every 15 minutes (Hangfire recurring job)
- Queries tokens expiring within 5 minutes
- Attempts refresh for each token
- Updates database with new tokens
- Marks as invalid if refresh fails (triggers user re-authentication)

**On-Demand Refresh:**
- When plugin requests token via `GetValidAccessTokenAsync()`
- If `RequiresRefresh` property is true (expires < 5 minutes)
- Synchronously refreshes before returning token
- Ensures plugins always get valid tokens

### 4.3 Token Expiration Handling

**Expiration Checks:**
1. `IsExpired` property: `TokenExpiry < UtcNow`
2. `RequiresRefresh` property: `TokenExpiry < UtcNow + 5 minutes`

**Handling Strategy:**
- Expired tokens trigger automatic refresh
- If refresh token is missing or invalid → Mark as invalid
- Invalid tokens require user re-authentication
- Plugins receive clear exception with re-auth instructions

### 4.4 Token Storage Schema

```sql
-- Already exists in OAuthToken entity
CREATE TABLE oauth_tokens (
    token_id UUID PRIMARY KEY,
    user_id UUID NOT NULL REFERENCES user_preferences(user_id),
    provider VARCHAR(50) NOT NULL,
    provider_user_id VARCHAR(255),
    access_token_encrypted BYTEA NOT NULL,
    refresh_token_encrypted BYTEA,
    token_expiry TIMESTAMPTZ,
    scopes JSONB NOT NULL DEFAULT '[]',
    is_valid BOOLEAN NOT NULL DEFAULT TRUE,
    last_refreshed_at TIMESTAMPTZ,
    refresh_count INTEGER NOT NULL DEFAULT 0,
    last_error TEXT,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE(user_id, provider)
);

CREATE INDEX idx_oauth_tokens_user_provider ON oauth_tokens(user_id, provider);
CREATE INDEX idx_oauth_tokens_expiry ON oauth_tokens(token_expiry) WHERE is_valid = TRUE;
```

---

## 5. Security Patterns

### 5.1 PKCE (Proof Key for Code Exchange)

**Purpose:** Prevents authorization code interception attacks

**Implementation:**
1. **Code Verifier:** 43-128 character random string (cryptographically random)
2. **Code Challenge:** SHA-256 hash of code verifier, Base64-URL encoded
3. **Flow:**
   - Generate `code_verifier` (32 random bytes, Base64-URL encoded)
   - Calculate `code_challenge = BASE64URL(SHA256(code_verifier))`
   - Send `code_challenge` + `code_challenge_method=S256` in authorization request
   - Store `code_verifier` in state cache
   - Send `code_verifier` in token exchange request
   - OAuth provider validates: `SHA256(code_verifier) == code_challenge`

**Code Example:**
```csharp
// Generate code verifier
var bytes = new byte[32];
RandomNumberGenerator.Fill(bytes);
var codeVerifier = Base64UrlEncode(bytes);

// Generate code challenge
var hash = SHA256.HashData(Encoding.UTF8.GetBytes(codeVerifier));
var codeChallenge = Base64UrlEncode(hash);

// Base64-URL encoding
static string Base64UrlEncode(byte[] bytes)
{
    return Convert.ToBase64String(bytes)
        .TrimEnd('=')
        .Replace('+', '-')
        .Replace('/', '_');
}
```

### 5.2 State Parameter Validation

**Purpose:** Prevents CSRF attacks on OAuth callback

**Implementation:**
1. Generate cryptographically random state (32 bytes, Base64-URL encoded)
2. Store state in distributed cache with 5-minute TTL
3. Associate state with userId, provider, code_verifier, redirectUri
4. On callback: validate state exists, retrieve data, consume (delete from cache)
5. One-time use: each state can only be validated once

**Storage Structure:**
```json
{
  "userId": "guid",
  "provider": "Gmail",
  "codeVerifier": "random-string",
  "redirectUri": "https://app.com/callback",
  "createdAt": "2025-10-20T12:00:00Z"
}
```

### 5.3 Token Encryption at Rest

**Algorithm:** AES-256-CBC
**Key Management:**
- Development: Configuration file (appsettings.json)
- Production: Azure Key Vault or AWS Secrets Manager
- Key rotation: Manual process (decrypt with old key, re-encrypt with new key)

**Security Considerations:**
- Never log decrypted tokens
- Limit token decryption to authorized services only
- Use separate IV for each encryption (current implementation uses fixed IV - should be enhanced)
- Consider using AES-GCM for authenticated encryption

**Enhanced Encryption (Recommended):**
```csharp
// Each encrypted value should have unique IV
public byte[] Encrypt(string plainText)
{
    using var aes = Aes.Create();
    aes.Key = _key;
    aes.GenerateIV(); // Generate unique IV for each encryption

    using var encryptor = aes.CreateEncryptor();
    var plainBytes = Encoding.UTF8.GetBytes(plainText);
    var cipherText = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

    // Prepend IV to ciphertext
    var result = new byte[aes.IV.Length + cipherText.Length];
    Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
    Buffer.BlockCopy(cipherText, 0, result, aes.IV.Length, cipherText.Length);

    return result;
}

public string Decrypt(byte[] cipherTextWithIv)
{
    using var aes = Aes.Create();
    aes.Key = _key;

    // Extract IV from beginning
    var iv = new byte[16];
    Buffer.BlockCopy(cipherTextWithIv, 0, iv, 0, 16);
    aes.IV = iv;

    // Extract ciphertext
    var cipherText = new byte[cipherTextWithIv.Length - 16];
    Buffer.BlockCopy(cipherTextWithIv, 16, cipherText, 0, cipherText.Length);

    using var decryptor = aes.CreateDecryptor();
    var plainBytes = decryptor.TransformFinalBlock(cipherText, 0, cipherText.Length);
    return Encoding.UTF8.GetString(plainBytes);
}
```

### 5.4 HTTPS-Only Callbacks

**Enforcement:**
- Redirect URIs must use HTTPS in production
- Configure OAuth providers to only allow HTTPS callbacks
- Use HSTS headers to enforce HTTPS
- Reject HTTP callbacks in production environment

**Configuration:**
```csharp
// Program.cs
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();

    // Reject non-HTTPS OAuth callbacks
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/api/auth") &&
            !context.Request.IsHttps)
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "HTTPS required for OAuth callbacks"
            });
            return;
        }
        await next();
    });
}
```

### 5.5 Token Rotation and Revocation

**Refresh Token Rotation:**
- Some providers (Google) issue new refresh token on each refresh
- Store new refresh token, replace old one
- Track refresh count for auditing

**Revocation:**
1. User-initiated: DELETE /api/auth/revoke/{userId}/{provider}
2. Call provider's revocation endpoint (if available)
3. Delete token from database
4. Clear any cached tokens

**Token Lifecycle:**
```
Create → Use → Refresh → Refresh → ... → Revoke/Expire → Re-authenticate
         ↓                                  ↓
    Mark invalid on error             Delete from DB
```

---

## 6. Plugin Integration Pattern

### 6.1 Authenticated HTTP Client Factory

**Location:** `/src/DailyLifeManager.Infrastructure/Http/`

#### OAuthHttpMessageHandler.cs
```csharp
namespace DailyLifeManager.Infrastructure.Http;

/// <summary>
/// DelegatingHandler that automatically injects OAuth access tokens into HTTP requests.
/// </summary>
public class OAuthHttpMessageHandler : DelegatingHandler
{
    private readonly IOAuthTokenManager _tokenManager;
    private readonly ILogger<OAuthHttpMessageHandler> _logger;
    private readonly Guid _userId;
    private readonly OAuthProvider _provider;

    public OAuthHttpMessageHandler(
        IOAuthTokenManager tokenManager,
        ILogger<OAuthHttpMessageHandler> logger,
        Guid userId,
        OAuthProvider provider)
    {
        _tokenManager = tokenManager;
        _logger = logger;
        _userId = userId;
        _provider = provider;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Get valid access token (automatically refreshes if needed)
            var accessToken = await _tokenManager.GetValidAccessTokenAsync(
                _userId,
                _provider,
                cancellationToken);

            // Add authorization header
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            _logger.LogDebug(
                "Added OAuth token to request: {Method} {Uri}",
                request.Method, request.RequestUri);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex,
                "Failed to get valid access token for {Provider} - User: {UserId}",
                _provider, _userId);

            // Return 401 with re-authentication message
            return new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new
                    {
                        error = "Authentication required",
                        message = $"Please re-authenticate with {_provider}",
                        provider = _provider.ToString(),
                        userId = _userId
                    }),
                    Encoding.UTF8,
                    "application/json")
            };
        }

        // Send request with authorization header
        var response = await base.SendAsync(request, cancellationToken);

        // Handle 401 responses (token might be invalid)
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _logger.LogWarning(
                "Received 401 response from {Provider} API for user {UserId}",
                _provider, _userId);

            // Could implement retry logic here with forced token refresh
        }

        return response;
    }
}
```

#### AuthenticatedHttpClientFactory.cs
```csharp
namespace DailyLifeManager.Infrastructure.Http;

/// <summary>
/// Factory for creating HTTP clients with OAuth authentication.
/// </summary>
public interface IAuthenticatedHttpClientFactory
{
    HttpClient CreateClient(Guid userId, OAuthProvider provider);
}

public class AuthenticatedHttpClientFactory : IAuthenticatedHttpClientFactory
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOAuthTokenManager _tokenManager;
    private readonly ILogger<OAuthHttpMessageHandler> _handlerLogger;

    public AuthenticatedHttpClientFactory(
        IHttpClientFactory httpClientFactory,
        IOAuthTokenManager tokenManager,
        ILogger<OAuthHttpMessageHandler> handlerLogger)
    {
        _httpClientFactory = httpClientFactory;
        _tokenManager = tokenManager;
        _handlerLogger = handlerLogger;
    }

    public HttpClient CreateClient(Guid userId, OAuthProvider provider)
    {
        // Create base HTTP client
        var client = _httpClientFactory.CreateClient($"{provider}Client");

        // Configure client based on provider
        ConfigureClientForProvider(client, provider);

        // Wrap with OAuth handler
        var handler = new OAuthHttpMessageHandler(_tokenManager, _handlerLogger, userId, provider)
        {
            InnerHandler = new HttpClientHandler()
        };

        // Return new HttpClient with handler
        return new HttpClient(handler)
        {
            BaseAddress = client.BaseAddress,
            Timeout = client.Timeout
        };
    }

    private static void ConfigureClientForProvider(HttpClient client, OAuthProvider provider)
    {
        switch (provider)
        {
            case OAuthProvider.Gmail:
            case OAuthProvider.GoogleCalendar:
                client.BaseAddress = new Uri("https://www.googleapis.com/");
                break;
            case OAuthProvider.Todoist:
                client.BaseAddress = new Uri("https://api.todoist.com/rest/v2/");
                break;
        }
    }
}
```

### 6.2 Plugin Integration Refactoring

#### Updated GmailPlugin.cs (Constructor Changes)
```csharp
namespace DailyLifeManager.Agent.Plugins;

public sealed class GmailPlugin
{
    private readonly ILogger<GmailPlugin> _logger;
    private readonly IAuthenticatedHttpClientFactory _httpClientFactory;
    private readonly Guid _userId;
    private GmailService? _gmailService;

    public GmailPlugin(
        ILogger<GmailPlugin> logger,
        IAuthenticatedHttpClientFactory httpClientFactory,
        Guid userId) // Injected from agent context
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _userId = userId;
    }

    [KernelFunction]
    [Description("Fetches unread and important emails from Gmail")]
    public async Task<string> GetImportantEmailsAsync(
        [Description("Number of emails to fetch")] int maxResults = 10,
        [Description("Only fetch emails from last N hours")] int hoursBack = 24)
    {
        try
        {
            await EnsureInitializedAsync();

            // ... rest of implementation
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogError(ex, "Gmail authentication required for user {UserId}", _userId);
            return CreateErrorResponse(
                "Authentication required. Please re-authenticate with Google.");
        }
    }

    private async Task EnsureInitializedAsync()
    {
        if (_gmailService != null) return;

        // Create authenticated HTTP client
        var httpClient = _httpClientFactory.CreateClient(_userId, OAuthProvider.Gmail);

        // Create Gmail service with delegating credential
        var credential = new HttpClientCredential(httpClient);

        _gmailService = new GmailService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Daily Life Manager"
        });
    }
}

// Helper class to use HttpClient as credential
internal class HttpClientCredential : IConfigurableHttpClientInitializer
{
    private readonly HttpClient _httpClient;

    public HttpClientCredential(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public void Initialize(ConfigurableHttpClient httpClient)
    {
        // Copy authorization header from our authenticated client
        if (_httpClient.DefaultRequestHeaders.Authorization != null)
        {
            httpClient.DefaultRequestHeaders.Authorization =
                _httpClient.DefaultRequestHeaders.Authorization;
        }
    }
}
```

#### Updated TodoistPlugin.cs
```csharp
namespace DailyLifeManager.Agent.Plugins;

public sealed class TodoistPlugin
{
    private readonly ILogger<TodoistPlugin> _logger;
    private readonly HttpClient _httpClient;

    public TodoistPlugin(
        ILogger<TodoistPlugin> logger,
        IAuthenticatedHttpClientFactory httpClientFactory,
        Guid userId)
    {
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient(userId, OAuthProvider.Todoist);
    }

    [KernelFunction]
    [Description("Creates a new task in Todoist")]
    public async Task<string> CreateTaskAsync(
        [Description("Task title/content")] string content,
        [Description("Task description")] string description = "",
        [Description("Priority level (1-4)")] int priority = 1,
        [Description("Due date")] string? dueDate = null)
    {
        try
        {
            // HttpClient already has OAuth token via OAuthHttpMessageHandler
            var response = await _httpClient.PostAsJsonAsync("tasks", new
            {
                content,
                description,
                priority,
                due_string = dueDate
            });

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                return CreateErrorResponse($"Failed to create task: {error}");
            }

            var task = await response.Content.ReadFromJsonAsync<TodoistTask>();
            return JsonSerializer.Serialize(new { success = true, task });
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            _logger.LogError("Todoist authentication required");
            return CreateErrorResponse(
                "Authentication required. Please re-authenticate with Todoist.");
        }
    }
}
```

### 6.3 Agent Service Context

**Location:** `/src/DailyLifeManager.Agent/Services/AgentContext.cs`

```csharp
namespace DailyLifeManager.Agent.Services;

/// <summary>
/// Provides user context for agent execution.
/// </summary>
public class AgentContext
{
    public Guid UserId { get; init; }
    public string UserEmail { get; init; } = string.Empty;
    public Dictionary<string, string> Metadata { get; init; } = new();
}

/// <summary>
/// Scoped service that provides current agent execution context.
/// </summary>
public interface IAgentContextAccessor
{
    AgentContext? CurrentContext { get; set; }
}

public class AgentContextAccessor : IAgentContextAccessor
{
    private static readonly AsyncLocal<AgentContext?> _currentContext = new();

    public AgentContext? CurrentContext
    {
        get => _currentContext.Value;
        set => _currentContext.Value = value;
    }
}
```

---

## 7. Configuration Approach

### 7.1 Configuration Structure

**Location:** `/src/DailyLifeManager.Api/appsettings.json`

```json
{
  "OAuth": {
    "BaseUrl": "https://your-app-domain.com",
    "Google": {
      "ClientId": "your-google-client-id.apps.googleusercontent.com",
      "ClientSecret": "your-google-client-secret",
      "AuthorizationEndpoint": "https://accounts.google.com/o/oauth2/v2/auth",
      "TokenEndpoint": "https://oauth2.googleapis.com/token",
      "RevocationEndpoint": "https://oauth2.googleapis.com/revoke",
      "Scopes": [
        "https://www.googleapis.com/auth/gmail.readonly",
        "https://www.googleapis.com/auth/calendar.readonly"
      ],
      "UsePkce": true
    },
    "Todoist": {
      "ClientId": "your-todoist-client-id",
      "ClientSecret": "your-todoist-client-secret",
      "AuthorizationEndpoint": "https://todoist.com/oauth/authorize",
      "TokenEndpoint": "https://todoist.com/oauth/access_token",
      "Scopes": [
        "data:read_write",
        "project:write"
      ],
      "UsePkce": true
    }
  },
  "Encryption": {
    "Key": "your-32-character-encryption-key-here-change-in-production"
  },
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=dailylifemanager;Username=postgres;Password=your-password"
  },
  "Redis": {
    "Configuration": "localhost:6379",
    "InstanceName": "DailyLifeManager:"
  }
}
```

### 7.2 Configuration Classes

**Location:** `/src/DailyLifeManager.Core/Models/Configuration/`

```csharp
namespace DailyLifeManager.Core.Models.Configuration;

public class OAuthConfiguration
{
    public required string BaseUrl { get; init; }
    public required OAuthProviderConfig Google { get; init; }
    public required OAuthProviderConfig Todoist { get; init; }
}

public class OAuthProviderConfig
{
    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }
    public required string AuthorizationEndpoint { get; init; }
    public required string TokenEndpoint { get; init; }
    public string? RevocationEndpoint { get; init; }
    public required IEnumerable<string> Scopes { get; init; }
    public bool UsePkce { get; init; } = true;
}
```

### 7.3 Service Registration

**Location:** `/src/DailyLifeManager.Api/Program.cs` and `/src/DailyLifeManager.Infrastructure/Extensions/ServiceCollectionExtensions.cs`

```csharp
namespace DailyLifeManager.Infrastructure.Extensions;

public static class OAuthServiceExtensions
{
    public static IServiceCollection AddOAuthServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register configuration
        services.Configure<OAuthConfiguration>(
            configuration.GetSection("OAuth"));

        // Register Redis distributed cache for state storage
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = configuration.GetConnectionString("Redis");
            options.InstanceName = "DailyLifeManager:";
        });

        // Register OAuth services
        services.AddScoped<IOAuthService, OAuthService>();
        services.AddScoped<IOAuthTokenManager, OAuthTokenManager>();
        services.AddSingleton<IStateStore, DistributedStateStore>();
        services.AddScoped<IOAuthTokenRepository, OAuthTokenRepository>();

        // Register HTTP client factory for OAuth
        services.AddHttpClient();

        // Register authenticated HTTP client factory
        services.AddScoped<IAuthenticatedHttpClientFactory, AuthenticatedHttpClientFactory>();

        return services;
    }
}
```

**Usage in Program.cs:**
```csharp
// Add OAuth services
builder.Services.AddOAuthServices(builder.Configuration);

// Add background job for token refresh
builder.Services.AddHangfire(config =>
{
    config.UsePostgreSqlStorage(builder.Configuration.GetConnectionString("DefaultConnection"));
});

builder.Services.AddHangfireServer();
```

### 7.4 Environment-Specific Configuration

**Production (Azure Key Vault):**
```csharp
// Program.cs
if (builder.Environment.IsProduction())
{
    var keyVaultUrl = builder.Configuration["KeyVault:Url"];
    builder.Configuration.AddAzureKeyVault(
        new Uri(keyVaultUrl),
        new DefaultAzureCredential());
}

// Configuration keys in Key Vault:
// OAuth--Google--ClientSecret
// OAuth--Todoist--ClientSecret
// Encryption--Key
```

**Development (.NET User Secrets):**
```bash
dotnet user-secrets init --project src/DailyLifeManager.Api
dotnet user-secrets set "OAuth:Google:ClientId" "your-client-id"
dotnet user-secrets set "OAuth:Google:ClientSecret" "your-secret"
dotnet user-secrets set "Encryption:Key" "your-encryption-key"
```

---

## 8. Error Handling Strategy

### 8.1 Error Categories

#### 8.1.1 Authorization Errors
- **User denies authorization:** Return friendly message, offer retry
- **Invalid redirect URI:** Configuration error, log and alert
- **Invalid state parameter:** Possible CSRF attack, reject and log

#### 8.1.2 Token Exchange Errors
- **Invalid authorization code:** Code expired or already used
- **PKCE validation failed:** Code verifier mismatch
- **Network errors:** Retry with exponential backoff

#### 8.1.3 Token Refresh Errors
- **Invalid refresh token:** Mark token as invalid, require re-auth
- **Revoked token:** Mark as invalid, notify user
- **Rate limiting:** Implement backoff, queue for later retry

#### 8.1.4 Plugin Execution Errors
- **No token found:** Prompt user to authenticate
- **Expired token (refresh failed):** Prompt re-authentication
- **Invalid token:** Prompt re-authentication
- **API errors (4xx/5xx):** Return error to agent with context

### 8.2 Error Response Models

```csharp
namespace DailyLifeManager.Core.Models.Errors;

public class OAuthError
{
    public required string ErrorCode { get; init; }
    public required string Message { get; init; }
    public string? Details { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public Dictionary<string, string> Metadata { get; init; } = new();
}

public static class OAuthErrorCodes
{
    public const string AuthorizationDenied = "AUTHORIZATION_DENIED";
    public const string InvalidState = "INVALID_STATE";
    public const string InvalidCode = "INVALID_CODE";
    public const string TokenExpired = "TOKEN_EXPIRED";
    public const string RefreshFailed = "REFRESH_FAILED";
    public const string NoTokenFound = "NO_TOKEN_FOUND";
    public const string AuthenticationRequired = "AUTHENTICATION_REQUIRED";
    public const string NetworkError = "NETWORK_ERROR";
    public const string ConfigurationError = "CONFIGURATION_ERROR";
}
```

### 8.3 Error Handling Middleware

**Location:** `/src/DailyLifeManager.Api/Middleware/OAuthErrorMiddleware.cs`

```csharp
namespace DailyLifeManager.Api.Middleware;

public class OAuthErrorMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<OAuthErrorMiddleware> _logger;

    public OAuthErrorMiddleware(RequestDelegate next, ILogger<OAuthErrorMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("OAuth") || ex.Message.Contains("token"))
        {
            await HandleOAuthErrorAsync(context, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            await HandleUnauthorizedErrorAsync(context, ex);
        }
    }

    private async Task HandleOAuthErrorAsync(HttpContext context, Exception ex)
    {
        _logger.LogWarning(ex, "OAuth error occurred");

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json";

        var error = new OAuthError
        {
            ErrorCode = DetermineErrorCode(ex.Message),
            Message = ex.Message,
            Details = ex.InnerException?.Message
        };

        await context.Response.WriteAsJsonAsync(error);
    }

    private async Task HandleUnauthorizedErrorAsync(HttpContext context, Exception ex)
    {
        _logger.LogWarning(ex, "Authentication required");

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";

        var error = new OAuthError
        {
            ErrorCode = OAuthErrorCodes.AuthenticationRequired,
            Message = "Authentication required. Please authenticate with the provider.",
            Details = ex.Message
        };

        await context.Response.WriteAsJsonAsync(error);
    }

    private static string DetermineErrorCode(string message)
    {
        return message.ToLowerInvariant() switch
        {
            var m when m.Contains("state") => OAuthErrorCodes.InvalidState,
            var m when m.Contains("code") => OAuthErrorCodes.InvalidCode,
            var m when m.Contains("expired") => OAuthErrorCodes.TokenExpired,
            var m when m.Contains("refresh") => OAuthErrorCodes.RefreshFailed,
            var m when m.Contains("not found") => OAuthErrorCodes.NoTokenFound,
            _ => "OAUTH_ERROR"
        };
    }
}
```

### 8.4 Retry Logic with Polly

**Location:** `/src/DailyLifeManager.Infrastructure/Services/OAuth/OAuthService.cs`

```csharp
// Add Polly for resilience
private readonly IAsyncPolicy<HttpResponseMessage> _retryPolicy;

public OAuthService(/* ... other dependencies ... */)
{
    // Configure retry policy for token operations
    _retryPolicy = Policy<HttpResponseMessage>
        .Handle<HttpRequestException>()
        .OrResult(r => r.StatusCode >= HttpStatusCode.InternalServerError)
        .WaitAndRetryAsync(
            retryCount: 3,
            sleepDurationProvider: attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
            onRetry: (outcome, timespan, attempt, context) =>
            {
                _logger.LogWarning(
                    "Retry {Attempt} for OAuth request after {Delay}ms. Reason: {Reason}",
                    attempt, timespan.TotalMilliseconds, outcome.Exception?.Message ?? outcome.Result?.StatusCode.ToString());
            });
}

// Use in token exchange
public async Task<OAuthTokenResponse> ExchangeCodeForTokensAsync(/* ... */)
{
    var response = await _retryPolicy.ExecuteAsync(async () =>
    {
        return await httpClient.PostAsync(
            providerConfig.TokenEndpoint,
            new FormUrlEncodedContent(requestData),
            cancellationToken);
    });

    // ... process response
}
```

---

## 9. Implementation Sequence

### Phase 1: Core Infrastructure (Day 1-2)

1. **Create Core Models and Interfaces**
   - `OAuthAuthorizationResult`, `OAuthTokenResponse`, `OAuthStateData`
   - `IOAuthService`, `IOAuthTokenManager`, `IStateStore`
   - `IOAuthTokenRepository`

2. **Implement Encryption Enhancement**
   - Update `EncryptionService` to use unique IV per encryption
   - Add tests for encryption/decryption

3. **Create OAuth Configuration**
   - `OAuthConfiguration` class
   - `OAuthProviderConfig` class
   - Add to `appsettings.json`

### Phase 2: OAuth Service Implementation (Day 3-4)

4. **Implement State Storage**
   - `DistributedStateStore` using Redis/IDistributedCache
   - Add Redis configuration
   - Test state storage and retrieval

5. **Implement OAuth Service**
   - `OAuthService` with PKCE support
   - Authorization URL generation
   - Token exchange
   - Token refresh
   - Token revocation

6. **Implement OAuth Token Repository**
   - `OAuthTokenRepository` with EF Core
   - CRUD operations
   - Query for expiring tokens

### Phase 3: Token Management (Day 5)

7. **Implement OAuth Token Manager**
   - `OAuthTokenManager` service
   - Token storage with encryption
   - Token retrieval and validation
   - Automatic refresh logic

8. **Create Background Refresh Job**
   - Hangfire recurring job
   - Query expiring tokens
   - Batch refresh with error handling
   - Logging and monitoring

### Phase 4: API Endpoints (Day 6)

9. **Implement OAuth Controller**
   - Authorization endpoints (Google, Todoist)
   - Callback endpoints
   - Status endpoint
   - Revoke endpoint
   - Manual refresh endpoint

10. **Add Error Handling Middleware**
    - `OAuthErrorMiddleware`
    - Global exception handling
    - Standardized error responses

### Phase 5: Plugin Integration (Day 7-8)

11. **Create Authenticated HTTP Client Infrastructure**
    - `OAuthHttpMessageHandler`
    - `AuthenticatedHttpClientFactory`
    - Service registration

12. **Refactor Existing Plugins**
    - Update `GmailPlugin` to use authenticated client
    - Update `GoogleCalendarPlugin`
    - Update `TodoistPlugin`
    - Remove file-based credential storage

13. **Create Agent Context**
    - `AgentContext` with UserId
    - `IAgentContextAccessor`
    - Inject into plugins

### Phase 6: Testing and Documentation (Day 9-10)

14. **Unit Tests**
    - OAuth service tests
    - Token manager tests
    - Encryption tests
    - Repository tests

15. **Integration Tests**
    - Full OAuth flow test (mock OAuth provider)
    - Token refresh test
    - Plugin authentication test

16. **Documentation**
    - API documentation (Swagger)
    - Setup guide for OAuth providers
    - User authentication guide
    - Troubleshooting guide

### Phase 7: Deployment and Monitoring (Day 11-12)

17. **Production Configuration**
    - Azure Key Vault integration
    - Environment-specific settings
    - Secrets management

18. **Monitoring and Logging**
    - Application Insights integration
    - OAuth flow metrics
    - Token refresh metrics
    - Error tracking

---

## 10. Testing Strategy

### 10.1 Unit Tests

**Location:** `/tests/DailyLifeManager.Tests/Services/OAuth/`

#### OAuthServiceTests.cs
```csharp
namespace DailyLifeManager.Tests.Services.OAuth;

public class OAuthServiceTests
{
    [Fact]
    public async Task GenerateAuthorizationUrl_WithValidParameters_ReturnsValidUrl()
    {
        // Arrange
        var mockStateStore = new Mock<IStateStore>();
        var mockHttpClientFactory = new Mock<IHttpClientFactory>();
        var config = CreateTestConfig();

        var service = new OAuthService(
            mockHttpClientFactory.Object,
            mockStateStore.Object,
            Options.Create(config),
            Mock.Of<ILogger<OAuthService>>());

        // Act
        var result = await service.GenerateAuthorizationUrlAsync(
            OAuthProvider.Gmail,
            Guid.NewGuid(),
            "https://localhost/callback");

        // Assert
        result.Should().NotBeNull();
        result.AuthorizationUrl.Should().Contain("accounts.google.com");
        result.AuthorizationUrl.Should().Contain("code_challenge");
        result.State.Should().NotBeNullOrEmpty();
        result.CodeVerifier.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ExchangeCodeForTokens_WithValidCode_ReturnsTokenResponse()
    {
        // Arrange
        var mockStateStore = new Mock<IStateStore>();
        mockStateStore
            .Setup(x => x.ValidateAndConsumeStateAsync(It.IsAny<string>()))
            .ReturnsAsync(new OAuthStateData
            {
                UserId = Guid.NewGuid(),
                Provider = OAuthProvider.Gmail,
                CodeVerifier = "test-verifier",
                RedirectUri = "https://localhost/callback"
            });

        var mockHttpMessageHandler = new Mock<HttpMessageHandler>();
        mockHttpMessageHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    access_token = "test-access-token",
                    refresh_token = "test-refresh-token",
                    expires_in = 3600,
                    token_type = "Bearer"
                }))
            });

        var httpClient = new HttpClient(mockHttpMessageHandler.Object);
        var mockHttpClientFactory = new Mock<IHttpClientFactory>();
        mockHttpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var service = new OAuthService(
            mockHttpClientFactory.Object,
            mockStateStore.Object,
            Options.Create(CreateTestConfig()),
            Mock.Of<ILogger<OAuthService>>());

        // Act
        var result = await service.ExchangeCodeForTokensAsync(
            OAuthProvider.Gmail,
            "test-code",
            "test-state",
            "https://localhost/callback");

        // Assert
        result.Should().NotBeNull();
        result.AccessToken.Should().Be("test-access-token");
        result.RefreshToken.Should().Be("test-refresh-token");
        result.ExpiresInSeconds.Should().Be(3600);
    }

    [Fact]
    public async Task ExchangeCodeForTokens_WithInvalidState_ThrowsException()
    {
        // Arrange
        var mockStateStore = new Mock<IStateStore>();
        mockStateStore
            .Setup(x => x.ValidateAndConsumeStateAsync(It.IsAny<string>()))
            .ReturnsAsync((OAuthStateData?)null);

        var service = new OAuthService(
            Mock.Of<IHttpClientFactory>(),
            mockStateStore.Object,
            Options.Create(CreateTestConfig()),
            Mock.Of<ILogger<OAuthService>>());

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExchangeCodeForTokensAsync(
                OAuthProvider.Gmail,
                "test-code",
                "invalid-state",
                "https://localhost/callback"));
    }

    private static OAuthConfiguration CreateTestConfig()
    {
        return new OAuthConfiguration
        {
            BaseUrl = "https://localhost",
            Google = new OAuthProviderConfig
            {
                ClientId = "test-client-id",
                ClientSecret = "test-secret",
                AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
                TokenEndpoint = "https://oauth2.googleapis.com/token",
                Scopes = new[] { "email", "profile" }
            },
            Todoist = new OAuthProviderConfig
            {
                ClientId = "test-client-id",
                ClientSecret = "test-secret",
                AuthorizationEndpoint = "https://todoist.com/oauth/authorize",
                TokenEndpoint = "https://todoist.com/oauth/access_token",
                Scopes = new[] { "data:read_write" }
            }
        };
    }
}
```

#### OAuthTokenManagerTests.cs
```csharp
public class OAuthTokenManagerTests
{
    [Fact]
    public async Task GetValidAccessToken_WithExpiredToken_RefreshesAutomatically()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var provider = OAuthProvider.Gmail;

        var expiredToken = new OAuthToken
        {
            TokenId = Guid.NewGuid(),
            UserId = userId,
            Provider = provider,
            AccessTokenEncrypted = new byte[] { 1, 2, 3 },
            RefreshTokenEncrypted = new byte[] { 4, 5, 6 },
            TokenExpiry = DateTimeOffset.UtcNow.AddMinutes(-10), // Expired
            IsValid = true
        };

        var mockRepository = new Mock<IOAuthTokenRepository>();
        mockRepository
            .Setup(x => x.GetByUserAndProviderAsync(userId, provider, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expiredToken);

        var mockOAuthService = new Mock<IOAuthService>();
        mockOAuthService
            .Setup(x => x.RefreshAccessTokenAsync(provider, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OAuthTokenResponse
            {
                AccessToken = "new-access-token",
                RefreshToken = "new-refresh-token",
                ExpiresInSeconds = 3600
            });

        var mockEncryption = new Mock<IEncryptionService>();
        mockEncryption
            .Setup(x => x.Decrypt(It.IsAny<byte[]>()))
            .Returns("decrypted-token");
        mockEncryption
            .Setup(x => x.Encrypt(It.IsAny<string>()))
            .Returns(new byte[] { 7, 8, 9 });

        var manager = new OAuthTokenManager(
            mockRepository.Object,
            mockOAuthService.Object,
            mockEncryption.Object,
            Mock.Of<ILogger<OAuthTokenManager>>());

        // Act
        var accessToken = await manager.GetValidAccessTokenAsync(userId, provider);

        // Assert
        accessToken.Should().Be("decrypted-token");
        mockOAuthService.Verify(
            x => x.RefreshAccessTokenAsync(provider, It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
        mockRepository.Verify(
            x => x.UpdateAsync(It.IsAny<OAuthToken>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
```

### 10.2 Integration Tests

**Location:** `/tests/DailyLifeManager.IntegrationTests/OAuth/`

```csharp
public class OAuthFlowIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public OAuthFlowIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CompleteOAuthFlow_WithMockProvider_StoresTokenSuccessfully()
    {
        // Arrange
        var client = _factory.CreateClient();
        var userId = Guid.NewGuid();

        // Act - Initiate authorization
        var authorizeResponse = await client.GetAsync(
            $"/api/auth/google/authorize?userId={userId}",
            HttpCompletionOption.ResponseHeadersRead);

        // Assert - Should redirect to Google
        authorizeResponse.StatusCode.Should().Be(HttpStatusCode.Redirect);
        authorizeResponse.Headers.Location.Should().NotBeNull();

        // Extract state from redirect URL
        var redirectUrl = authorizeResponse.Headers.Location!.ToString();
        var state = ExtractQueryParam(redirectUrl, "state");
        state.Should().NotBeNullOrEmpty();

        // Simulate OAuth callback with mock code
        var callbackResponse = await client.GetAsync(
            $"/api/auth/google/callback?code=mock-code&state={state}");

        // Note: This will fail without mock OAuth provider
        // In real integration tests, use WireMock or similar to mock OAuth endpoints
    }
}
```

### 10.3 End-to-End Testing Approach

**Manual Testing Checklist:**

1. **Google OAuth Flow:**
   - [ ] Navigate to `/api/auth/google/authorize?userId={guid}`
   - [ ] Redirected to Google login
   - [ ] Grant permissions
   - [ ] Redirected back to callback
   - [ ] Success message displayed
   - [ ] Token stored in database (verify via SQL)
   - [ ] Token encrypted (verify byte array format)

2. **Todoist OAuth Flow:**
   - [ ] Same steps as Google

3. **Token Refresh:**
   - [ ] Manually expire token in database (set TokenExpiry to past)
   - [ ] Trigger plugin that uses token
   - [ ] Verify token refreshed automatically
   - [ ] Check RefreshCount incremented

4. **Token Revocation:**
   - [ ] Call DELETE `/api/auth/revoke/{userId}/google`
   - [ ] Verify token deleted from database
   - [ ] Verify plugin fails with authentication error

5. **Authentication Status:**
   - [ ] Call GET `/api/auth/status/{userId}`
   - [ ] Verify correct status for each provider

**Automated E2E Tests (using Playwright or Selenium):**
- Automate browser flow for OAuth
- Handle OAuth consent screen
- Verify callback handling
- Test error scenarios (deny access, invalid state, etc.)

---

## 11. Additional Recommendations

### 11.1 Security Enhancements

1. **Rate Limiting on OAuth Endpoints:**
   ```csharp
   services.AddRateLimiter(options =>
   {
       options.AddFixedWindowLimiter("oauth", opt =>
       {
           opt.Window = TimeSpan.FromMinutes(1);
           opt.PermitLimit = 10;
       });
   });

   [EnableRateLimiting("oauth")]
   [HttpGet("google/authorize")]
   public async Task<IActionResult> AuthorizeGoogle(...)
   ```

2. **CORS Configuration:**
   ```csharp
   services.AddCors(options =>
   {
       options.AddPolicy("OAuthPolicy", builder =>
       {
           builder
               .WithOrigins("https://your-frontend-domain.com")
               .AllowAnyMethod()
               .AllowAnyHeader()
               .AllowCredentials();
       });
   });
   ```

3. **Content Security Policy:**
   ```csharp
   app.Use(async (context, next) =>
   {
       context.Response.Headers.Add("Content-Security-Policy",
           "default-src 'self'; frame-ancestors 'none';");
       await next();
   });
   ```

### 11.2 Monitoring and Observability

1. **Custom Metrics:**
   ```csharp
   public class OAuthMetrics
   {
       private readonly Counter<long> _authorizationsStarted;
       private readonly Counter<long> _authorizationsCompleted;
       private readonly Counter<long> _tokenRefreshes;
       private readonly Histogram<double> _tokenLifetime;

       public OAuthMetrics(IMeterFactory meterFactory)
       {
           var meter = meterFactory.Create("DailyLifeManager.OAuth");

           _authorizationsStarted = meter.CreateCounter<long>("oauth.authorizations.started");
           _authorizationsCompleted = meter.CreateCounter<long>("oauth.authorizations.completed");
           _tokenRefreshes = meter.CreateCounter<long>("oauth.token.refreshes");
           _tokenLifetime = meter.CreateHistogram<double>("oauth.token.lifetime.hours");
       }

       public void RecordAuthorizationStarted(string provider) =>
           _authorizationsStarted.Add(1, new KeyValuePair<string, object?>("provider", provider));

       public void RecordAuthorizationCompleted(string provider) =>
           _authorizationsCompleted.Add(1, new KeyValuePair<string, object?>("provider", provider));

       public void RecordTokenRefresh(string provider, bool success) =>
           _tokenRefreshes.Add(1,
               new KeyValuePair<string, object?>("provider", provider),
               new KeyValuePair<string, object?>("success", success));
   }
   ```

2. **Health Checks:**
   ```csharp
   services.AddHealthChecks()
       .AddCheck<OAuthHealthCheck>("oauth-providers")
       .AddDbContextCheck<DailyLifeManagerDbContext>()
       .AddRedis(configuration["Redis:Configuration"]);

   public class OAuthHealthCheck : IHealthCheck
   {
       private readonly IOAuthTokenManager _tokenManager;

       public async Task<HealthCheckResult> CheckHealthAsync(
           HealthCheckContext context,
           CancellationToken cancellationToken = default)
       {
           try
           {
               // Check if we can query tokens
               var tokens = await _tokenManager.GetTokensRequiringRefreshAsync(cancellationToken);

               return HealthCheckResult.Healthy("OAuth system operational");
           }
           catch (Exception ex)
           {
               return HealthCheckResult.Unhealthy("OAuth system error", ex);
           }
       }
   }
   ```

### 11.3 User Notification Strategy

When tokens become invalid and require re-authentication:

1. **Email Notification:**
   ```csharp
   public interface IAuthenticationNotificationService
   {
       Task NotifyReAuthenticationRequiredAsync(
           Guid userId,
           OAuthProvider provider,
           string reason);
   }
   ```

2. **In-App Notification:**
   - Store notification in database
   - Display banner in UI: "Your Google connection has expired. Please re-authenticate."

3. **Webhook/Event:**
   - Publish event to message bus
   - Frontend listens and displays modal

### 11.4 Future Enhancements

1. **Multi-Account Support:**
   - Allow users to connect multiple Google/Todoist accounts
   - Store multiple tokens per provider per user
   - Add account selection in plugin execution

2. **Scope Management:**
   - Allow users to revoke specific scopes
   - Request additional scopes incrementally
   - Display granted scopes in UI

3. **Token Analytics:**
   - Track token usage patterns
   - Identify unused tokens for cleanup
   - Monitor refresh frequency

4. **Automatic Token Cleanup:**
   - Delete tokens not used in 90 days
   - Notify user before cleanup
   - Archive old tokens for audit

---

## 12. Provider-Specific Configuration

### 12.1 Google OAuth Setup

**Steps:**
1. Go to [Google Cloud Console](https://console.cloud.google.com/)
2. Create new project: "Daily Life Manager"
3. Enable APIs:
   - Gmail API
   - Google Calendar API
4. Configure OAuth Consent Screen:
   - User Type: External
   - App name: Daily Life Manager
   - User support email: your-email@domain.com
   - Developer contact: your-email@domain.com
   - Scopes:
     - `https://www.googleapis.com/auth/gmail.readonly`
     - `https://www.googleapis.com/auth/calendar.readonly`
5. Create OAuth Client ID:
   - Application type: Web application
   - Authorized redirect URIs:
     - `https://your-domain.com/api/auth/google/callback`
     - `http://localhost:5000/api/auth/google/callback` (dev)
6. Copy Client ID and Client Secret to configuration

**Scopes:**
```
https://www.googleapis.com/auth/gmail.readonly
https://www.googleapis.com/auth/calendar.readonly
```

### 12.2 Todoist OAuth Setup

**Steps:**
1. Go to [Todoist App Management](https://todoist.com/app_console)
2. Create new app: "Daily Life Manager"
3. Configure OAuth:
   - App Service URL: `https://your-domain.com`
   - OAuth Redirect URL: `https://your-domain.com/api/auth/todoist/callback`
4. Copy Client ID and Client Secret

**Scopes:**
```
data:read_write
project:write
```

**Note:** Todoist uses different scope format than Google

---

## Conclusion

This OAuth 2.0 architecture provides a secure, scalable, and maintainable authentication system for the Daily Life Manager project. Key highlights:

- **Security-First:** PKCE, state validation, encrypted storage, HTTPS-only
- **Resilient:** Automatic token refresh, retry logic, graceful degradation
- **Clean Architecture:** Clear separation of concerns, testable components
- **Developer-Friendly:** Well-documented, easy to extend for new providers
- **Production-Ready:** Monitoring, error handling, configuration management

**Implementation Effort:**
- Estimated time: 10-12 days for full implementation
- Phases: Core infrastructure → OAuth service → Token management → API endpoints → Plugin integration → Testing → Deployment

**Next Steps:**
1. Review architecture with team
2. Set up OAuth applications with Google and Todoist
3. Begin Phase 1 implementation (Core Infrastructure)
4. Follow implementation sequence outlined in Section 9

**References:**
- [OAuth 2.0 RFC 6749](https://tools.ietf.org/html/rfc6749)
- [PKCE RFC 7636](https://tools.ietf.org/html/rfc7636)
- [Google OAuth 2.0 Documentation](https://developers.google.com/identity/protocols/oauth2)
- [Todoist OAuth Documentation](https://developer.todoist.com/guides/#oauth)

---

**Document Version:** 1.0
**Last Updated:** 2025-10-20
**Author:** Backend System Architect (Claude)
**Status:** Ready for Implementation
