using System.ComponentModel.DataAnnotations;

namespace DailyLifeManager.Core.Models.Auth;

/// <summary>
/// Request model for exchanging an authorization code for OAuth tokens.
/// </summary>
public sealed record TokenRequest
{
    /// <summary>
    /// Gets the user ID for whom tokens are being requested.
    /// </summary>
    [Required]
    public required Guid UserId { get; init; }

    /// <summary>
    /// Gets the OAuth provider.
    /// </summary>
    [Required]
    public required OAuthProvider Provider { get; init; }

    /// <summary>
    /// Gets the authorization code received from the OAuth provider.
    /// </summary>
    [Required]
    public required string Code { get; init; }

    /// <summary>
    /// Gets the state parameter that was provided in the authorization request.
    /// Used for CSRF protection validation.
    /// </summary>
    [Required]
    public required string State { get; init; }

    /// <summary>
    /// Gets the PKCE code verifier that matches the code challenge sent in the authorization request.
    /// Required for PKCE flow (OAuth 2.0 security extension).
    /// </summary>
    [Required]
    public required string CodeVerifier { get; init; }

    /// <summary>
    /// Gets the redirect URI that was used in the authorization request.
    /// Must match the original redirect URI exactly.
    /// </summary>
    [Required]
    [Url]
    public required string RedirectUri { get; init; }
}
