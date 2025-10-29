namespace DailyLifeManager.Scheduler.Helpers;

/// <summary>
/// Helper class for timezone operations.
/// Handles conversion between IANA timezone identifiers and .NET TimeZoneInfo.
/// </summary>
public static class TimezoneHelper
{
    /// <summary>
    /// Gets a TimeZoneInfo object from an IANA timezone identifier.
    /// Falls back to UTC if the timezone cannot be found.
    /// </summary>
    /// <param name="timezoneId">IANA timezone identifier (e.g., "America/New_York", "Europe/London").</param>
    /// <returns>TimeZoneInfo instance.</returns>
    /// <remarks>
    /// .NET Core 3.0+ supports IANA timezone IDs natively on all platforms.
    /// If the timezone is not found, UTC is returned as a safe fallback.
    ///
    /// Common IANA timezone examples:
    /// - "America/New_York" (Eastern Time)
    /// - "America/Chicago" (Central Time)
    /// - "America/Los_Angeles" (Pacific Time)
    /// - "Europe/London" (GMT/BST)
    /// - "Asia/Tokyo" (Japan Standard Time)
    /// - "UTC" (Coordinated Universal Time)
    /// </remarks>
    public static TimeZoneInfo GetTimeZoneInfo(string timezoneId)
    {
        if (string.IsNullOrWhiteSpace(timezoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            // Try to find the timezone by ID
            // .NET Core 3.0+ supports IANA timezone IDs natively
            return TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            // Fallback to UTC if timezone not found
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            // Fallback to UTC if timezone is invalid
            return TimeZoneInfo.Utc;
        }
    }

    /// <summary>
    /// Validates whether a timezone identifier is recognized by the system.
    /// </summary>
    /// <param name="timezoneId">Timezone identifier to validate.</param>
    /// <returns>True if the timezone is valid; otherwise, false.</returns>
    public static bool IsValidTimezone(string? timezoneId)
    {
        if (string.IsNullOrWhiteSpace(timezoneId))
        {
            return false;
        }

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Gets the display name for a timezone.
    /// </summary>
    /// <param name="timezoneId">Timezone identifier.</param>
    /// <returns>Display name or "Unknown" if timezone cannot be found.</returns>
    public static string GetDisplayName(string timezoneId)
    {
        try
        {
            var timeZone = GetTimeZoneInfo(timezoneId);
            return timeZone.DisplayName;
        }
        catch
        {
            return "Unknown";
        }
    }

    /// <summary>
    /// Converts a UTC time to a specific timezone.
    /// </summary>
    /// <param name="utcTime">UTC DateTime.</param>
    /// <param name="timezoneId">Target timezone identifier.</param>
    /// <returns>DateTime in the target timezone.</returns>
    public static DateTime ConvertFromUtc(DateTime utcTime, string timezoneId)
    {
        if (utcTime.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("The provided time must be in UTC", nameof(utcTime));
        }

        var timeZone = GetTimeZoneInfo(timezoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(utcTime, timeZone);
    }

    /// <summary>
    /// Converts a time from a specific timezone to UTC.
    /// </summary>
    /// <param name="localTime">Local DateTime.</param>
    /// <param name="timezoneId">Source timezone identifier.</param>
    /// <returns>DateTime in UTC.</returns>
    public static DateTime ConvertToUtc(DateTime localTime, string timezoneId)
    {
        var timeZone = GetTimeZoneInfo(timezoneId);
        return TimeZoneInfo.ConvertTimeToUtc(localTime, timeZone);
    }
}
