using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using Microsoft.AspNetCore.Mvc;

namespace DailyLifeManager.Api.Controllers;

/// <summary>
/// API controller for managing user preferences.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class PreferencesController : ControllerBase
{
    private readonly IPreferenceService _preferenceService;
    private readonly ILogger<PreferencesController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PreferencesController"/> class.
    /// </summary>
    /// <param name="preferenceService">The preference service.</param>
    /// <param name="logger">Logger instance.</param>
    public PreferencesController(
        IPreferenceService preferenceService,
        ILogger<PreferencesController> logger)
    {
        _preferenceService = preferenceService ?? throw new ArgumentNullException(nameof(preferenceService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Gets user preferences by user ID.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user preferences, or 404 if not found.</returns>
    [HttpGet("{userId}")]
    [ProducesResponseType(typeof(UserPreferences), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserPreferences>> GetPreferences(
        string userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("UserId is required");
        }

        try
        {
            var preferences = await _preferenceService.GetPreferencesAsync(userId, cancellationToken);

            if (preferences == null)
            {
                return NotFound($"No preferences found for user {userId}");
            }

            return Ok(preferences);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving preferences for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Error retrieving preferences");
        }
    }

    /// <summary>
    /// Creates or updates user preferences.
    /// </summary>
    /// <param name="preferences">The preferences to save.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved preferences.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(UserPreferences), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserPreferences>> SavePreferences(
        [FromBody] UserPreferences preferences,
        CancellationToken cancellationToken)
    {
        if (preferences == null)
        {
            return BadRequest("Preferences are required");
        }

        try
        {
            var validationResult = _preferenceService.ValidatePreferences(preferences);

            if (!validationResult.IsValid)
            {
                return BadRequest(new
                {
                    Message = "Validation failed",
                    Errors = validationResult.Errors
                });
            }

            var savedPreferences = await _preferenceService.SavePreferencesAsync(preferences, cancellationToken);
            return Ok(savedPreferences);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving preferences for user {UserId}", preferences.UserId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Error saving preferences");
        }
    }

    /// <summary>
    /// Updates specific preference fields.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="updates">Dictionary of field paths to new values.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The updated preferences.</returns>
    [HttpPatch("{userId}")]
    [ProducesResponseType(typeof(UserPreferences), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserPreferences>> UpdatePreferences(
        string userId,
        [FromBody] Dictionary<string, object> updates,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("UserId is required");
        }

        if (updates == null || updates.Count == 0)
        {
            return BadRequest("Updates are required");
        }

        try
        {
            var updatedPreferences = await _preferenceService.UpdatePreferencesAsync(
                userId,
                updates,
                cancellationToken);

            return Ok(updatedPreferences);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Validation error updating preferences for user {UserId}", userId);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating preferences for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Error updating preferences");
        }
    }

    /// <summary>
    /// Deletes user preferences.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>No content on success.</returns>
    [HttpDelete("{userId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DeletePreferences(
        string userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("UserId is required");
        }

        try
        {
            await _preferenceService.DeletePreferencesAsync(userId, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting preferences for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Error deleting preferences");
        }
    }

    /// <summary>
    /// Resets user preferences to defaults.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The reset preferences with default values.</returns>
    [HttpPost("{userId}/reset")]
    [ProducesResponseType(typeof(UserPreferences), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserPreferences>> ResetToDefaults(
        string userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("UserId is required");
        }

        try
        {
            var defaultPreferences = await _preferenceService.ResetToDefaultsAsync(userId, cancellationToken);
            return Ok(defaultPreferences);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting preferences for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Error resetting preferences");
        }
    }

    /// <summary>
    /// Validates user preferences.
    /// </summary>
    /// <param name="preferences">The preferences to validate.</param>
    /// <returns>Validation result.</returns>
    [HttpPost("validate")]
    [ProducesResponseType(typeof(PreferenceValidationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<PreferenceValidationResult> ValidatePreferences(
        [FromBody] UserPreferences preferences)
    {
        if (preferences == null)
        {
            return BadRequest("Preferences are required");
        }

        try
        {
            var validationResult = _preferenceService.ValidatePreferences(preferences);
            return Ok(validationResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating preferences");
            return StatusCode(StatusCodes.Status500InternalServerError, "Error validating preferences");
        }
    }

    /// <summary>
    /// Exports user preferences as JSON.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>JSON representation of preferences.</returns>
    [HttpGet("{userId}/export")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<string>> ExportPreferences(
        string userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("UserId is required");
        }

        try
        {
            var json = await _preferenceService.ExportPreferencesAsync(userId, cancellationToken);
            return Ok(json);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "No preferences found to export for user {UserId}", userId);
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting preferences for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Error exporting preferences");
        }
    }

    /// <summary>
    /// Imports user preferences from JSON.
    /// </summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="request">Request containing JSON preferences.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The imported preferences.</returns>
    [HttpPost("{userId}/import")]
    [ProducesResponseType(typeof(UserPreferences), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserPreferences>> ImportPreferences(
        string userId,
        [FromBody] ImportPreferencesRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("UserId is required");
        }

        if (string.IsNullOrWhiteSpace(request?.Json))
        {
            return BadRequest("JSON is required");
        }

        try
        {
            var importedPreferences = await _preferenceService.ImportPreferencesAsync(
                userId,
                request.Json,
                cancellationToken);

            return Ok(importedPreferences);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid JSON format for import for user {UserId}", userId);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing preferences for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Error importing preferences");
        }
    }

    /// <summary>
    /// Gets the default preferences template.
    /// </summary>
    /// <param name="userId">The user identifier to use in the template.</param>
    /// <returns>Default preferences.</returns>
    [HttpGet("defaults/{userId}")]
    [ProducesResponseType(typeof(UserPreferences), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<UserPreferences> GetDefaultPreferences(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("UserId is required");
        }

        try
        {
            var defaultPreferences = DefaultPreferences.Create(userId);
            return Ok(defaultPreferences);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating default preferences");
            return StatusCode(StatusCodes.Status500InternalServerError, "Error creating default preferences");
        }
    }
}

/// <summary>
/// Request model for importing preferences.
/// </summary>
public sealed class ImportPreferencesRequest
{
    /// <summary>
    /// Gets or sets the JSON string containing preferences.
    /// </summary>
    public required string Json { get; init; }
}
