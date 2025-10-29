using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using DailyLifeManager.Core.Models.Configuration;
using DailyLifeManager.Infrastructure.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DailyLifeManager.Infrastructure.Services.OAuth;

/// <summary>
/// Google OAuth 2.0 service implementation with PKCE support.
/// Handles authorization, token exchange, refresh, and revocation for Google services.
/// </summary>
public sealed class GoogleOAuthService : IOAuthService
{
    private readonly HttpClient _httpClient;
    private readonly OAuthStateManager _stateManager;
    private readonly ILogger<GoogleOAuthService> _logger;
    private readonly GoogleOAuthConfig _config;

    /// <inheritdoc/>
    public OAuthProvider Provider => OAuthProvider.Google;

    /// <summary>
    /// Initializes a new instance of the <see cref="GoogleOAuthService"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client for making OAuth requests.</param>
    /// <param name="stateManager">The OAuth state manager.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="oauthOptions">The OAuth configuration options.</param>
    public GoogleOAuthService(
        HttpClient httpClient,
        OAuthStateManager stateManager,
        ILogger<GoogleOAuthService> logger,
        IOptions<OAuthOptions> oauthOptions)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = oauthOptions?.Value?.Google
            ?? throw new ArgumentNullException(nameof(oauthOptions), "Google OAuth configuration is missing.");
    }

    /// <inheritdoc/>
    public Task<AuthorizeResponse> GetAuthorizationUrlAsync(
        AuthorizeRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Provider != Provider)
        {
            throw new InvalidOperationException(
                $"Provider mismatch. Expected {Provider}, got {request.Provider}.");
        }

        // Generate PKCE parameters
        var codeVerifier = PkceHelper.GenerateCodeVerifier();
        var codeChallenge = PkceHelper.GenerateCodeChallenge(codeVerifier);

        // Create and store state
        var state = _stateManager.CreateState(
            request.UserId,
            Provider,
            codeVerifier,
            request.RedirectUri);

        // Use provided scopes or default scopes
        var scopes = request.Scopes?.Length > 0 ? request.Scopes : _config.Scopes;

        // Build authorization URL
        var authUrl = BuildAuthorizationUrl(
            request.RedirectUri,
            state,
            codeChallenge,
            scopes);

        _logger.LogInformation(
            "Generated Google authorization URL for user {UserId} with scopes: {Scopes}",
            request.UserId,
            string.Join(", ", scopes));

        var response = new AuthorizeResponse
        {
            AuthorizationUrl = authUrl,
            State = state,
            Provider = Provider
        };

        return Task.FromResult(response);
    }

    /// <inheritdoc/>
    public async Task<TokenResponse> ExchangeCodeForTokensAsync(
        TokenRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Provider != Provider)
        {
            throw new InvalidOperationException(
                $"Provider mismatch. Expected {Provider}, got {request.Provider}.");
        }

        // Validate state
        var stateData = _stateManager.ValidateAndConsumeState(
            request.State,
            request.UserId,
            Provider);

        if (stateData == null)
        {
            throw new InvalidOperationException("Invalid or expired state parameter.");
        }

        // Validate code verifier matches
        if (stateData.CodeVerifier != request.CodeVerifier)
        {
            _logger.LogWarning(
                "Code verifier mismatch for user {UserId}",
                request.UserId);
            throw new InvalidOperationException("Code verifier mismatch.");
        }

        // Exchange authorization code for tokens
        var tokenRequest = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = request.Code,
            ["client_id"] = _config.ClientId,
            ["client_secret"] = _config.ClientSecret,
            ["redirect_uri"] = request.RedirectUri,
            ["code_verifier"] = request.CodeVerifier
        };

        var response = await SendTokenRequestAsync(tokenRequest, cancellationToken);

        _logger.LogInformation(
            "Successfully exchanged authorization code for tokens for user {UserId}",
            request.UserId);

        return response;
    }

    /// <inheritdoc/>
    public async Task<TokenResponse> RefreshTokenAsync(
        Guid userId,
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new ArgumentNullException(nameof(refreshToken));
        }

        var tokenRequest = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = _config.ClientId,
            ["client_secret"] = _config.ClientSecret
        };

        var response = await SendTokenRequestAsync(tokenRequest, cancellationToken);

        _logger.LogInformation(
            "Successfully refreshed access token for user {UserId}",
            userId);

        return response;
    }

    /// <inheritdoc/>
    public async Task RevokeAccessAsync(
        Guid userId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new ArgumentNullException(nameof(accessToken));
        }

        var revokeUrl = $"{_config.RevocationEndpoint}?token={Uri.EscapeDataString(accessToken)}";

        try
        {
            var response = await _httpClient.PostAsync(revokeUrl, null, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Successfully revoked Google access token for user {UserId}",
                    userId);
            }
            else
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "Failed to revoke Google access token for user {UserId}. Status: {StatusCode}, Response: {Response}",
                    userId,
                    response.StatusCode,
                    content);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "Error revoking Google access token for user {UserId}",
                userId);
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<bool> ValidateStateAsync(
        string state,
        Guid expectedUserId,
        CancellationToken cancellationToken = default)
    {
        var stateData = _stateManager.ValidateAndConsumeState(state, expectedUserId, Provider);
        return Task.FromResult(stateData != null);
    }

    /// <summary>
    /// Builds the Google OAuth authorization URL.
    /// </summary>
    private string BuildAuthorizationUrl(
        string redirectUri,
        string state,
        string codeChallenge,
        string[] scopes)
    {
        var scopeString = string.Join(" ", scopes);
        var queryParams = new Dictionary<string, string>
        {
            ["client_id"] = _config.ClientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = scopeString,
            ["state"] = state,
            ["access_type"] = "offline", // Request refresh token
            ["prompt"] = "consent", // Force consent to get refresh token
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256"
        };

        var queryString = string.Join("&",
            queryParams.Select(kvp => $"{kvp.Key}={Uri.EscapeDataString(kvp.Value)}"));

        return $"{_config.AuthorizationEndpoint}?{queryString}";
    }

    /// <summary>
    /// Sends a token request to Google's token endpoint and parses the response.
    /// </summary>
    private async Task<TokenResponse> SendTokenRequestAsync(
        Dictionary<string, string> requestData,
        CancellationToken cancellationToken)
    {
        try
        {
            using var content = new FormUrlEncodedContent(requestData);
            var httpResponse = await _httpClient.PostAsync(
                _config.TokenEndpoint,
                content,
                cancellationToken);

            if (!httpResponse.IsSuccessStatusCode)
            {
                var errorContent = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError(
                    "Google token request failed. Status: {StatusCode}, Response: {Response}",
                    httpResponse.StatusCode,
                    errorContent);
                throw new HttpRequestException(
                    $"Google token request failed with status {httpResponse.StatusCode}: {errorContent}");
            }

            var tokenData = await httpResponse.Content.ReadFromJsonAsync<GoogleTokenResponse>(
                cancellationToken: cancellationToken);

            if (tokenData == null)
            {
                throw new InvalidOperationException("Failed to parse Google token response.");
            }

            return new TokenResponse
            {
                AccessToken = tokenData.AccessToken,
                RefreshToken = tokenData.RefreshToken,
                ExpiresIn = tokenData.ExpiresIn,
                Scopes = tokenData.Scope?.Split(' ') ?? Array.Empty<string>(),
                TokenType = tokenData.TokenType ?? "Bearer"
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error during Google token request");
            throw;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON parsing error during Google token request");
            throw new InvalidOperationException("Failed to parse Google token response.", ex);
        }
    }

    /// <summary>
    /// Google OAuth token response model.
    /// </summary>
    private sealed class GoogleTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;

        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; set; }

        [JsonPropertyName("scope")]
        public string? Scope { get; set; }

        [JsonPropertyName("token_type")]
        public string? TokenType { get; set; }
    }
}
