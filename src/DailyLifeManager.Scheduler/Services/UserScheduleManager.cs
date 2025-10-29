using DailyLifeManager.Infrastructure.Data;
using DailyLifeManager.Scheduler.Configuration;
using DailyLifeManager.Scheduler.Helpers;
using DailyLifeManager.Scheduler.Jobs;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DailyLifeManager.Scheduler.Services;

/// <summary>
/// Manages user-specific recurring job schedules.
/// </summary>
public interface IUserScheduleManager
{
    /// <summary>
    /// Synchronizes all active user schedules from the database.
    /// Creates, updates, or removes recurring jobs based on user preferences.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SyncAllUserSchedulesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Synchronizes a specific user's schedule.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SyncUserScheduleAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a user's scheduled job.
    /// </summary>
    /// <param name="userId">User ID.</param>
    Task RemoveUserScheduleAsync(Guid userId);

    /// <summary>
    /// Gets the list of users who have scheduled jobs.
    /// </summary>
    /// <returns>List of user IDs with active schedules.</returns>
    Task<List<Guid>> GetScheduledUsersAsync();
}

/// <summary>
/// Implementation of user schedule manager.
/// Orchestrates the synchronization of user preferences to Hangfire recurring jobs.
/// </summary>
public sealed class UserScheduleManager : IUserScheduleManager
{
    private readonly ILogger<UserScheduleManager> _logger;
    private readonly IRecurringJobManager _recurringJobManager;
    private readonly DailyLifeManagerDbContext _dbContext;
    private readonly IOptions<SchedulerOptions> _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserScheduleManager"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    /// <param name="recurringJobManager">Hangfire recurring job manager.</param>
    /// <param name="dbContext">Database context.</param>
    /// <param name="options">Scheduler options.</param>
    public UserScheduleManager(
        ILogger<UserScheduleManager> logger,
        IRecurringJobManager recurringJobManager,
        DailyLifeManagerDbContext dbContext,
        IOptions<SchedulerOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _recurringJobManager = recurringJobManager ?? throw new ArgumentNullException(nameof(recurringJobManager));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public async Task SyncAllUserSchedulesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting user schedule synchronization");

        var activeUsers = await _dbContext.UserPreferences
            .Where(u => u.IsActive)
            .Select(u => new
            {
                u.UserId,
                u.NotificationPreferences,
                u.Timezone
            })
            .ToListAsync(cancellationToken);

        _logger.LogInformation("Found {Count} active users to synchronize", activeUsers.Count);

        var scheduledCount = 0;
        var skippedCount = 0;
        var errorCount = 0;

        foreach (var user in activeUsers)
        {
            try
            {
                var (enabled, time) = ExtractScheduleFromPreferences(user.NotificationPreferences);

                if (enabled && !string.IsNullOrWhiteSpace(time))
                {
                    await CreateOrUpdateUserScheduleAsync(user.UserId, time, user.Timezone);
                    scheduledCount++;

                    _logger.LogDebug(
                        "Scheduled job for user {UserId} at {Time} ({Timezone})",
                        user.UserId, time, user.Timezone);
                }
                else
                {
                    // Remove job if summary is disabled or time is not set
                    _recurringJobManager.RemoveIfExists(GetJobId(user.UserId));
                    skippedCount++;

                    _logger.LogDebug(
                        "Removed/skipped schedule for user {UserId} (summary disabled or no time set)",
                        user.UserId);
                }
            }
            catch (Exception ex)
            {
                errorCount++;
                _logger.LogWarning(
                    ex,
                    "Failed to synchronize schedule for user {UserId}",
                    user.UserId);
            }
        }

        _logger.LogInformation(
            "Schedule synchronization complete. Scheduled: {Scheduled}, Skipped: {Skipped}, Errors: {Errors}",
            scheduledCount, skippedCount, errorCount);
    }

    /// <inheritdoc />
    public async Task SyncUserScheduleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Synchronizing schedule for user {UserId}", userId);

