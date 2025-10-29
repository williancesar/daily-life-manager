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
/// Semantic Kernel plugin for interacting with Todoist API.
/// Provides functionality to create tasks in Todoist.
/// Uses authenticated HTTP client with automatic OAuth token injection.
/// </summary>
public sealed class TodoistPlugin : IDisposable
{
    private readonly ILogger<TodoistPlugin> _logger;
    private readonly HttpClient _httpClient;
    private readonly Guid _userId;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="TodoistPlugin"/> class.
    /// </summary>
    /// <param name="logger">Logger instance for logging operations.</param>
    /// <param name="clientFactory">Factory for creating authenticated HTTP clients.</param>
    /// <param name="userId">The user ID for OAuth authentication.</param>
    public TodoistPlugin(
        ILogger<TodoistPlugin> logger,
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
        _httpClient = clientFactory.CreateTodoistClient(userId);

        _logger.LogInformation("Initialized TodoistPlugin for user {UserId}", userId);
    }

    /// <summary>
    /// Creates a new task in Todoist.
    /// </summary>
    /// <param name="content">Task title/content.</param>
    /// <param name="description">Task description (optional).</param>
    /// <param name="priority">Priority level (1-4, where 4 is urgent). Default: 1.</param>
    /// <param name="dueDate">Due date in YYYY-MM-DD format (optional).</param>
    /// <param name="project">Project name or ID (optional).</param>
    /// <returns>JSON string containing created task information including ID, content, priority, due date, and URL.</returns>
    [KernelFunction]
    [Description("Creates a new task in Todoist")]
    public async Task<string> CreateTaskAsync(
        [Description("Task title/content")] string content,
        [Description("Task description")] string description = "",
        [Description("Priority level (1-4, where 4 is urgent)")] int priority = 1,
        [Description("Due date in YYYY-MM-DD format")] string? dueDate = null,
        [Description("Project name or ID")] string? project = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return CreateErrorResponse("Task content cannot be empty");
            }

            // Validate priority range
            if (priority < 1 || priority > 4)
            {
                _logger.LogWarning("Invalid priority {Priority}, clamping to valid range [1-4] for user {UserId}", priority, _userId);
                priority = Math.Clamp(priority, 1, 4);
            }

            _logger.LogInformation("Creating Todoist task for user {UserId}: {Content}", _userId, content);

            // Resolve project ID if project name is provided
            string? projectId = null;
            if (!string.IsNullOrWhiteSpace(project))
            {
                projectId = await ResolveProjectIdAsync(project);
            }

            // Build the task creation request
            var taskRequest = new CreateTaskRequest
            {
                Content = content,
                Description = string.IsNullOrWhiteSpace(description) ? null : description,
                Priority = priority,
                DueString = dueDate,
                ProjectId = projectId
            };

            var response = await _httpClient.PostAsJsonAsync("tasks", taskRequest);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError(
                    "Todoist API returned error for user {UserId}: {StatusCode} - {Error}",
                    _userId,
                    response.StatusCode,
                    errorContent);

