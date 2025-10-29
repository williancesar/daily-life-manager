using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services;

/// <summary>
/// High-level loader for user preferences with graceful error handling and fallback to defaults.
/// </summary>
public sealed class PreferenceLoader
{
    private readonly IPreferenceService _preferenceService;
    private readonly ILogger<PreferenceLoader> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PreferenceLoader"/> class.
    /// </summary>
    /// <param name="preferenceService">The preference service.</param>
    /// <param name="logger">Logger instance.</param>
    public PreferenceLoader(
        IPreferenceService preferenceService,
        ILogger<PreferenceLoader> logger)
    {
        _preferenceService = preferenceService ?? throw new ArgumentNullException(nameof(preferenceService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Loads user preferences with graceful fallback to defaults if not found or on error.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>User preferences (either loaded or default).</returns>
    public async Task<UserPreferences> LoadPreferencesOrDefaultAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        try
        {
            var preferences = await _preferenceService.GetPreferencesAsync(userId, cancellationToken);

            if (preferences != null)
            {
                _logger.LogInformation("Successfully loaded preferences for user {UserId}", userId);
                return preferences;
            }

            _logger.LogInformation("No preferences found for user {UserId}, creating defaults", userId);
            var defaultPreferences = DefaultPreferences.Create(userId);

            // Save the default preferences for future use
            return await _preferenceService.SavePreferencesAsync(defaultPreferences, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading preferences for user {UserId}, falling back to defaults", userId);

            // Return defaults without saving on error
            return DefaultPreferences.Create(userId);
        }
    }

    /// <summary>
    /// Loads user preferences and applies them to a configuration action.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="configureAction">Action to configure based on preferences.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task LoadAndApplyPreferencesAsync(
        string userId,
        Action<UserPreferences> configureAction,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(configureAction);

        var preferences = await LoadPreferencesOrDefaultAsync(userId, cancellationToken);
        configureAction(preferences);
    }

    /// <summary>
    /// Ensures user preferences exist, creating defaults if necessary.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if preferences were created, false if they already existed.</returns>
    public async Task<bool> EnsurePreferencesExistAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var existing = await _preferenceService.GetPreferencesAsync(userId, cancellationToken);

        if (existing != null)
        {
            return false;
        }

        var defaultPreferences = DefaultPreferences.Create(userId);
        await _preferenceService.SavePreferencesAsync(defaultPreferences, cancellationToken);

        _logger.LogInformation("Created default preferences for user {UserId}", userId);
        return true;
    }

    /// <summary>
    /// Validates existing preferences and repairs them if necessary.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Validation result with any issues found.</returns>
    public async Task<PreferenceValidationResult> ValidateAndRepairAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var preferences = await _preferenceService.GetPreferencesAsync(userId, cancellationToken);

        if (preferences == null)
        {
            _logger.LogWarning("No preferences to validate for user {UserId}", userId);
            return PreferenceValidationResult.Failure(
                new ValidationError
                {
                    Field = "Preferences",
                    Message = "No preferences found"
                });
        }

        var validationResult = _preferenceService.ValidatePreferences(preferences);

        if (!validationResult.IsValid)
        {
            _logger.LogWarning("Preferences validation failed for user {UserId}: {Errors}",
                userId,
                string.Join(", ", validationResult.Errors.Select(e => $"{e.Field}: {e.Message}")));

            // Attempt to repair by resetting to defaults
            _logger.LogInformation("Resetting preferences to defaults for user {UserId}", userId);
            await _preferenceService.ResetToDefaultsAsync(userId, cancellationToken);
        }

        return validationResult;
    }
}
