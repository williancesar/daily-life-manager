namespace DailyLifeManager.Agent.Configuration;

/// <summary>
/// Configuration options for Daily Life Manager plugins.
/// </summary>
public sealed class PluginOptions
{
    /// <summary>
    /// Configuration section name in appsettings.json.
    /// </summary>
    public const string SectionName = "PluginOptions";

    /// <summary>
    /// Gmail plugin configuration.
    /// </summary>
    public GmailOptions Gmail { get; set; } = new();

    /// <summary>
    /// Google Calendar plugin configuration.
    /// </summary>
    public GoogleCalendarOptions GoogleCalendar { get; set; } = new();

    /// <summary>
    /// Todoist plugin configuration.
    /// </summary>
    public TodoistOptions Todoist { get; set; } = new();
}

/// <summary>
/// Gmail plugin configuration options.
/// </summary>
public sealed class GmailOptions
{
    /// <summary>
    /// Path to the OAuth2 credentials JSON file.
    /// </summary>
    public string CredentialsPath { get; set; } = "credentials.json";

    /// <summary>
    /// Path to store the OAuth2 token.
    /// </summary>
    public string TokenPath { get; set; } = "token.json";

    /// <summary>
    /// Gmail API application name.
    /// </summary>
    public string ApplicationName { get; set; } = "Daily Life Manager";

    /// <summary>
    /// Default number of emails to fetch.
    /// </summary>
    public int DefaultMaxResults { get; set; } = 10;

    /// <summary>
    /// Default time window in hours for fetching emails.
    /// </summary>
    public int DefaultHoursBack { get; set; } = 24;
}

/// <summary>
/// Google Calendar plugin configuration options.
/// </summary>
public sealed class GoogleCalendarOptions
{
    /// <summary>
    /// Path to the OAuth2 credentials JSON file.
    /// </summary>
    public string CredentialsPath { get; set; } = "credentials.json";

    /// <summary>
    /// Path to store the OAuth2 token.
    /// </summary>
    public string TokenPath { get; set; } = "calendar-token.json";

    /// <summary>
    /// Google Calendar API application name.
    /// </summary>
    public string ApplicationName { get; set; } = "Daily Life Manager";

    /// <summary>
    /// Default calendar ID to query (primary calendar by default).
    /// </summary>
    public string CalendarId { get; set; } = "primary";

    /// <summary>
    /// Default time window in hours for fetching events.
    /// </summary>
    public int DefaultHoursAhead { get; set; } = 24;
}

/// <summary>
/// Todoist plugin configuration options.
/// </summary>
public sealed class TodoistOptions
{
    /// <summary>
    /// Todoist API token for authentication.
    /// </summary>
    public string ApiToken { get; set; } = string.Empty;

    /// <summary>
    /// Todoist REST API base URL.
    /// </summary>
    public string BaseUrl { get; set; } = "https://api.todoist.com/rest/v2";

    /// <summary>
    /// Default project name or ID for new tasks.
    /// </summary>
    public string? DefaultProject { get; set; }

    /// <summary>
    /// Default priority for new tasks (1-4).
    /// </summary>
    public int DefaultPriority { get; set; } = 1;

    /// <summary>
    /// Request timeout in seconds.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;
}
