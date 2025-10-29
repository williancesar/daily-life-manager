using System.Net;
using System.Net.Http.Headers;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Auth;

/// <summary>
/// HTTP message handler that automatically injects OAuth access tokens into HTTP requests.
/// Implements token refresh logic when tokens are expired or invalid (401 responses).
/// </summary>
public sealed class OAuthTokenHandler : DelegatingHandler
{
    private readonly ITokenManager _tokenManager;
    private readonly ILogger<OAuthTokenHandler> _logger;
    private Guid _userId;
    private OAuthProvider _provider;
    private bool _isConfigured;

    /// <summary>
    /// Initializes a new instance of the <see cref="OAuthTokenHandler"/> class.
    /// </summary>
    /// <param name="tokenManager">The token manager for retrieving and refreshing OAuth tokens.</param>
    /// <param name="logger">The logger instance.</param>
    public OAuthTokenHandler(
        ITokenManager tokenManager,
        ILogger<OAuthTokenHandler> logger)
    {
        _tokenManager = tokenManager ?? throw new ArgumentNullException(nameof(tokenManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _isConfigured = false;
    }

    /// <summary>
    /// Configures the handler with user and provider information.
    /// Must be called before using the handler.
    /// </summary>
    /// <param name="userId">The user ID whose tokens should be used.</param>
    /// <param name="provider">The OAuth provider.</param>
    public void Configure(Guid userId, OAuthProvider provider)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _userId = userId;
        _provider = provider;
        _isConfigured = true;

        _logger.LogDebug(
            "Configured OAuthTokenHandler for user {UserId}, provider {Provider}",
            userId,
            provider);
    }

    /// <summary>
    /// Sends an HTTP request with automatic OAuth token injection and refresh logic.
    /// </summary>
    /// <param name="request">The HTTP request message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP response message.</returns>
    /// <exception cref="InvalidOperationException">Thrown when handler is not configured.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when no valid OAuth token is available.</exception>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!_isConfigured)
        {
            throw new InvalidOperationException(
                "OAuthTokenHandler must be configured with userId and provider before use. Call Configure() first.");
        }

        // Attempt to get or refresh token
        var token = await _tokenManager.RefreshTokenIfNeededAsync(_userId, _provider, cancellationToken);

        if (token == null)
        {
            _logger.LogError(
                "No valid OAuth token available for user {UserId}, provider {Provider}",
                _userId,
                _provider);

            throw new UnauthorizedAccessException(
                $"No valid OAuth token available for provider {_provider}. Please authenticate first.");
        }

        // Decrypt and add access token to request
        try
        {
            var accessToken = await _tokenManager.DecryptAccessTokenAsync(token, cancellationToken);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            _logger.LogDebug(
                "Added OAuth token to request: {Method} {Uri}",
                request.Method,
                request.RequestUri);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to decrypt access token for user {UserId}, provider {Provider}",
                _userId,
                _provider);

            throw new InvalidOperationException("Failed to decrypt OAuth access token.", ex);
        }

        // Send the request
        var response = await base.SendAsync(request, cancellationToken);

        // Handle 401 Unauthorized - token might be invalid, try force refresh once
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _logger.LogWarning(
                "Received 401 Unauthorized response for user {UserId}, provider {Provider}. Attempting token refresh.",
                _userId,
                _provider);

            // Attempt to force-refresh the token by getting a new one
            var refreshedToken = await _tokenManager.RefreshTokenIfNeededAsync(
                _userId,
                _provider,
                cancellationToken);

            if (refreshedToken != null)
            {
                try
                {
                    var newAccessToken = await _tokenManager.DecryptAccessTokenAsync(
                        refreshedToken,
                        cancellationToken);

                    // Clone the original request (cannot reuse the same request)
                    var newRequest = await CloneRequestAsync(request);
                    newRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", newAccessToken);

                    _logger.LogInformation(
                        "Retrying request with refreshed token: {Method} {Uri}",
                        newRequest.Method,
                        newRequest.RequestUri);

                    // Dispose the old response and send with new token
                    response.Dispose();
                    response = await base.SendAsync(newRequest, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to retry request after token refresh for user {UserId}, provider {Provider}",
                        _userId,
                        _provider);
                    // Return the original 401 response
                }
            }
            else
            {
                _logger.LogError(
                    "Token refresh failed for user {UserId}, provider {Provider}. Cannot retry request.",
                    _userId,
                    _provider);
            }
        }

        // Handle rate limiting
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            _logger.LogWarning(
                "Rate limit exceeded for user {UserId}, provider {Provider}: {Method} {Uri}",
                _userId,
                _provider,
                request.Method,
                request.RequestUri);
        }

        // Handle forbidden (missing scopes)
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            _logger.LogWarning(
                "Forbidden response for user {UserId}, provider {Provider}: {Method} {Uri}. Check OAuth scopes.",
                _userId,
                _provider,
                request.Method,
                request.RequestUri);
        }

        return response;
    }

    /// <summary>
    /// Clones an HTTP request message (required for retry scenarios).
    /// </summary>
    /// <param name="request">The original request.</param>
    /// <returns>A cloned request message.</returns>
    private static async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version
        };

        // Copy headers
        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        // Copy content if present
        if (request.Content != null)
        {
            var contentBytes = await request.Content.ReadAsByteArrayAsync();
            clone.Content = new ByteArrayContent(contentBytes);

            // Copy content headers
            foreach (var header in request.Content.Headers)
            {
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        // Copy properties
        foreach (var property in request.Options)
        {
            clone.Options.TryAdd(property.Key, property.Value);
        }

        return clone;
    }
}
