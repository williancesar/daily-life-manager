using System.Globalization;

namespace DailyLifeManager.Scheduler.Helpers;

/// <summary>
/// Builder class for generating Hangfire cron expressions from time strings.
/// </summary>
public static class CronExpressionBuilder
{
    /// <summary>
    /// Builds a cron expression for daily execution at the specified time.
    /// </summary>
    /// <param name="timeString">Time in HH:mm format (24-hour).</param>
    /// <returns>Cron expression string in format "minute hour * * *".</returns>
    /// <exception cref="ArgumentException">Thrown when time format is invalid.</exception>
    /// <exception cref="ArgumentNullException">Thrown when timeString is null or empty.</exception>
    /// <remarks>
    /// Cron expression format for daily execution:
    /// "minute hour * * *"
    /// - minute: 0-59
    /// - hour: 0-23
    /// - * (day of month): any day
    /// - * (month): any month
    /// - * (day of week): any day of week
    ///
    /// Examples:
    /// - "05:00" → "0 5 * * *" (5:00 AM daily)
    /// - "14:30" → "30 14 * * *" (2:30 PM daily)
    /// - "23:59" → "59 23 * * *" (11:59 PM daily)
    /// </remarks>
    public static string Build(string timeString)
    {
        if (string.IsNullOrWhiteSpace(timeString))
        {
            throw new ArgumentNullException(nameof(timeString), "Time string cannot be null or empty");
        }

        // Validate format
        if (!TryParseTime(timeString, out var hour, out var minute))
        {
            throw new ArgumentException(
                $"Invalid time format: '{timeString}'. Expected HH:mm format (e.g., '05:00', '14:30')",
                nameof(timeString));
        }

        // Validate ranges
        if (hour < 0 || hour > 23)
        {
            throw new ArgumentException(
                $"Hour must be between 0 and 23. Provided: {hour}",
                nameof(timeString));
        }

        if (minute < 0 || minute > 59)
        {
            throw new ArgumentException(
                $"Minute must be between 0 and 59. Provided: {minute}",
                nameof(timeString));
        }

        // Build cron expression: "minute hour * * *" (daily)
        return $"{minute} {hour} * * *";
    }

    /// <summary>
    /// Tries to parse a time string in HH:mm format.
    /// </summary>
    /// <param name="timeString">Time string to parse.</param>
    /// <param name="hour">Parsed hour (0-23).</param>
    /// <param name="minute">Parsed minute (0-59).</param>
    /// <returns>True if parsing succeeded; otherwise, false.</returns>
    private static bool TryParseTime(string timeString, out int hour, out int minute)
    {
        hour = 0;
        minute = 0;

        var parts = timeString.Split(':');
        if (parts.Length != 2)
        {
            return false;
        }

        if (!int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out hour))
        {
            return false;
        }

        if (!int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out minute))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Validates whether a time string is in the correct format.
    /// </summary>
    /// <param name="timeString">Time string to validate.</param>
    /// <returns>True if the time string is valid; otherwise, false.</returns>
    public static bool IsValidTimeFormat(string? timeString)
    {
        if (string.IsNullOrWhiteSpace(timeString))
        {
            return false;
        }

        if (!TryParseTime(timeString, out var hour, out var minute))
        {
            return false;
        }

        return hour >= 0 && hour <= 23 && minute >= 0 && minute <= 59;
    }
}
