using System.Text.Json;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services;

/// <summary>
/// Implementation of preference service with caching and validation.
/// </summary>
public sealed class PreferenceService : IPreferenceService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<PreferenceService> _logger;
    private readonly string _preferencesDirectory;
    private readonly JsonSerializerOptions _jsonOptions;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Initializes a new instance of the <see cref="PreferenceService"/> class.
    /// </summary>
    /// <param name="cache">Memory cache for storing preferences.</param>
    /// <param name="logger">Logger instance.</param>
    /// <param name="preferencesDirectory">Directory path for storing preference files. Defaults to ~/.dailylifemanager/preferences</param>
    public PreferenceService(
        IMemoryCache cache,
        ILogger<PreferenceService> logger,
        string? preferencesDirectory = null)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _preferencesDirectory = preferencesDirectory ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".dailylifemanager", "preferences");

        EnsureDirectoryExists();

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };
    }

    /// <inheritdoc/>
    public async Task<UserPreferences?> GetPreferencesAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var cacheKey = GetCacheKey(userId);

        // Try to get from cache first
        if (_cache.TryGetValue<UserPreferences>(cacheKey, out var cachedPreferences))
        {
            _logger.LogDebug("Retrieved preferences for user {UserId} from cache", userId);
            return cachedPreferences;
        }

        // Load from file system
        var filePath = GetPreferenceFilePath(userId);
        if (!File.Exists(filePath))
        {
            _logger.LogInformation("No preferences file found for user {UserId}", userId);
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(filePath, cancellationToken);
            var preferences = JsonSerializer.Deserialize<UserPreferences>(json, _jsonOptions);

            if (preferences != null)
            {
                // Cache the preferences
                _cache.Set(cacheKey, preferences, CacheDuration);
                _logger.LogDebug("Loaded and cached preferences for user {UserId}", userId);
            }

            return preferences;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading preferences for user {UserId}", userId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<UserPreferences> SavePreferencesAsync(UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        // Validate before saving
        var validationResult = ValidatePreferences(preferences);
        if (!validationResult.IsValid)
        {
            var errorMessages = string.Join(", ", validationResult.Errors.Select(e => $"{e.Field}: {e.Message}"));
            throw new InvalidOperationException($"Preference validation failed: {errorMessages}");
        }

        // Update timestamp and version - create new instance since it's not a record
        var updatedPreferences = new UserPreferences
        {
            Id = preferences.Id,
            UserId = preferences.UserId,
            WorkingHours = preferences.WorkingHours,
            TaskCategories = preferences.TaskCategories,
            PriorityRules = preferences.PriorityRules,
            TaskFilters = preferences.TaskFilters,
            NotificationPreferences = preferences.NotificationPreferences,
            CreatedAt = preferences.CreatedAt,
            UpdatedAt = DateTime.UtcNow,
            Version = preferences.Version + 1
        };

        var filePath = GetPreferenceFilePath(preferences.UserId);

        try
        {
            var json = JsonSerializer.Serialize(updatedPreferences, _jsonOptions);
            await File.WriteAllTextAsync(filePath, json, cancellationToken);

            // Update cache
            var cacheKey = GetCacheKey(preferences.UserId);
            _cache.Set(cacheKey, updatedPreferences, CacheDuration);

            _logger.LogInformation("Saved preferences for user {UserId}, version {Version}",
                preferences.UserId, updatedPreferences.Version);

            return updatedPreferences;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving preferences for user {UserId}", preferences.UserId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<UserPreferences> UpdatePreferencesAsync(
        string userId,
        Dictionary<string, object> updates,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(updates);

        var preferences = await GetPreferencesAsync(userId, cancellationToken)
            ?? DefaultPreferences.Create(userId);

        // Apply updates using JSON merge
        var currentJson = JsonSerializer.Serialize(preferences, _jsonOptions);
        var currentDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(currentJson, _jsonOptions)!;

        foreach (var (key, value) in updates)
        {
            var valueJson = JsonSerializer.SerializeToElement(value, _jsonOptions);
            currentDict[key] = valueJson;
        }

        var updatedJson = JsonSerializer.Serialize(currentDict, _jsonOptions);
        var updatedPreferences = JsonSerializer.Deserialize<UserPreferences>(updatedJson, _jsonOptions)!;

        return await SavePreferencesAsync(updatedPreferences, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeletePreferencesAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var filePath = GetPreferenceFilePath(userId);
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
            _logger.LogInformation("Deleted preferences for user {UserId}", userId);
        }

        // Remove from cache
        var cacheKey = GetCacheKey(userId);
        _cache.Remove(cacheKey);

        await Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<UserPreferences> ResetToDefaultsAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var defaultPreferences = DefaultPreferences.Create(userId);
        return await SavePreferencesAsync(defaultPreferences, cancellationToken);
    }

    /// <inheritdoc/>
    public PreferenceValidationResult ValidatePreferences(UserPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        var result = new PreferenceValidationResult();

        // Validate UserId
        if (string.IsNullOrWhiteSpace(preferences.UserId))
        {
            result.AddError(nameof(preferences.UserId), "UserId is required");
        }

        // Validate WorkingHours
        ValidateWorkingHours(preferences.WorkingHours, result);

        // Validate TaskCategories
        ValidateTaskCategories(preferences.TaskCategories, result);

        // Validate PriorityRules
        ValidatePriorityRules(preferences.PriorityRules, result);

        // Validate TaskFilters
        ValidateTaskFilters(preferences.TaskFilters, result);

        // Validate NotificationPreferences
        ValidateNotificationPreferences(preferences.NotificationPreferences, result);

        return result;
    }

    /// <inheritdoc/>
    public async Task<string> ExportPreferencesAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var preferences = await GetPreferencesAsync(userId, cancellationToken);
        if (preferences == null)
        {
            throw new InvalidOperationException($"No preferences found for user {userId}");
        }

        return JsonSerializer.Serialize(preferences, _jsonOptions);
    }

    /// <inheritdoc/>
    public async Task<UserPreferences> ImportPreferencesAsync(string userId, string json, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        try
        {
            var preferences = JsonSerializer.Deserialize<UserPreferences>(json, _jsonOptions);
            if (preferences == null)
            {
                throw new InvalidOperationException("Failed to deserialize preferences");
            }

            // Override userId to match the target user - create new instance
            var updatedPreferences = new UserPreferences
            {
                Id = preferences.Id,
                UserId = userId,
                WorkingHours = preferences.WorkingHours,
                TaskCategories = preferences.TaskCategories,
                PriorityRules = preferences.PriorityRules,
                TaskFilters = preferences.TaskFilters,
                NotificationPreferences = preferences.NotificationPreferences,
                CreatedAt = preferences.CreatedAt,
                UpdatedAt = preferences.UpdatedAt,
                Version = preferences.Version
            };

            return await SavePreferencesAsync(updatedPreferences, cancellationToken);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Error deserializing preferences JSON for user {UserId}", userId);
            throw new InvalidOperationException("Invalid preferences JSON format", ex);
        }
    }

    private void ValidateWorkingHours(WorkingHours workingHours, PreferenceValidationResult result)
    {
        if (!TryParseTime(workingHours.DefaultStart))
        {
            result.AddError($"{nameof(WorkingHours)}.{nameof(WorkingHours.DefaultStart)}",
                "DefaultStart must be in HH:mm format");
        }

        if (!TryParseTime(workingHours.DefaultEnd))
        {
            result.AddError($"{nameof(WorkingHours)}.{nameof(WorkingHours.DefaultEnd)}",
                "DefaultEnd must be in HH:mm format");
        }

        if (workingHours.MaxHoursPerDay <= 0 || workingHours.MaxHoursPerDay > 24)
        {
            result.AddError($"{nameof(WorkingHours)}.{nameof(WorkingHours.MaxHoursPerDay)}",
                "MaxHoursPerDay must be between 0 and 24");
        }
    }

    private void ValidateTaskCategories(TaskCategories categories, PreferenceValidationResult result)
    {
        if (categories.EnabledCategories.Count == 0)
        {
            result.AddError($"{nameof(TaskCategories)}.{nameof(TaskCategories.EnabledCategories)}",
                "At least one category must be enabled");
        }

        if (string.IsNullOrWhiteSpace(categories.DefaultCategory))
        {
            result.AddError($"{nameof(TaskCategories)}.{nameof(TaskCategories.DefaultCategory)}",
                "DefaultCategory is required");
        }
    }

    private void ValidatePriorityRules(PriorityRules rules, PreferenceValidationResult result)
    {
        if (rules.PriorityFactors.Count == 0)
        {
            result.AddError($"{nameof(PriorityRules)}.{nameof(PriorityRules.PriorityFactors)}",
                "At least one priority factor must be specified");
        }

        var validFactors = new[] { "deadline", "importance", "effort", "dependencies", "category" };
        var invalidFactors = rules.PriorityFactors.Where(f => !validFactors.Contains(f.ToLowerInvariant())).ToList();

        if (invalidFactors.Any())
        {
            result.AddError($"{nameof(PriorityRules)}.{nameof(PriorityRules.PriorityFactors)}",
                $"Invalid priority factors: {string.Join(", ", invalidFactors)}");
        }

        if (rules.DeadlineUrgencyThreshold < 0)
        {
            result.AddError($"{nameof(PriorityRules)}.{nameof(PriorityRules.DeadlineUrgencyThreshold)}",
                "DeadlineUrgencyThreshold must be non-negative");
        }
    }

    private void ValidateTaskFilters(TaskFilters filters, PreferenceValidationResult result)
    {
        if (filters.MaxTasksPerDay <= 0)
        {
            result.AddError($"{nameof(TaskFilters)}.{nameof(TaskFilters.MaxTasksPerDay)}",
                "MaxTasksPerDay must be greater than 0");
        }

        if (filters.MinPriorityLevel < 1 || filters.MinPriorityLevel > 5)
        {
            result.AddError($"{nameof(TaskFilters)}.{nameof(TaskFilters.MinPriorityLevel)}",
                "MinPriorityLevel must be between 1 and 5");
        }
    }

    private void ValidateNotificationPreferences(NotificationPreferences notifications, PreferenceValidationResult result)
    {
        if (notifications.DailySummary?.Enabled == true)
        {
            if (!TryParseTime(notifications.DailySummary.Time))
            {
                result.AddError($"{nameof(NotificationPreferences)}.{nameof(NotificationPreferences.DailySummary)}.Time",
                    "DailySummary time must be in HH:mm format");
            }
        }
    }

    private static bool TryParseTime(string timeString)
    {
        return TimeOnly.TryParseExact(timeString, "HH:mm", out _);
    }

    private void EnsureDirectoryExists()
    {
        if (!Directory.Exists(_preferencesDirectory))
        {
            Directory.CreateDirectory(_preferencesDirectory);
            _logger.LogInformation("Created preferences directory: {Directory}", _preferencesDirectory);
        }
    }

    private string GetPreferenceFilePath(string userId)
    {
        var safeUserId = string.Join("_", userId.Split(Path.GetInvalidFileNameChars()));
        return Path.Combine(_preferencesDirectory, $"preferences_{safeUserId}.json");
    }

    private static string GetCacheKey(string userId) => $"preferences_{userId}";
}
