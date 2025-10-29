using DailyLifeManager.Core.Models.Preferences;

namespace DailyLifeManager.Core.Interfaces.Services;

/// <summary>
/// Service interface for managing user preferences.
/// </summary>
public interface IPreferenceService
{
    /// <summary>
    /// Retrieves user preferences by user ID.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user preferences, or null if not found.</returns>
    Task<UserPreferences?> GetPreferencesAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates user preferences.
    /// </summary>
    /// <param name="preferences">The preferences to save.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved preferences.</returns>
    Task<UserPreferences> SavePreferencesAsync(UserPreferences preferences, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates specific preferences fields without replacing the entire object.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="updates">Dictionary of field paths to new values.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The updated preferences.</returns>
    Task<UserPreferences> UpdatePreferencesAsync(
        string userId,
        Dictionary<string, object> updates,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes user preferences.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeletePreferencesAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resets user preferences to defaults.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The reset preferences with default values.</returns>
    Task<UserPreferences> ResetToDefaultsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates user preferences against business rules.
    /// </summary>
    /// <param name="preferences">The preferences to validate.</param>
    /// <returns>A validation result containing any errors found.</returns>
    PreferenceValidationResult ValidatePreferences(UserPreferences preferences);

    /// <summary>
    /// Exports user preferences to JSON format.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>JSON string representation of the preferences.</returns>
    Task<string> ExportPreferencesAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Imports user preferences from JSON format.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="json">JSON string containing preferences.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The imported and saved preferences.</returns>
    Task<UserPreferences> ImportPreferencesAsync(string userId, string json, CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents the result of preference validation.
/// </summary>
public sealed class PreferenceValidationResult
{
    /// <summary>
    /// Gets a value indicating whether the validation succeeded.
    /// </summary>
    public bool IsValid => Errors.Count == 0;

    /// <summary>
    /// Gets the list of validation errors.
    /// </summary>
    public List<ValidationError> Errors { get; init; } = new();

    /// <summary>
    /// Creates a successful validation result.
    /// </summary>
    public static PreferenceValidationResult Success() => new();

    /// <summary>
    /// Creates a failed validation result with the specified errors.
    /// </summary>
    public static PreferenceValidationResult Failure(params ValidationError[] errors)
    {
        return new PreferenceValidationResult
        {
            Errors = new List<ValidationError>(errors)
        };
    }

    /// <summary>
    /// Adds a validation error to the result.
    /// </summary>
    public void AddError(string field, string message)
    {
        Errors.Add(new ValidationError { Field = field, Message = message });
    }
}

/// <summary>
/// Represents a single validation error.
/// </summary>
public sealed class ValidationError
{
    /// <summary>
    /// Gets or sets the field that failed validation.
    /// </summary>
    public required string Field { get; init; }

    /// <summary>
    /// Gets or sets the validation error message.
    /// </summary>
    public required string Message { get; init; }
}