                // Handle rate limiting
                if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    return CreateErrorResponse("Rate limit exceeded. Please try again later.");
                }

                return CreateErrorResponse($"Failed to create task: {response.StatusCode}");
            }

            var createdTask = await response.Content.ReadFromJsonAsync<TodoistApiTask>();

            if (createdTask == null)
            {
                return CreateErrorResponse("Failed to parse task response from Todoist");
            }

            var todoistTask = MapToTodoistTask(createdTask);

            _logger.LogInformation(
                "Successfully created Todoist task {TaskId} for user {UserId}: {Content}",
                todoistTask.TaskId,
                _userId,
                todoistTask.Content);

            var result = new
            {
                success = true,
                task = todoistTask,
                createdAt = DateTime.UtcNow
            };

            return JsonSerializer.Serialize(result, new JsonSerializerOptions
            {
                WriteIndented = true
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP request failed while creating Todoist task for user {UserId}", _userId);
            return CreateErrorResponse($"Network error: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating task in Todoist for user {UserId}", _userId);
            return CreateErrorResponse($"Failed to create task: {ex.Message}");
        }
    }

    /// <summary>
    /// Resolves a project name to its ID by querying the Todoist API.
    /// If the input is already a valid ID format, returns it directly.
    /// </summary>
    private async Task<string?> ResolveProjectIdAsync(string projectNameOrId)
    {
        try
        {
            // If it looks like a numeric ID, return it as-is
            if (long.TryParse(projectNameOrId, out _))
            {
                return projectNameOrId;
            }

            // Query projects to find matching name
            var response = await _httpClient.GetAsync("projects");

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Failed to fetch projects list for user {UserId}: {StatusCode}",
                    _userId,
                    response.StatusCode);
                return null;
            }

            var projects = await response.Content.ReadFromJsonAsync<List<TodoistApiProject>>();

            if (projects == null || projects.Count == 0)
            {
                _logger.LogWarning("No projects found in Todoist account for user {UserId}", _userId);
                return null;
            }

            var matchingProject = projects.FirstOrDefault(p =>
                p.Name.Equals(projectNameOrId, StringComparison.OrdinalIgnoreCase));

            if (matchingProject != null)
            {
                _logger.LogInformation(
                    "Resolved project '{ProjectName}' to ID {ProjectId} for user {UserId}",
                    projectNameOrId,
                    matchingProject.Id,
                    _userId);
                return matchingProject.Id;
            }

            _logger.LogWarning("Project '{ProjectName}' not found for user {UserId}", projectNameOrId, _userId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error resolving project ID for '{ProjectName}' for user {UserId}", projectNameOrId, _userId);
            return null;
        }
    }

    /// <summary>
    /// Maps a Todoist API task response to the TodoistTask model.
    /// </summary>
    private static TodoistTask MapToTodoistTask(TodoistApiTask apiTask)
    {
        DateTime? dueDate = null;
        if (apiTask.Due != null && !string.IsNullOrEmpty(apiTask.Due.Date))
        {
            if (DateTime.TryParse(apiTask.Due.Date, out var parsedDate))
            {
                dueDate = parsedDate;
            }
        }

        return new TodoistTask
        {
            TaskId = apiTask.Id,
            Content = apiTask.Content,
            Description = apiTask.Description,
            Priority = apiTask.Priority,
            DueDate = dueDate,
            ProjectId = apiTask.ProjectId,
            TaskUrl = apiTask.Url,
            IsCompleted = apiTask.IsCompleted,
            CreatedAt = DateTime.TryParse(apiTask.CreatedAt, out var createdAt)
                ? createdAt
                : DateTime.UtcNow
        };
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

    #region Todoist API Models

    /// <summary>
    /// Request model for creating a task in Todoist.
    /// </summary>
    private sealed class CreateTaskRequest
    {
        [JsonPropertyName("content")]
        public required string Content { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("project_id")]
        public string? ProjectId { get; init; }

        [JsonPropertyName("priority")]
        public int Priority { get; init; }

        [JsonPropertyName("due_string")]
        public string? DueString { get; init; }
    }

    /// <summary>
    /// Response model for a Todoist task from the API.
    /// </summary>
    private sealed class TodoistApiTask
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("content")]
        public required string Content { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("project_id")]
        public string? ProjectId { get; init; }

        [JsonPropertyName("priority")]
        public int Priority { get; init; }

        [JsonPropertyName("due")]
        public TodoistDue? Due { get; init; }

        [JsonPropertyName("url")]
        public required string Url { get; init; }

        [JsonPropertyName("is_completed")]
        public bool IsCompleted { get; init; }

        [JsonPropertyName("created_at")]
        public required string CreatedAt { get; init; }
    }

    /// <summary>
    /// Model for Todoist task due date information.
    /// </summary>
    private sealed class TodoistDue
    {
        [JsonPropertyName("date")]
        public string? Date { get; init; }

        [JsonPropertyName("string")]
        public string? String { get; init; }

        [JsonPropertyName("datetime")]
        public string? DateTime { get; init; }
    }

    /// <summary>
    /// Response model for a Todoist project from the API.
    /// </summary>
    private sealed class TodoistApiProject
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("name")]
        public required string Name { get; init; }
    }

    #endregion
}
