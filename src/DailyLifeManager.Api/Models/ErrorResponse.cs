namespace DailyLifeManager.Api.Models;

/// <summary>
/// Standardized error response model for API endpoints.
/// </summary>
public sealed record ErrorResponse
{
    /// <summary>
    /// Gets the error code or type.
    /// </summary>
    public required string Error { get; init; }

    /// <summary>
    /// Gets a human-readable description of the error.
    /// </summary>
    public required string ErrorDescription { get; init; }

    /// <summary>
    /// Gets additional error details or context.
    /// </summary>
    public string? Details { get; init; }

    /// <summary>
    /// Gets the timestamp when the error occurred.
    /// </summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
}
