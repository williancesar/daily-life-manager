namespace DailyLifeManager.Core.Models.Auth;

/// <summary>
/// Response model containing the current OAuth authentication status for a user and provider.
/// </summary>
public sealed record AuthStatusResponse
{
    /// <summary>
    /// Gets a value indicating whether the user is currently authenticated with the provider.
    /// </summary>
    public required bool IsAuthenticated { get; init; }

    /// <summary>
    /// Gets the OAuth provider.
    /// </summary>
    public required OAuthProvider Provider { get; init; }

    /// <summary>
    /// Gets the timestamp when the access token expires.
    /// Null if not authenticated or token doesn't expire.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>
    /// Gets the scopes currently granted for this authorization.
    /// </summary>
    public string[] Scopes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the timestamp when the token was last refreshed.
    /// Null if never refreshed.
    /// </summary>
    public DateTimeOffset? LastRefreshed { get; init; }

    /// <summary>
    /// Gets a value indicating whether the token is expired.
    /// </summary>
    public bool IsExpired => ExpiresAt.HasValue && ExpiresAt.Value < DateTimeOffset.UtcNow;

    /// <summary>
    /// Gets a value indicating whether the token needs to be refreshed soon.
    /// Typically true when the token expires within the configured refresh window.
    /// </summary>
    public bool NeedsRefresh { get; init; }

    /// <summary>
    /// Gets the provider-specific user ID, if available.
    /// </summary>
    public string? ProviderUserId { get; init; }

    /// <summary>
    /// Gets the number of times the token has been refreshed.
    /// </summary>
    public int RefreshCount { get; init; }

    /// <summary>
    /// Gets the last error message, if any.
    /// </summary>
    public string? LastError { get; init; }
}
