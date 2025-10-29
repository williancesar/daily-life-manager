using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using DailyLifeManager.Infrastructure.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Agent.Http;

/// <summary>
/// Factory for creating HTTP clients with automatic OAuth token injection.
/// Creates HttpClient instances configured with OAuthTokenHandler for seamless authentication.
/// </summary>
public sealed class AuthenticatedHttpClientFactory
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AuthenticatedHttpClientFactory> _logger;

    /// <summary>
    /// Default timeout for HTTP requests in seconds.
    /// </summary>
    private const int DefaultTimeoutSeconds = 30;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthenticatedHttpClientFactory"/> class.
    /// </summary>
    /// <param name="serviceProvider">The service provider for creating scoped services.</param>
    /// <param name="logger">The logger instance.</param>
    public AuthenticatedHttpClientFactory(
        IServiceProvider serviceProvider,
        ILogger<AuthenticatedHttpClientFactory> logger)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Creates an HTTP client configured for Google APIs with automatic OAuth token injection.
    /// </summary>
    /// <param name="userId">The user ID whose OAuth token should be used.</param>
    /// <param name="timeoutSeconds">Request timeout in seconds (default: 30).</param>
    /// <returns>An HttpClient configured for Google API access.</returns>
    /// <exception cref="ArgumentException">Thrown when userId is empty.</exception>
    public HttpClient CreateGoogleClient(Guid userId, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _logger.LogDebug("Creating Google API HttpClient for user {UserId}", userId);

        var handler = CreateOAuthTokenHandler(userId, OAuthProvider.Google);

        var client = new HttpClient(handler, disposeHandler: true)
        {
            BaseAddress = new Uri("https://www.googleapis.com/"),
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        // Add common headers for Google APIs
        client.DefaultRequestHeaders.Add("Accept", "application/json");

        _logger.LogInformation(
            "Created Google API HttpClient for user {UserId} with {Timeout}s timeout",
            userId,
            timeoutSeconds);

        return client;
    }

    /// <summary>
    /// Creates an HTTP client configured for Todoist API with automatic OAuth token injection.
    /// </summary>
    /// <param name="userId">The user ID whose OAuth token should be used.</param>
    /// <param name="timeoutSeconds">Request timeout in seconds (default: 30).</param>
    /// <returns>An HttpClient configured for Todoist API access.</returns>
    /// <exception cref="ArgumentException">Thrown when userId is empty.</exception>
    public HttpClient CreateTodoistClient(Guid userId, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _logger.LogDebug("Creating Todoist API HttpClient for user {UserId}", userId);

        var handler = CreateOAuthTokenHandler(userId, OAuthProvider.Todoist);

        var client = new HttpClient(handler, disposeHandler: true)
        {
            BaseAddress = new Uri("https://api.todoist.com/rest/v2/"),
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        // Add common headers for Todoist API
        client.DefaultRequestHeaders.Add("Accept", "application/json");

        _logger.LogInformation(
            "Created Todoist API HttpClient for user {UserId} with {Timeout}s timeout",
            userId,
            timeoutSeconds);

        return client;
    }

    /// <summary>
    /// Creates an HTTP client for any supported OAuth provider with automatic token injection.
    /// </summary>
    /// <param name="userId">The user ID whose OAuth token should be used.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <param name="timeoutSeconds">Request timeout in seconds (default: 30).</param>
    /// <returns>An HttpClient configured for the specified provider.</returns>
    /// <exception cref="ArgumentException">Thrown when userId is empty or provider is not supported.</exception>
    public HttpClient CreateClient(Guid userId, OAuthProvider provider, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _logger.LogDebug(
            "Creating authenticated HttpClient for user {UserId}, provider {Provider}",
            userId,
            provider);

        return provider switch
        {
            OAuthProvider.Google => CreateGoogleClient(userId, timeoutSeconds),
            OAuthProvider.Todoist => CreateTodoistClient(userId, timeoutSeconds),
            OAuthProvider.Outlook => CreateOutlookClient(userId, timeoutSeconds),
            OAuthProvider.Slack => CreateSlackClient(userId, timeoutSeconds),
            _ => throw new ArgumentException($"Unsupported OAuth provider: {provider}", nameof(provider))
        };
    }

    /// <summary>
    /// Creates an HTTP client configured for Microsoft Outlook/Graph API with automatic OAuth token injection.
    /// </summary>
    /// <param name="userId">The user ID whose OAuth token should be used.</param>
    /// <param name="timeoutSeconds">Request timeout in seconds (default: 30).</param>
    /// <returns>An HttpClient configured for Microsoft Graph API access.</returns>
    /// <exception cref="ArgumentException">Thrown when userId is empty.</exception>
    public HttpClient CreateOutlookClient(Guid userId, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _logger.LogDebug("Creating Microsoft Graph API HttpClient for user {UserId}", userId);

        var handler = CreateOAuthTokenHandler(userId, OAuthProvider.Outlook);

        var client = new HttpClient(handler, disposeHandler: true)
        {
            BaseAddress = new Uri("https://graph.microsoft.com/v1.0/"),
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        // Add common headers for Microsoft Graph API
        client.DefaultRequestHeaders.Add("Accept", "application/json");

        _logger.LogInformation(
            "Created Microsoft Graph API HttpClient for user {UserId} with {Timeout}s timeout",
            userId,
            timeoutSeconds);

        return client;
    }

    /// <summary>
    /// Creates an HTTP client configured for Slack API with automatic OAuth token injection.
    /// </summary>
    /// <param name="userId">The user ID whose OAuth token should be used.</param>
    /// <param name="timeoutSeconds">Request timeout in seconds (default: 30).</param>
    /// <returns>An HttpClient configured for Slack API access.</returns>
    /// <exception cref="ArgumentException">Thrown when userId is empty.</exception>
    public HttpClient CreateSlackClient(Guid userId, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _logger.LogDebug("Creating Slack API HttpClient for user {UserId}", userId);

        var handler = CreateOAuthTokenHandler(userId, OAuthProvider.Slack);

        var client = new HttpClient(handler, disposeHandler: true)
        {
            BaseAddress = new Uri("https://slack.com/api/"),
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        // Add common headers for Slack API
        client.DefaultRequestHeaders.Add("Accept", "application/json");

        _logger.LogInformation(
            "Created Slack API HttpClient for user {UserId} with {Timeout}s timeout",
            userId,
            timeoutSeconds);

        return client;
    }

    /// <summary>
    /// Creates and configures an OAuthTokenHandler for the specified user and provider.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="provider">The OAuth provider.</param>
    /// <returns>A configured OAuthTokenHandler instance.</returns>
    private OAuthTokenHandler CreateOAuthTokenHandler(Guid userId, OAuthProvider provider)
    {
        // Create a new scope to get scoped services
        var scope = _serviceProvider.CreateScope();

        var tokenManager = scope.ServiceProvider.GetRequiredService<ITokenManager>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<OAuthTokenHandler>>();

        var handler = new OAuthTokenHandler(tokenManager, logger);
        handler.Configure(userId, provider);

        _logger.LogDebug(
            "Created and configured OAuthTokenHandler for user {UserId}, provider {Provider}",
            userId,
            provider);

        return handler;
    }
}
