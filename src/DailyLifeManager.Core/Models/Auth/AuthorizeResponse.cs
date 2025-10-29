namespace DailyLifeManager.Core.Models.Auth;

/// <summary>
/// Response model containing the OAuth authorization URL and state.
/// </summary>
public sealed record AuthorizeResponse
{
    /// <summary>
    /// Gets the authorization URL where the user should be redirected.
    /// </summary>
    public required string AuthorizationUrl { get; init; }

    /// <summary>
    /// Gets the state parameter for CSRF protection.
    /// The client must include this when exchanging the authorization code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    /// Gets the OAuth provider being authorized.
    /// </summary>
    public required OAuthProvider Provider { get; init; }

    /// <summary>
    /// Gets the timestamp when the authorization request was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
