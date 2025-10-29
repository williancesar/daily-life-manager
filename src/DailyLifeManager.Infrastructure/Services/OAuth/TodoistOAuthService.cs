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
/// Todoist OAuth 2.0 service implementation with PKCE support.
/// Handles authorization, token exchange, refresh, and revocation for Todoist.
/// </summary>
public sealed class TodoistOAuthService : IOAuthService
{
    private readonly HttpClient _httpClient;
    private readonly OAuthStateManager _stateManager;
    private readonly ILogger<TodoistOAuthService> _logger;
    private readonly TodoistOAuthConfig _config;

    /// <inheritdoc/>
    public OAuthProvider Provider => OAuthProvider.Todoist;

    /// <summary>
    /// Initializes a new instance of the <see cref="TodoistOAuthService"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client for making OAuth requests.</param>
    /// <param name="stateManager">The OAuth state manager.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="oauthOptions">The OAuth configuration options.</param>
    public TodoistOAuthService(
        HttpClient httpClient,
        OAuthStateManager stateManager,
        ILogger<TodoistOAuthService> logger,
        IOptions<OAuthOptions> oauthOptions)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = oauthOptions?.Value?.Todoist
            ?? throw new ArgumentNullException(nameof(oauthOptions), "Todoist OAuth configuration is missing.");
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
            "Generated Todoist authorization URL for user {UserId} with scopes: {Scopes}",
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
        var tokenRequest = new
        {
            client_id = _config.ClientId,
            client_secret = _config.ClientSecret,
            code = request.Code,
            redirect_uri = request.RedirectUri,
            code_verifier = request.CodeVerifier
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

        // Note: Todoist may not support refresh tokens in the same way as Google.
        // This implementation assumes a similar pattern, but may need adjustment
        // based on actual Todoist OAuth documentation.
        _logger.LogWarning(
            "Todoist refresh token flow may not be supported. Check Todoist OAuth documentation.");

        throw new NotSupportedException(
            "Todoist may not support refresh tokens. Tokens typically have long expiration or are permanent.");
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

        try
        {
            var revokeRequest = new
            {
                client_id = _config.ClientId,
                client_secret = _config.ClientSecret,
                access_token = accessToken
            };

            var response = await _httpClient.PostAsJsonAsync(
                _config.RevocationEndpoint,
                revokeRequest,
                cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Successfully revoked Todoist access token for user {UserId}",
                    userId);
            }
            else
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "Failed to revoke Todoist access token for user {UserId}. Status: {StatusCode}, Response: {Response}",
                    userId,
                    response.StatusCode,
                    content);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "Error revoking Todoist access token for user {UserId}",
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
    /// Builds the Todoist OAuth authorization URL.
    /// </summary>
    private string BuildAuthorizationUrl(
        string redirectUri,
        string state,
        string codeChallenge,
        string[] scopes)
    {
        var scopeString = string.Join(",", scopes);
        var queryParams = new Dictionary<string, string>
        {
            ["client_id"] = _config.ClientId,
            ["redirect_uri"] = redirectUri,
            ["scope"] = scopeString,
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256"
        };

        var queryString = string.Join("&",
            queryParams.Select(kvp => $"{kvp.Key}={Uri.EscapeDataString(kvp.Value)}"));

        return $"{_config.AuthorizationEndpoint}?{queryString}";
    }

    /// <summary>
    /// Sends a token request to Todoist's token endpoint and parses the response.
    /// </summary>
    private async Task<TokenResponse> SendTokenRequestAsync(
        object requestData,
        CancellationToken cancellationToken)
    {
        try
        {
            var httpResponse = await _httpClient.PostAsJsonAsync(
                _config.TokenEndpoint,
                requestData,
                cancellationToken);

            if (!httpResponse.IsSuccessStatusCode)
            {
                var errorContent = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError(
                    "Todoist token request failed. Status: {StatusCode}, Response: {Response}",
                    httpResponse.StatusCode,
                    errorContent);
                throw new HttpRequestException(
                    $"Todoist token request failed with status {httpResponse.StatusCode}: {errorContent}");
            }

            var tokenData = await httpResponse.Content.ReadFromJsonAsync<TodoistTokenResponse>(
                cancellationToken: cancellationToken);

            if (tokenData == null)
            {
                throw new InvalidOperationException("Failed to parse Todoist token response.");
            }

            return new TokenResponse
            {
                AccessToken = tokenData.AccessToken,
                RefreshToken = null, // Todoist may not provide refresh tokens
                ExpiresIn = tokenData.ExpiresIn ?? int.MaxValue, // Todoist tokens may not expire
                Scopes = tokenData.Scope?.Split(',') ?? Array.Empty<string>(),
                TokenType = tokenData.TokenType ?? "Bearer"
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error during Todoist token request");
            throw;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON parsing error during Todoist token request");
            throw new InvalidOperationException("Failed to parse Todoist token response.", ex);
        }
    }

    /// <summary>
    /// Todoist OAuth token response model.
    /// </summary>
    private sealed class TodoistTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;

        [JsonPropertyName("token_type")]
        public string? TokenType { get; set; }

        [JsonPropertyName("scope")]
        public string? Scope { get; set; }

        [JsonPropertyName("expires_in")]
        public int? ExpiresIn { get; set; }
    }
}
