using DailyLifeManager.Core.Models.Auth;

namespace DailyLifeManager.Infrastructure.Auth;

/// <summary>
/// Data stored with an OAuth state parameter for validation.
/// </summary>
public sealed record OAuthStateData
{
    /// <summary>
    /// Gets the user ID who initiated the OAuth flow.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Gets the OAuth provider.
    /// </summary>
    public required OAuthProvider Provider { get; init; }

    /// <summary>
    /// Gets the PKCE code verifier.
    /// </summary>
    public required string CodeVerifier { get; init; }

    /// <summary>
    /// Gets the redirect URI used in the authorization request.
    /// </summary>
    public required string RedirectUri { get; init; }

    /// <summary>
    /// Gets the timestamp when the state was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Gets the timestamp when the state expires.
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>
    /// Gets a value indicating whether the state is expired.
    /// </summary>
    public bool IsExpired => DateTimeOffset.UtcNow > ExpiresAt;
}
