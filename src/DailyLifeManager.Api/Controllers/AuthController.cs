using DailyLifeManager.Api.Models;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using DailyLifeManager.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;

namespace DailyLifeManager.Api.Controllers;

/// <summary>
/// Controller for OAuth authentication and authorization operations.
/// Handles authorization URL generation, callback processing, token management, and access revocation.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class AuthController : ControllerBase
{
    private readonly IOAuthServiceFactory _oauthServiceFactory;
    private readonly ITokenManager _tokenManager;
    private readonly OAuthStateManager _stateManager;
    private readonly ILogger<AuthController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthController"/> class.
    /// </summary>
    /// <param name="oauthServiceFactory">The OAuth service factory.</param>
    /// <param name="tokenManager">The token manager.</param>
    /// <param name="stateManager">The OAuth state manager.</param>
    /// <param name="logger">The logger.</param>
    public AuthController(
        IOAuthServiceFactory oauthServiceFactory,
        ITokenManager tokenManager,
        OAuthStateManager stateManager,
        ILogger<AuthController> logger)
    {
        _oauthServiceFactory = oauthServiceFactory ?? throw new ArgumentNullException(nameof(oauthServiceFactory));
        _tokenManager = tokenManager ?? throw new ArgumentNullException(nameof(tokenManager));
        _stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Generates an authorization URL for the specified OAuth provider.
    /// The user should be redirected to this URL to grant permissions.
    /// </summary>
    /// <param name="provider">The OAuth provider (google, todoist, etc.).</param>
    /// <param name="userId">The user ID requesting authorization.</param>
    /// <param name="redirectUri">Optional custom redirect URI (defaults to provider configuration).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Authorization response containing the URL and state.</returns>
    /// <response code="200">Returns the authorization URL.</response>
    /// <response code="400">Invalid request parameters.</response>
    /// <response code="500">Internal server error.</response>
    [HttpGet("{provider}/authorize")]
    [ProducesResponseType(typeof(AuthorizeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAuthorizationUrl(
        string provider,
        [FromQuery] Guid userId,
        [FromQuery] string? redirectUri = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Parse provider enum
            if (!Enum.TryParse<OAuthProvider>(provider, ignoreCase: true, out var oauthProvider))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_provider",
                    ErrorDescription = $"Invalid OAuth provider: {provider}",
                    Details = $"Supported providers: {string.Join(", ", Enum.GetNames<OAuthProvider>())}"
                });
            }

            if (userId == Guid.Empty)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_user_id",
                    ErrorDescription = "User ID is required and cannot be empty."
                });
            }

            _logger.LogInformation(
                "Generating authorization URL for user {UserId}, provider {Provider}",
                userId,
                oauthProvider);

            // Get OAuth service
            var oauthService = _oauthServiceFactory.GetService(oauthProvider);

            // Get default redirect URI if not provided
            var effectiveRedirectUri = redirectUri ?? $"https://localhost:5001/api/auth/{provider.ToLowerInvariant()}/callback";

            // Create authorization request
            var request = new AuthorizeRequest
            {
                UserId = userId,
                Provider = oauthProvider,
                RedirectUri = effectiveRedirectUri,
                Scopes = GetDefaultScopes(oauthProvider)
            };

            // Generate authorization URL
            var response = await oauthService.GetAuthorizationUrlAsync(request, cancellationToken);

            _logger.LogInformation(
                "Successfully generated authorization URL for user {UserId}, provider {Provider}",
                userId,
                oauthProvider);

            return Ok(response);
        }
        catch (NotSupportedException ex)
        {
            _logger.LogWarning(ex, "Unsupported OAuth provider: {Provider}", provider);
            return BadRequest(new ErrorResponse
            {
                Error = "unsupported_provider",
                ErrorDescription = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to generate authorization URL for user {UserId}, provider {Provider}",
                userId,
                provider);

            return StatusCode(500, new ErrorResponse
            {
                Error = "authorization_url_failed",
                ErrorDescription = "Failed to generate authorization URL",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Handles the OAuth callback from the provider.
    /// Validates the state, exchanges the authorization code for tokens, and stores them securely.
    /// </summary>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="code">The authorization code from the provider.</param>
    /// <param name="state">The state parameter for CSRF protection.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Success message or error.</returns>
    /// <response code="200">Tokens successfully exchanged and stored.</response>
    /// <response code="400">Invalid callback parameters or state validation failed.</response>
    /// <response code="500">Internal server error.</response>
    [HttpGet("{provider}/callback")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> HandleCallback(
        string provider,
        [FromQuery] string code,
        [FromQuery] string state,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Parse provider enum
            if (!Enum.TryParse<OAuthProvider>(provider, ignoreCase: true, out var oauthProvider))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_provider",
                    ErrorDescription = $"Invalid OAuth provider: {provider}"
                });
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_code",
                    ErrorDescription = "Authorization code is required."
                });
            }

            if (string.IsNullOrWhiteSpace(state))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_state",
                    ErrorDescription = "State parameter is required."
                });
            }

            _logger.LogInformation(
                "Processing OAuth callback for provider {Provider}",
                oauthProvider);

            // First, peek at state data to get userId and provider
            var stateData = _stateManager.GetStateData(state);
            if (stateData == null)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_state",
                    ErrorDescription = "State parameter is invalid or has expired."
                });
            }

            // Now validate and consume the state with the extracted data
            var validatedState = _stateManager.ValidateAndConsumeState(
                state,
                stateData.UserId,
                oauthProvider);

            if (validatedState == null)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "state_validation_failed",
                    ErrorDescription = "State validation failed. The state may be invalid, expired, or already used."
                });
            }

            // Get OAuth service
            var oauthService = _oauthServiceFactory.GetService(oauthProvider);

            // Create token request
            var tokenRequest = new TokenRequest
            {
                UserId = validatedState.UserId,
                Provider = oauthProvider,
                Code = code,
                State = state,
                CodeVerifier = validatedState.CodeVerifier,
                RedirectUri = validatedState.RedirectUri
            };

            // Exchange code for tokens
            var tokenResponse = await oauthService.ExchangeCodeForTokensAsync(
                tokenRequest,
                cancellationToken);

            // Store tokens securely
            await _tokenManager.StoreTokensAsync(
                validatedState.UserId,
                oauthProvider,
                tokenResponse,
                cancellationToken);

            _logger.LogInformation(
                "Successfully processed OAuth callback for user {UserId}, provider {Provider}",
                validatedState.UserId,
                oauthProvider);

            return Ok(new
            {
                message = "OAuth authorization successful",
                provider = oauthProvider.ToString(),
                userId = validatedState.UserId,
                expiresAt = tokenResponse.ExpiresAt,
                scopes = tokenResponse.Scopes
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process OAuth callback for provider {Provider}", provider);

            return StatusCode(500, new ErrorResponse
            {
                Error = "callback_failed",
                ErrorDescription = "Failed to process OAuth callback",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Gets the authentication status for the current user across all providers.
    /// </summary>
    /// <param name="userId">The user ID (from claims or query).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Dictionary of provider authentication statuses.</returns>
    /// <response code="200">Returns authentication status for all providers.</response>
    /// <response code="400">Invalid user ID.</response>
    /// <response code="500">Internal server error.</response>
    [HttpGet("status")]
    [ProducesResponseType(typeof(Dictionary<string, AuthStatusResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAuthStatus(
        [FromQuery] Guid userId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (userId == Guid.Empty)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_user_id",
                    ErrorDescription = "User ID is required and cannot be empty."
                });
            }

            _logger.LogInformation("Getting auth status for user {UserId}", userId);

            var statusDict = new Dictionary<string, AuthStatusResponse>();

            // Get status for all providers
            foreach (OAuthProvider provider in Enum.GetValues<OAuthProvider>())
            {
                var status = await _tokenManager.GetAuthStatusAsync(userId, provider, cancellationToken);
                statusDict[provider.ToString().ToLowerInvariant()] = status;
            }

            return Ok(statusDict);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get auth status for user {UserId}", userId);

            return StatusCode(500, new ErrorResponse
            {
                Error = "status_check_failed",
                ErrorDescription = "Failed to retrieve authentication status",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Revokes OAuth access for the specified provider.
    /// This invalidates both access and refresh tokens.
    /// </summary>
    /// <param name="userId">The user ID (from claims).</param>
    /// <param name="request">The revoke access request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Success message or error.</returns>
    /// <response code="200">Access successfully revoked.</response>
    /// <response code="404">No active token found for the provider.</response>
    /// <response code="400">Invalid request.</response>
    /// <response code="500">Internal server error.</response>
    [HttpPost("revoke")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RevokeAccess(
        [FromQuery] Guid userId,
        [FromBody] RevokeAccessRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (userId == Guid.Empty)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_user_id",
                    ErrorDescription = "User ID is required and cannot be empty."
                });
            }

            _logger.LogInformation(
                "Revoking access for user {UserId}, provider {Provider}",
                userId,
                request.Provider);

            // Get current token
            var token = await _tokenManager.GetValidTokenAsync(userId, request.Provider, cancellationToken);

            if (token == null)
            {
                return NotFound(new ErrorResponse
                {
                    Error = "token_not_found",
                    ErrorDescription = $"No active token found for provider {request.Provider}"
                });
            }

            // Decrypt access token for revocation
            var accessToken = await _tokenManager.DecryptAccessTokenAsync(token, cancellationToken);

            // Get OAuth service and revoke
            var oauthService = _oauthServiceFactory.GetService(request.Provider);
            await oauthService.RevokeAccessAsync(userId, accessToken, cancellationToken);

            // Delete tokens from database
            await _tokenManager.DeleteTokensAsync(userId, request.Provider, cancellationToken);

            _logger.LogInformation(
                "Successfully revoked access for user {UserId}, provider {Provider}",
                userId,
                request.Provider);

            return Ok(new
            {
                message = "Access successfully revoked",
                provider = request.Provider.ToString(),
                timestamp = DateTimeOffset.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to revoke access for user {UserId}, provider {Provider}",
                userId,
                request.Provider);

            return StatusCode(500, new ErrorResponse
            {
                Error = "revoke_failed",
                ErrorDescription = "Failed to revoke access",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Gets default scopes for each OAuth provider.
    /// </summary>
    /// <param name="provider">The OAuth provider.</param>
    /// <returns>Array of default scope strings.</returns>
    private static string[] GetDefaultScopes(OAuthProvider provider)
    {
        return provider switch
        {
            OAuthProvider.Google => new[]
            {
                "https://www.googleapis.com/auth/gmail.readonly",
                "https://www.googleapis.com/auth/calendar.readonly"
            },
            OAuthProvider.Todoist => new[]
            {
                "data:read_write",
                "task:add"
            },
            OAuthProvider.Outlook => new[]
            {
                "Mail.Read",
                "Calendars.Read"
            },
            OAuthProvider.Slack => new[]
            {
                "channels:read",
                "chat:write"
            },
            _ => Array.Empty<string>()
        };
    }
}