        var user = await _dbContext.UserPreferences
            .Where(u => u.UserId == userId && u.IsActive)
            .Select(u => new
            {
                u.UserId,
                u.NotificationPreferences,
                u.Timezone
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (user == null)
        {
            _logger.LogWarning("User {UserId} not found or inactive", userId);
            _recurringJobManager.RemoveIfExists(GetJobId(userId));
            return;
        }

        var (enabled, time) = ExtractScheduleFromPreferences(user.NotificationPreferences);

        if (enabled && !string.IsNullOrWhiteSpace(time))
        {
            await CreateOrUpdateUserScheduleAsync(user.UserId, time, user.Timezone);

            _logger.LogInformation(
                "Updated schedule for user {UserId} to {Time} ({Timezone})",
                userId, time, user.Timezone);
        }
        else
        {
            _recurringJobManager.RemoveIfExists(GetJobId(userId));

            _logger.LogInformation(
                "Removed schedule for user {UserId} (summary disabled or no time set)",
                userId);
        }
    }

    /// <inheritdoc />
    public Task RemoveUserScheduleAsync(Guid userId)
    {
        _recurringJobManager.RemoveIfExists(GetJobId(userId));
        _logger.LogInformation("Removed schedule for user {UserId}", userId);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetScheduledUsersAsync()
    {
        // Query database for users with active schedules
        var users = await _dbContext.UserPreferences
            .Where(u => u.IsActive)
            .Select(u => new
            {
                u.UserId,
                u.NotificationPreferences
            })
            .ToListAsync();

        var scheduledUsers = new List<Guid>();

        foreach (var user in users)
        {
            var (enabled, time) = ExtractScheduleFromPreferences(user.NotificationPreferences);
            if (enabled && !string.IsNullOrWhiteSpace(time))
            {
                scheduledUsers.Add(user.UserId);
            }
        }

        return scheduledUsers;
    }

    /// <summary>
    /// Creates or updates a recurring job for the specified user.
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <param name="timeString">Time in HH:mm format.</param>
    /// <param name="timezone">IANA timezone identifier.</param>
    private Task CreateOrUpdateUserScheduleAsync(Guid userId, string timeString, string timezone)
    {
        try
        {
            var cronExpression = CronExpressionBuilder.Build(timeString);
            var timezoneInfo = TimezoneHelper.GetTimeZoneInfo(timezone);

            _recurringJobManager.AddOrUpdate<IDailyTodoJob>(
                recurringJobId: GetJobId(userId),
                methodCall: job => job.ExecuteAsync(userId, null, CancellationToken.None),
                cronExpression: cronExpression,
                options: new RecurringJobOptions
                {
                    TimeZone = timezoneInfo
                });

            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to create/update schedule for user {UserId}. Time: {Time}, Timezone: {Timezone}",
                userId, timeString, timezone);
            throw;
        }
    }

    /// <summary>
    /// Extracts schedule settings from notification preferences JSONB.
    /// Returns tuple of (enabled, time).
    /// </summary>
    /// <param name="notificationPrefs">Notification preferences JSON document.</param>
    /// <returns>Tuple indicating if summary is enabled and the configured time.</returns>
    private (bool enabled, string time) ExtractScheduleFromPreferences(System.Text.Json.JsonDocument notificationPrefs)
    {
        try
        {
            if (!notificationPrefs.RootElement.TryGetProperty("summary", out var summaryElement))
            {
                _logger.LogDebug("No 'summary' property found in notification preferences");
                return (false, _options.Value.DefaultExecutionTime);
            }

            var enabled = summaryElement.TryGetProperty("enabled", out var enabledProp)
                && enabledProp.GetBoolean();

            var time = summaryElement.TryGetProperty("time", out var timeProp)
                ? timeProp.GetString() ?? _options.Value.DefaultExecutionTime
                : _options.Value.DefaultExecutionTime;

            return (enabled, time);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to extract schedule from preferences, using defaults");
            return (false, _options.Value.DefaultExecutionTime);
        }
    }

    /// <summary>
    /// Gets the Hangfire job ID for a user.
    /// Convention: "daily-todo-{userId}".
    /// </summary>
    /// <param name="userId">User ID.</param>
    /// <returns>Job ID string.</returns>
    private static string GetJobId(Guid userId) => $"daily-todo-{userId}";
}
