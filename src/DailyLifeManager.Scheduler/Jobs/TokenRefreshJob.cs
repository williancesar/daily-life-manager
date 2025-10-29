using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Scheduler.Jobs;

/// <summary>
/// Background job that periodically refreshes OAuth tokens that are expiring soon.
/// Runs every 15 minutes to check and refresh tokens within the refresh window.
/// </summary>
public interface ITokenRefreshJob
{
    /// <summary>
    /// Executes the token refresh job.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementation of the token refresh job using Hangfire.
/// </summary>
public sealed class TokenRefreshJob : ITokenRefreshJob
{
    private readonly DailyLifeManagerDbContext _context;
    private readonly ITokenManager _tokenManager;
    private readonly ILogger<TokenRefreshJob> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TokenRefreshJob"/> class.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="tokenManager">The token manager service.</param>
    /// <param name="logger">The logger.</param>
    public TokenRefreshJob(
        DailyLifeManagerDbContext context,
        ITokenManager tokenManager,
        ILogger<TokenRefreshJob> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _tokenManager = tokenManager ?? throw new ArgumentNullException(nameof(tokenManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting token refresh job");

        try
        {
            // Query all valid tokens that are within the refresh window
            var tokensNeedingRefresh = await _context.OAuthTokens
                .Where(t => t.IsValid && t.TokenExpiry.HasValue)
                .ToListAsync(cancellationToken);

            _logger.LogInformation(
                "Found {Count} total valid tokens to check for refresh",
                tokensNeedingRefresh.Count);

            var refreshedCount = 0;
            var failedCount = 0;
            var skippedCount = 0;

            foreach (var token in tokensNeedingRefresh)
            {
                // Check if token needs refresh (within 5 min window or expired)
                if (!token.RequiresRefresh && !token.IsExpired)
                {
                    skippedCount++;
                    continue;
                }

                try
                {
                    _logger.LogDebug(
                        "Attempting to refresh token for user {UserId}, provider {Provider}",
                        token.UserId,
                        token.Provider);

                    var refreshedToken = await _tokenManager.RefreshTokenIfNeededAsync(
                        token.UserId,
                        token.Provider,
                        cancellationToken);

                    if (refreshedToken != null)
                    {
                        refreshedCount++;
                        _logger.LogInformation(
                            "Successfully refreshed token for user {UserId}, provider {Provider}",
                            token.UserId,
                            token.Provider);
                    }
                    else
                    {
                        failedCount++;
                        _logger.LogWarning(
                            "Failed to refresh token for user {UserId}, provider {Provider}",
                            token.UserId,
                            token.Provider);
                    }
                }
                catch (Exception ex)
                {
                    failedCount++;
                    _logger.LogError(
                        ex,
                        "Exception occurred while refreshing token for user {UserId}, provider {Provider}",
                        token.UserId,
                        token.Provider);
                }
            }

            _logger.LogInformation(
                "Token refresh job completed. Refreshed: {RefreshedCount}, Failed: {FailedCount}, Skipped: {SkippedCount}",
                refreshedCount,
                failedCount,
                skippedCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Token refresh job failed with exception");
            throw;
        }
    }
}
