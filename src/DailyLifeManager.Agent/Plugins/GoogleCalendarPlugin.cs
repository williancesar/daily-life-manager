using System.ComponentModel;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DailyLifeManager.Agent.Http;
using DailyLifeManager.Agent.Plugins.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace DailyLifeManager.Agent.Plugins;

/// <summary>
/// Semantic Kernel plugin for interacting with Google Calendar API via REST.
/// Provides functionality to fetch today's calendar events.
/// Uses authenticated HTTP client with automatic OAuth token injection.
/// </summary>
public sealed class GoogleCalendarPlugin : IDisposable
{
    private readonly ILogger<GoogleCalendarPlugin> _logger;
    private readonly HttpClient _httpClient;
    private readonly Guid _userId;
    private bool _disposed;

    /// <summary>
    /// Default calendar ID for primary calendar.
    /// </summary>
    private const string PrimaryCalendarId = "primary";

    /// <summary>
    /// Initializes a new instance of the <see cref="GoogleCalendarPlugin"/> class.
    /// </summary>
    /// <param name="logger">Logger instance for logging operations.</param>
    /// <param name="clientFactory">Factory for creating authenticated HTTP clients.</param>
    /// <param name="userId">The user ID for OAuth authentication.</param>
    public GoogleCalendarPlugin(
        ILogger<GoogleCalendarPlugin> logger,
        AuthenticatedHttpClientFactory clientFactory,
        Guid userId)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        ArgumentNullException.ThrowIfNull(clientFactory);

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        _userId = userId;
        _httpClient = clientFactory.CreateGoogleClient(userId);

