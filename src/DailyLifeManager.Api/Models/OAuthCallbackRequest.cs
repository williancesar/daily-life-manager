using System.ComponentModel.DataAnnotations;

namespace DailyLifeManager.Api.Models;

/// <summary>
/// Request model for OAuth callback endpoint.
/// Contains the authorization code and state returned by the OAuth provider.
/// </summary>
public sealed record OAuthCallbackRequest
{
    /// <summary>
    /// Gets the authorization code returned by the OAuth provider.
    /// This code is exchanged for access and refresh tokens.
    /// </summary>
    [Required]
    public required string Code { get; init; }

    /// <summary>
    /// Gets the state parameter for CSRF protection.
    /// Must match the state generated during the authorization request.
    /// </summary>
    [Required]
    public required string State { get; init; }
}
