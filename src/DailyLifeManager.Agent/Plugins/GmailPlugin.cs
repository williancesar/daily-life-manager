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
/// Semantic Kernel plugin for interacting with Gmail API via REST.
/// Provides functionality to fetch important and unread emails.
/// Uses authenticated HTTP client with automatic OAuth token injection.
/// </summary>
public sealed class GmailPlugin : IDisposable
{
    private readonly ILogger<GmailPlugin> _logger;
    private readonly HttpClient _httpClient;
    private readonly Guid _userId;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="GmailPlugin"/> class.
    /// </summary>
    /// <param name="logger">Logger instance for logging operations.</param>
    /// <param name="clientFactory">Factory for creating authenticated HTTP clients.</param>
    /// <param name="userId">The user ID for OAuth authentication.</param>
    public GmailPlugin(
        ILogger<GmailPlugin> logger,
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

        _logger.LogInformation("Initialized GmailPlugin for user {UserId}", userId);
    }

    /// <summary>
    /// Fetches unread and important emails from Gmail using REST API.
    /// </summary>
    /// <param name="maxResults">Number of emails to fetch (default: 10).</param>
    /// <param name="hoursBack">Only fetch emails from last N hours (default: 24).</param>
    /// <returns>JSON string containing email summaries with subject, sender, date, snippet, and labels.</returns>
    [KernelFunction]
    [Description("Fetches unread and important emails from Gmail")]
    public async Task<string> GetImportantEmailsAsync(
        [Description("Number of emails to fetch")] int maxResults = 10,
        [Description("Only fetch emails from last N hours")] int hoursBack = 24)
    {
        try
        {
            _logger.LogInformation(
                "Fetching up to {MaxResults} important emails from the last {HoursBack} hours for user {UserId}",
                maxResults,
                hoursBack,
                _userId);

            // Calculate the time threshold
            var afterDate = DateTime.UtcNow.AddHours(-hoursBack);
            var afterTimestamp = new DateTimeOffset(afterDate).ToUnixTimeSeconds();

            // Build the query: unread AND (important OR starred) AND after specific time
            var query = $"is:unread (is:important OR is:starred) after:{afterTimestamp}";

            // List messages matching the query
            var listUrl = $"gmail/v1/users/me/messages?q={Uri.EscapeDataString(query)}&maxResults={maxResults}";
            var listResponse = await _httpClient.GetFromJsonAsync<GmailListResponse>(listUrl);

            if (listResponse?.Messages == null || listResponse.Messages.Count == 0)
            {
                _logger.LogInformation("No important emails found matching criteria for user {UserId}", _userId);
                return JsonSerializer.Serialize(new { emails = Array.Empty<EmailSummary>(), count = 0 });
            }

            var emailSummaries = new List<EmailSummary>();

            // Fetch full details for each message
            foreach (var message in listResponse.Messages)
            {
                try
                {
                    var messageUrl = $"gmail/v1/users/me/messages/{message.Id}?format=full";
                    var fullMessage = await _httpClient.GetFromJsonAsync<GmailMessage>(messageUrl);

                    if (fullMessage != null)
                    {
                        var emailSummary = ParseEmailMessage(fullMessage);
                        if (emailSummary != null)
                        {
                            emailSummaries.Add(emailSummary);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch message {MessageId} for user {UserId}", message.Id, _userId);
                }
            }

            _logger.LogInformation(
                "Successfully fetched {Count} important emails for user {UserId}",
                emailSummaries.Count,
                _userId);

            var result = new
            {
                emails = emailSummaries,
                count = emailSummaries.Count,
                query = query,
                fetchedAt = DateTime.UtcNow
            };

            return JsonSerializer.Serialize(result, new JsonSerializerOptions
            {
                WriteIndented = true
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error fetching emails from Gmail for user {UserId}", _userId);
            return CreateErrorResponse($"Failed to fetch emails: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching important emails from Gmail for user {UserId}", _userId);
            return CreateErrorResponse($"Failed to fetch emails: {ex.Message}");
        }
    }

    /// <summary>
    /// Parses a Gmail message into an EmailSummary object.
    /// </summary>
    private EmailSummary? ParseEmailMessage(GmailMessage message)
    {
        try
        {
            var headers = message.Payload?.Headers;
            if (headers == null)
            {
                return null;
            }

            var subject = headers.FirstOrDefault(h => h.Name.Equals("Subject", StringComparison.OrdinalIgnoreCase))?.Value ?? "(No Subject)";
            var from = headers.FirstOrDefault(h => h.Name.Equals("From", StringComparison.OrdinalIgnoreCase))?.Value ?? "Unknown";
            var dateStr = headers.FirstOrDefault(h => h.Name.Equals("Date", StringComparison.OrdinalIgnoreCase))?.Value;

            DateTime receivedDate = DateTime.UtcNow;
            if (!string.IsNullOrEmpty(dateStr) && DateTime.TryParse(dateStr, out var parsedDate))
            {
                receivedDate = parsedDate.ToUniversalTime();
            }
            else if (!string.IsNullOrEmpty(message.InternalDate))
            {
                if (long.TryParse(message.InternalDate, out var internalDateMs))
                {
                    receivedDate = DateTimeOffset.FromUnixTimeMilliseconds(internalDateMs).UtcDateTime;
                }
            }

            return new EmailSummary
            {
                Subject = subject,
                From = from,
                ReceivedDate = receivedDate,
                Snippet = message.Snippet ?? string.Empty,
                Labels = message.LabelIds?.ToList() ?? new List<string>(),
                MessageId = message.Id
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse email message {MessageId} for user {UserId}", message.Id, _userId);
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

    #region Gmail API Response Models

    /// <summary>
    /// Response model for Gmail message list API.
    /// </summary>
    private sealed class GmailListResponse
    {
        [JsonPropertyName("messages")]
        public List<GmailMessageRef>? Messages { get; init; }

        [JsonPropertyName("resultSizeEstimate")]
        public int? ResultSizeEstimate { get; init; }
    }

    /// <summary>
    /// Reference to a Gmail message (ID only).
    /// </summary>
    private sealed class GmailMessageRef
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("threadId")]
        public string? ThreadId { get; init; }
    }

    /// <summary>
    /// Full Gmail message model from the API.
    /// </summary>
    private sealed class GmailMessage
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("threadId")]
        public string? ThreadId { get; init; }

        [JsonPropertyName("labelIds")]
        public List<string>? LabelIds { get; init; }

        [JsonPropertyName("snippet")]
        public string? Snippet { get; init; }

        [JsonPropertyName("internalDate")]
        public string? InternalDate { get; init; }

        [JsonPropertyName("payload")]
        public GmailPayload? Payload { get; init; }
    }

    /// <summary>
    /// Gmail message payload containing headers and body.
    /// </summary>
    private sealed class GmailPayload
    {
        [JsonPropertyName("headers")]
        public List<GmailHeader>? Headers { get; init; }

        [JsonPropertyName("body")]
        public GmailBody? Body { get; init; }
    }

    /// <summary>
    /// Gmail message header (e.g., Subject, From, Date).
    /// </summary>
    private sealed class GmailHeader
    {
        [JsonPropertyName("name")]
        public required string Name { get; init; }

        [JsonPropertyName("value")]
        public string? Value { get; init; }
    }

    /// <summary>
    /// Gmail message body.
    /// </summary>
    private sealed class GmailBody
    {
        [JsonPropertyName("size")]
        public int? Size { get; init; }

        [JsonPropertyName("data")]
        public string? Data { get; init; }
    }

    #endregion
}
