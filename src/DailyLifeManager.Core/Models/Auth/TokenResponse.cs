namespace DailyLifeManager.Core.Models.Auth;

/// <summary>
/// Response model containing OAuth tokens and metadata.
/// </summary>
public sealed record TokenResponse
{
    /// <summary>
    /// Gets the access token used to authenticate API requests.
    /// This token has a limited lifetime and should be stored securely.
    /// </summary>
    public required string AccessToken { get; init; }

    /// <summary>
    /// Gets the refresh token used to obtain new access tokens.
    /// This token typically has a longer lifetime or may be permanent.
    /// </summary>
    public string? RefreshToken { get; init; }

    /// <summary>
    /// Gets the number of seconds until the access token expires.
    /// </summary>
    public int ExpiresIn { get; init; }

    /// <summary>
    /// Gets the scopes granted by the OAuth provider.
    /// May differ from requested scopes if the user denied some permissions.
    /// </summary>
    public string[] Scopes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the timestamp when the token was issued.
    /// </summary>
    public DateTimeOffset IssuedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Gets the token type (typically "Bearer").
    /// </summary>
    public string TokenType { get; init; } = "Bearer";

    /// <summary>
    /// Gets the provider-specific user ID, if available.
    /// </summary>
    public string? ProviderUserId { get; init; }

    /// <summary>
    /// Gets the calculated expiration time of the access token.
    /// </summary>
    public DateTimeOffset ExpiresAt => IssuedAt.AddSeconds(ExpiresIn);
}