        _logger.LogInformation("Initialized GoogleCalendarPlugin for user {UserId}", userId);
    }

    /// <summary>
    /// Fetches today's calendar events from Google Calendar using REST API.
    /// </summary>
    /// <param name="hoursAhead">Include events from the next N hours (default: 24).</param>
    /// <returns>JSON string containing event details including title, start/end time, location, attendees, and description.</returns>
    [KernelFunction]
    [Description("Fetches today's calendar events")]
    public async Task<string> GetTodayEventsAsync(
        [Description("Include events from the next N hours")] int hoursAhead = 24)
    {
        try
        {
            _logger.LogInformation(
                "Fetching calendar events for the next {HoursAhead} hours for user {UserId}",
                hoursAhead,
                _userId);

            var now = DateTimeOffset.UtcNow;
            var endTime = now.AddHours(hoursAhead);

            // Build the request URL with query parameters
            var url = $"calendar/v3/calendars/{PrimaryCalendarId}/events" +
                      $"?timeMin={Uri.EscapeDataString(now.ToString("o"))}" +
                      $"&timeMax={Uri.EscapeDataString(endTime.ToString("o"))}" +
                      $"&showDeleted=false" +
                      $"&singleEvents=true" +
                      $"&orderBy=startTime" +
                      $"&maxResults=100";

            var response = await _httpClient.GetFromJsonAsync<CalendarEventsResponse>(url);

            if (response?.Items == null || response.Items.Count == 0)
            {
                _logger.LogInformation("No calendar events found for the specified time range for user {UserId}", _userId);
                return JsonSerializer.Serialize(new
                {
                    events = Array.Empty<CalendarEvent>(),
                    count = 0,
                    timeRange = new { start = now, end = endTime }
                });
            }

            var calendarEvents = new List<CalendarEvent>();

            foreach (var eventItem in response.Items)
            {
                try
                {
                    var calendarEvent = ParseCalendarEvent(eventItem);
                    if (calendarEvent != null)
                    {
                        calendarEvents.Add(calendarEvent);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to parse event {EventId} for user {UserId}", eventItem.Id, _userId);
                }
            }

            _logger.LogInformation(
                "Successfully fetched {Count} calendar events for user {UserId}",
                calendarEvents.Count,
                _userId);

            var result = new
            {
                events = calendarEvents,
                count = calendarEvents.Count,
                timeRange = new
                {
                    start = now,
                    end = endTime
                },
                fetchedAt = DateTimeOffset.UtcNow
            };

            return JsonSerializer.Serialize(result, new JsonSerializerOptions
            {
                WriteIndented = true
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error fetching calendar events for user {UserId}", _userId);
            return CreateErrorResponse($"Failed to fetch events: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching calendar events from Google Calendar for user {UserId}", _userId);
            return CreateErrorResponse($"Failed to fetch events: {ex.Message}");
        }
    }

    /// <summary>
    /// Parses a Google Calendar Event into a CalendarEvent object.
    /// </summary>
    private CalendarEvent? ParseCalendarEvent(GoogleCalendarEvent eventItem)
    {
        try
        {
            // Determine if it's an all-day event
            bool isAllDay = eventItem.Start?.DateTime == null;

            // Parse start and end times
            DateTime startTime;
            DateTime endTime;

            if (isAllDay)
            {
                // All-day events use Date property
                if (DateTime.TryParse(eventItem.Start?.Date, out var startDate))
                {
                    startTime = startDate;
                }
                else
                {
                    _logger.LogWarning("Failed to parse all-day event start date for event {EventId}", eventItem.Id);
                    return null;
                }

                if (DateTime.TryParse(eventItem.End?.Date, out var endDate))
                {
                    endTime = endDate;
                }
                else
                {
                    endTime = startTime.AddDays(1);
                }
            }
            else
            {
                // Regular events use DateTime property
                if (DateTime.TryParse(eventItem.Start?.DateTime, out var startDateTime))
                {
                    startTime = startDateTime.ToUniversalTime();
                }
                else
                {
                    _logger.LogWarning("Failed to parse event start time for event {EventId}", eventItem.Id);
                    return null;
                }

                if (DateTime.TryParse(eventItem.End?.DateTime, out var endDateTime))
                {
                    endTime = endDateTime.ToUniversalTime();
                }
                else
                {
                    endTime = startTime.AddHours(1);
                }
            }

            // Parse attendees
            var attendees = eventItem.Attendees?
                .Where(a => !string.IsNullOrEmpty(a.Email))
                .Select(a => a.Email!)
                .ToList();

            return new CalendarEvent
            {
                EventId = eventItem.Id,
                Title = eventItem.Summary ?? "(No Title)",
                StartTime = startTime,
                EndTime = endTime,
                Location = eventItem.Location,
                Description = eventItem.Description,
                Attendees = attendees,
                EventUrl = eventItem.HtmlLink,
                IsAllDay = isAllDay,
                Organizer = eventItem.Organizer?.Email
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse calendar event {EventId} for user {UserId}", eventItem.Id, _userId);
            return null;
        }
    }

    /// <summary>
    /// Creates a standardized error response in JSON format.
    /// </summary>
    private static string CreateErrorResponse(string errorMessage)
    {
        var error = new
        {
            success = false,
            error = errorMessage,
            timestamp = DateTime.UtcNow
        };

        return JsonSerializer.Serialize(error, new JsonSerializerOptions
        {
            WriteIndented = true
        });
    }

    /// <summary>
    /// Disposes the HTTP client resources.
    /// </summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            _httpClient?.Dispose();
            _disposed = true;
        }
    }

    #region Google Calendar API Response Models

    /// <summary>
    /// Response model for Google Calendar events list API.
    /// </summary>
    private sealed class CalendarEventsResponse
    {
        [JsonPropertyName("kind")]
        public string? Kind { get; init; }

        [JsonPropertyName("summary")]
        public string? Summary { get; init; }

        [JsonPropertyName("items")]
        public List<GoogleCalendarEvent>? Items { get; init; }

        [JsonPropertyName("timeZone")]
        public string? TimeZone { get; init; }
    }

    /// <summary>
    /// Google Calendar event model from the API.
    /// </summary>
    private sealed class GoogleCalendarEvent
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("summary")]
        public string? Summary { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("location")]
        public string? Location { get; init; }

        [JsonPropertyName("start")]
        public EventDateTime? Start { get; init; }

        [JsonPropertyName("end")]
        public EventDateTime? End { get; init; }

        [JsonPropertyName("attendees")]
        public List<Attendee>? Attendees { get; init; }

        [JsonPropertyName("organizer")]
        public Organizer? Organizer { get; init; }

        [JsonPropertyName("htmlLink")]
        public string? HtmlLink { get; init; }
    }

    /// <summary>
    /// Event date/time model for Google Calendar.
    /// </summary>
    private sealed class EventDateTime
    {
        [JsonPropertyName("date")]
        public string? Date { get; init; }

        [JsonPropertyName("dateTime")]
        public string? DateTime { get; init; }

        [JsonPropertyName("timeZone")]
        public string? TimeZone { get; init; }
    }

    /// <summary>
    /// Attendee model for Google Calendar events.
    /// </summary>
    private sealed class Attendee
    {
        [JsonPropertyName("email")]
        public string? Email { get; init; }

        [JsonPropertyName("displayName")]
        public string? DisplayName { get; init; }

        [JsonPropertyName("responseStatus")]
        public string? ResponseStatus { get; init; }
    }

    /// <summary>
    /// Organizer model for Google Calendar events.
    /// </summary>
    private sealed class Organizer
    {
        [JsonPropertyName("email")]
        public string? Email { get; init; }

        [JsonPropertyName("displayName")]
        public string? DisplayName { get; init; }
    }

    #endregion
}
