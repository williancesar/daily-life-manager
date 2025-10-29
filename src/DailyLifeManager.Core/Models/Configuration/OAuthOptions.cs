using System.ComponentModel.DataAnnotations;

namespace DailyLifeManager.Core.Models.Configuration;

/// <summary>
/// OAuth configuration options for all supported providers.
/// </summary>
public sealed class OAuthOptions
{
    /// <summary>
    /// Configuration section name for binding from appsettings.json.
    /// </summary>
    public const string SectionName = "OAuth";

    /// <summary>
    /// Gets or sets the Google OAuth configuration.
    /// </summary>
    [Required]
    public required GoogleOAuthConfig Google { get; set; }

    /// <summary>
    /// Gets or sets the Todoist OAuth configuration.
    /// </summary>
    [Required]
    public required TodoistOAuthConfig Todoist { get; set; }

    /// <summary>
    /// Gets or sets the security-related OAuth configuration.
    /// </summary>
    [Required]
    public required OAuthSecurityConfig Security { get; set; }
}

/// <summary>
/// Google OAuth provider configuration.
/// </summary>
public sealed class GoogleOAuthConfig
{
    /// <summary>
    /// Gets or sets the Google OAuth client ID.
    /// </summary>
    [Required]
    public required string ClientId { get; set; }

    /// <summary>
    /// Gets or sets the Google OAuth client secret.
    /// Should be stored in user secrets or environment variables.
    /// </summary>
    [Required]
    public required string ClientSecret { get; set; }

    /// <summary>
    /// Gets or sets the redirect URI for OAuth callbacks.
    /// Must match the URI registered in Google Cloud Console.
    /// </summary>
    [Required]
    [Url]
    public required string RedirectUri { get; set; }

    /// <summary>
    /// Gets or sets the default scopes to request.
    /// </summary>
    [Required]
    [MinLength(1)]
    public required string[] Scopes { get; set; }

    /// <summary>
    /// Gets or sets the Google OAuth authorization endpoint.
    /// </summary>
    public string AuthorizationEndpoint { get; set; } = "https://accounts.google.com/o/oauth2/v2/auth";

    /// <summary>
    /// Gets or sets the Google OAuth token endpoint.
    /// </summary>
    public string TokenEndpoint { get; set; } = "https://oauth2.googleapis.com/token";

    /// <summary>
    /// Gets or sets the Google OAuth token revocation endpoint.
    /// </summary>
    public string RevocationEndpoint { get; set; } = "https://oauth2.googleapis.com/revoke";
}

/// <summary>
/// Todoist OAuth provider configuration.
/// </summary>
public sealed class TodoistOAuthConfig
{
    /// <summary>
    /// Gets or sets the Todoist OAuth client ID.
    /// </summary>
    [Required]
    public required string ClientId { get; set; }

    /// <summary>
    /// Gets or sets the Todoist OAuth client secret.
    /// Should be stored in user secrets or environment variables.
    /// </summary>
    [Required]
    public required string ClientSecret { get; set; }

    /// <summary>
    /// Gets or sets the redirect URI for OAuth callbacks.
    /// Must match the URI registered in Todoist app settings.
    /// </summary>
    [Required]
    [Url]
    public required string RedirectUri { get; set; }

    /// <summary>
    /// Gets or sets the default scopes to request.
    /// </summary>
    [Required]
    [MinLength(1)]
    public required string[] Scopes { get; set; }

    /// <summary>
    /// Gets or sets the Todoist OAuth authorization endpoint.
    /// </summary>
    public string AuthorizationEndpoint { get; set; } = "https://todoist.com/oauth/authorize";

    /// <summary>
    /// Gets or sets the Todoist OAuth token endpoint.
    /// </summary>
    public string TokenEndpoint { get; set; } = "https://todoist.com/oauth/access_token";

    /// <summary>
    /// Gets or sets the Todoist OAuth token revocation endpoint.
    /// </summary>
    public string RevocationEndpoint { get; set; } = "https://todoist.com/oauth/revoke";
}

/// <summary>
/// OAuth security-related configuration.
/// </summary>
public sealed class OAuthSecurityConfig
{
    /// <summary>
    /// Gets or sets the number of minutes until OAuth state parameters expire.
    /// Default is 15 minutes.
    /// </summary>
    [Range(1, 60)]
    public int StateExpirationMinutes { get; set; } = 15;

    /// <summary>
    /// Gets or sets the number of minutes before token expiration to trigger automatic refresh.
    /// Default is 5 minutes.
    /// </summary>
    [Range(1, 60)]
    public int TokenRefreshWindowMinutes { get; set; } = 5;

    /// <summary>
    /// Gets or sets the maximum number of refresh attempts before marking a token as invalid.
    /// Default is 3.
    /// </summary>
    [Range(1, 10)]
    public int MaxRefreshAttempts { get; set; } = 3;

    /// <summary>
    /// Gets or sets a value indicating whether to use PKCE (Proof Key for Code Exchange).
    /// Should always be true for security. Default is true.
    /// </summary>
    public bool UsePkce { get; set; } = true;
}
