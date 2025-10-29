using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using DailyLifeManager.Agent.Agents;
using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Http;
using DailyLifeManager.Agent.Models;
using DailyLifeManager.Agent.Plugins;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using DailyLifeManager.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;

namespace DailyLifeManager.Agent.Services;

/// <summary>
/// Orchestrates the complete daily todo list generation workflow.
/// Coordinates between Claude agent and various data sources to create prioritized tasks.
/// </summary>
public sealed class DailyTodoOrchestrator
{
    private readonly ILogger<DailyTodoOrchestrator> _logger;
    private readonly ClaudeAgent _claudeAgent;
    private readonly AgentOptions _options;
    private readonly SemanticMemoryService? _memoryService;
    private readonly MemoryContextBuilder? _memoryContextBuilder;
    private readonly FeedbackService? _feedbackService;
    private readonly PreferenceLoader? _preferenceLoader;
    private readonly AuthenticatedHttpClientFactory _httpClientFactory;
    private readonly ITaskPrioritizationService? _prioritizationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="DailyTodoOrchestrator"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    /// <param name="claudeAgent">Claude agent for AI reasoning.</param>
    /// <param name="options">Agent configuration options.</param>
    /// <param name="memoryService">Optional semantic memory service.</param>
    /// <param name="memoryContextBuilder">Optional memory context builder.</param>
    /// <param name="feedbackService">Optional feedback service.</param>
    /// <param name="preferenceLoader">Optional preference loader for user preferences.</param>
    /// <param name="httpClientFactory">Factory for creating authenticated HTTP clients for plugins.</param>
    /// <param name="prioritizationService">Optional task prioritization service for scoring and scheduling.</param>
    public DailyTodoOrchestrator(
        ILogger<DailyTodoOrchestrator> logger,
        ClaudeAgent claudeAgent,
        IOptions<AgentOptions> options,
        AuthenticatedHttpClientFactory httpClientFactory,
        SemanticMemoryService? memoryService = null,
        MemoryContextBuilder? memoryContextBuilder = null,
        FeedbackService? feedbackService = null,
        PreferenceLoader? preferenceLoader = null,
        ITaskPrioritizationService? prioritizationService = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _claudeAgent = claudeAgent ?? throw new ArgumentNullException(nameof(claudeAgent));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _memoryService = memoryService;
        _memoryContextBuilder = memoryContextBuilder;
        _feedbackService = feedbackService;
        _preferenceLoader = preferenceLoader;
        _prioritizationService = prioritizationService;

        if (_memoryService == null || _memoryContextBuilder == null || _feedbackService == null)
        {
            _logger.LogWarning("Semantic memory services not available. Running without memory features.");
        }

        if (_preferenceLoader == null)
        {
            _logger.LogWarning("Preference loader not available. Running without user preference features.");
        }

        if (_prioritizationService == null)
        {
            _logger.LogWarning("Task prioritization service not available. Tasks will be created without prioritization.");
        }
    }

    /// <summary>
    /// Generates a daily todo list for the specified user.
    /// </summary>
    /// <param name="userId">User ID for whom to generate the todo list.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Result containing created tasks and execution metadata.</returns>
    public async Task<DailyTodoResult> GenerateDailyTodoListAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var executionId = Guid.NewGuid();
        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation("Starting daily todo list generation for user {UserId} (ExecutionId: {ExecutionId})",
            userId, executionId);

        var context = new WorkflowExecutionContext
        {
            ExecutionId = executionId,
            UserId = userId,
            StartedAt = DateTime.UtcNow
        };

        try
        {
            // Step 1: Load user preferences
            UserPreferences? preferences = null;
            if (_preferenceLoader != null)
            {
                try
                {
                    _logger.LogInformation("Loading user preferences for user {UserId}", userId);
                    preferences = await _preferenceLoader.LoadPreferencesOrDefaultAsync(
                        userId.ToString(),
                        cancellationToken);
                    context.PreferencesApplied = preferences != null;
                    _logger.LogInformation("User preferences loaded successfully");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to load user preferences, continuing without them");
                }
            }

            // Step 2: Clear agent history for fresh conversation
            _claudeAgent.ClearHistory();
            _logger.LogInformation("Cleared agent conversation history");

            // Step 3: Build enhanced memory context from learned patterns
            string memoryContext = string.Empty;
            if (_memoryContextBuilder != null)
            {
                try
                {
                    _logger.LogInformation("Building enhanced memory context for user {UserId}", userId);

                    // Use enhanced context building with hybrid search and pattern analysis
                    memoryContext = await _memoryContextBuilder.BuildEnhancedMemoryContextAsync(
                        userId,
                        "Analyzing daily todo list requirements based on emails, calendar, and user context",
                        cancellationToken);

                    context.MemoryContextIncluded = !string.IsNullOrWhiteSpace(memoryContext);
                    _logger.LogInformation("Enhanced memory context built successfully");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to build enhanced memory context, falling back to basic context");

                    // Fallback to basic memory context if enhanced fails
                    try
                    {
                        memoryContext = await _memoryContextBuilder.BuildMemoryContextAsync(
                            userId,
                            "Analyzing daily todo list requirements based on emails, calendar, and user context",
                            cancellationToken);
                        context.MemoryContextIncluded = !string.IsNullOrWhiteSpace(memoryContext);
                    }
                    catch (Exception fallbackEx)
                    {
                        _logger.LogWarning(fallbackEx, "Failed to build basic memory context, continuing without it");
                    }
                }
            }

            // Step 4: Register user-specific plugins with kernel
            await RegisterPluginsWithKernelAsync(userId, cancellationToken);

            // Step 5: Load workflow prompts with memory context
            var analysisPrompt = await LoadPromptAsync(_options.AnalysisPromptPath, context, memoryContext);
            var taskCreationPrompt = await LoadPromptAsync(_options.TaskCreationPromptPath, context, memoryContext);

            // Step 6: Execute analysis phase (with or without preferences)
            _logger.LogInformation("Starting analysis phase");
            string analysisResult;
            if (preferences != null)
            {
                analysisResult = await ExecuteWithRetryAsync(
                    () => _claudeAgent.ExecuteWorkflowWithPreferencesAsync(analysisPrompt, preferences, cancellationToken),
                    "Analysis phase",
                    cancellationToken);
            }
            else
            {
                analysisResult = await ExecuteWithRetryAsync(
                    () => _claudeAgent.ExecuteWorkflowAsync(analysisPrompt, cancellationToken),
                    "Analysis phase",
                    cancellationToken);
            }

            context.AnalysisSummary = ExtractAnalysisSummary(analysisResult);
            _logger.LogInformation("Analysis phase completed");

            // Step 7: Extract data gathering metrics from agent history
            ExtractMetricsFromHistory(context);

            // Step 8: Execute task creation phase (with or without preferences)
            _logger.LogInformation("Starting task creation phase");
            string taskCreationResult;
            if (preferences != null)
            {
                taskCreationResult = await ExecuteWithRetryAsync(
                    () => _claudeAgent.ExecuteWorkflowWithPreferencesAsync(taskCreationPrompt, preferences, cancellationToken),
                    "Task creation phase",
                    cancellationToken);
            }
            else
            {
                taskCreationResult = await ExecuteWithRetryAsync(
                    () => _claudeAgent.ExecuteWorkflowAsync(taskCreationPrompt, cancellationToken),
                    "Task creation phase",
                    cancellationToken);
            }

            _logger.LogInformation("Task creation phase completed");

            // Step 9: Apply task prioritization if available
            if (_prioritizationService != null && preferences != null)
            {
                try
                {
                    _logger.LogInformation("Starting task prioritization");

                    // Parse raw tasks from Claude's tool calls
                    var rawTasks = ParseClaudeResponseToRawTasks(taskCreationResult, userId);

                    if (rawTasks.Any())
                    {
                        // Get calendar events for conflict detection
                        var calendarEvents = await GetTodayCalendarEventsAsync(userId, cancellationToken);

                        // Prioritize tasks
                        var prioritizedTasks = await _prioritizationService.PrioritizeTasksAsync(
                            rawTasks,
                            preferences,
                            calendarEvents,
                            cancellationToken);

                        // Log top 3 tasks
                        var topTasks = prioritizedTasks.Take(3).ToList();
                        _logger.LogInformation(
                            "Top 3 prioritized tasks: {Tasks}",
                            string.Join(", ", topTasks.Select(t =>
                                $"'{t.Title}' (score: {t.FinalScore:F0}, priority: {t.PriorityLevel})")));

                        // Log score distribution
                        var scoreDistribution = new
                        {
                            Critical = prioritizedTasks.Count(t => t.PriorityLevel == PriorityLevel.Critical),
                            High = prioritizedTasks.Count(t => t.PriorityLevel == PriorityLevel.High),
                            Medium = prioritizedTasks.Count(t => t.PriorityLevel == PriorityLevel.Medium),
                            Low = prioritizedTasks.Count(t => t.PriorityLevel == PriorityLevel.Low)
                        };

                        _logger.LogInformation(
                            "Priority distribution - Critical: {Critical}, High: {High}, Medium: {Medium}, Low: {Low}",
                            scoreDistribution.Critical,
                            scoreDistribution.High,
                            scoreDistribution.Medium,
                            scoreDistribution.Low);

                        // Update tasks in Todoist with prioritization data
                        await UpdateTasksWithPrioritizationAsync(prioritizedTasks, userId, cancellationToken);

                        _logger.LogInformation("Task prioritization completed successfully");
                    }
                    else
                    {
                        _logger.LogWarning("No raw tasks found for prioritization, falling back to standard flow");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during task prioritization, falling back to standard flow");
                    // Fall through to standard task parsing
                }
            }

            // Step 10: Parse created tasks from agent history (standard flow or fallback)
            ParseCreatedTasks(context);

            // Step 10: Store execution feedback in semantic memory
            if (_feedbackService != null && context.CreatedTasks.Any())
            {
                try
                {
                    _logger.LogInformation("Storing execution feedback in semantic memory");

                    var executionMetadata = new Dictionary<string, object>
                    {
                        ["task_count"] = context.CreatedTasks.Count,
                        ["email_count"] = context.EmailsAnalyzed,
                        ["event_count"] = context.CalendarEventsAnalyzed,
                        ["memory_enabled"] = context.MemoryContextIncluded,
                        ["execution_id"] = executionId.ToString()
                    };

                    await _feedbackService.RecordSuccessfulExecutionAsync(
                        userId,
                        "daily_todo_generation",
                        executionMetadata,
                        cancellationToken);

                    _logger.LogInformation("Execution feedback stored successfully");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to store execution feedback");
                }
            }

            stopwatch.Stop();

            // Step 11: Build success result
            var result = new DailyTodoResult
            {
                ExecutionId = executionId,
                UserId = userId,
                ExecutedAt = context.StartedAt,
                Success = true,
                CreatedTasks = context.CreatedTasks,
                ErrorMessage = null,
                DurationMs = (int)stopwatch.ElapsedMilliseconds,
                EmailsAnalyzed = context.EmailsAnalyzed,
                CalendarEventsAnalyzed = context.CalendarEventsAnalyzed,
                AnalysisSummary = context.AnalysisSummary
            };

            _logger.LogInformation(
                "Daily todo list generation completed successfully. Created {TaskCount} tasks in {Duration}ms",
                result.CreatedTasks.Count,
                result.DurationMs);

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _logger.LogError(ex, "Error generating daily todo list for user {UserId}", userId);

            context.Errors.Add(ex.Message);

            return new DailyTodoResult
            {
                ExecutionId = executionId,
                UserId = userId,
                ExecutedAt = context.StartedAt,
                Success = false,
                CreatedTasks = context.CreatedTasks,
                ErrorMessage = $"Failed to generate daily todo list: {ex.Message}",
                DurationMs = (int)stopwatch.ElapsedMilliseconds,
                EmailsAnalyzed = context.EmailsAnalyzed,
                CalendarEventsAnalyzed = context.CalendarEventsAnalyzed
            };
        }
    }

    /// <summary>
    /// Executes an async operation with retry logic.
    /// </summary>
    private async Task<T> ExecuteWithRetryAsync<T>(
        Func<Task<T>> operation,
        string operationName,
        CancellationToken cancellationToken)
    {
        var maxRetries = _options.MaxRetries;
        var attempt = 0;

        while (true)
        {
            attempt++;

            try
            {
                return await operation();
            }
            catch (Exception ex) when (attempt < maxRetries)
            {
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt)); // Exponential backoff
                _logger.LogWarning(ex,
                    "{OperationName} failed (attempt {Attempt}/{MaxRetries}). Retrying in {Delay}s",
                    operationName, attempt, maxRetries, delay.TotalSeconds);

                await Task.Delay(delay, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{OperationName} failed after {MaxRetries} attempts", operationName, maxRetries);
                throw;
            }
        }
    }

    /// <summary>
    /// Loads a prompt from file and replaces placeholders with context values.
    /// </summary>
    private async Task<string> LoadPromptAsync(
        string promptPath,
        WorkflowExecutionContext context,
        string memoryContext = "")
    {
        try
        {
            var fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, promptPath);

            if (!File.Exists(fullPath))
            {
                _logger.LogWarning("Prompt file not found at {Path}", fullPath);
                return string.Empty;
            }

            var prompt = await File.ReadAllTextAsync(fullPath);

            // Replace placeholders
            prompt = prompt
                .Replace("{CurrentDateTime}", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
                .Replace("{UserId}", context.UserId.ToString())
                .Replace("{ExecutionId}", context.ExecutionId.ToString())
                .Replace("{EndOfWeekDate}", GetEndOfWeekDate());

            // Append memory context if available
            if (!string.IsNullOrWhiteSpace(memoryContext))
            {
                prompt = prompt + "\n\n" + memoryContext;
                _logger.LogDebug("Appended memory context to prompt ({Length} characters)", memoryContext.Length);
            }

            _logger.LogDebug("Loaded prompt from {Path} ({Length} characters)", promptPath, prompt.Length);

            return prompt;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load prompt from {Path}", promptPath);
            return string.Empty;
        }
    }

    /// <summary>
    /// Extracts analysis summary from Claude's response.
    /// </summary>
    private string ExtractAnalysisSummary(string analysisResult)
    {
        // Take first 500 characters as summary
        if (analysisResult.Length > 500)
        {
            return analysisResult[..500] + "...";
        }

        return analysisResult;
    }

    /// <summary>
    /// Extracts metrics (email count, calendar event count) from agent conversation history.
    /// </summary>
    private void ExtractMetricsFromHistory(WorkflowExecutionContext context)
    {
        try
        {
            var history = _claudeAgent.GetHistory();

            foreach (var message in history)
            {
                foreach (var content in message.Content)
                {
                    if (content is Anthropic.SDK.Messaging.ToolResultContent toolResult)
                    {
                        try
                        {
                            // Extract text content from tool result
                            var textContent = toolResult.Content
                                ?.OfType<Anthropic.SDK.Messaging.TextContent>()
                                .FirstOrDefault()?.Text ?? "{}";

                            var json = JsonDocument.Parse(textContent);

                            // Try to extract email count
                            if (json.RootElement.TryGetProperty("count", out var countProp))
                            {
                                if (json.RootElement.TryGetProperty("emails", out _))
                                {
                                    context.EmailsAnalyzed = countProp.GetInt32();
                                    _logger.LogDebug("Extracted email count: {Count}", context.EmailsAnalyzed);
                                }
                                else if (json.RootElement.TryGetProperty("events", out _))
                                {
                                    context.CalendarEventsAnalyzed = countProp.GetInt32();
                                    _logger.LogDebug("Extracted calendar event count: {Count}",
                                        context.CalendarEventsAnalyzed);
                                }
                            }
                        }
                        catch (JsonException)
                        {
                            // Ignore JSON parsing errors for tool results
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract metrics from agent history");
        }
    }

    /// <summary>
    /// Parses created tasks from agent conversation history.
    /// Looks for successful task creation tool results.
    /// </summary>
    private void ParseCreatedTasks(WorkflowExecutionContext context)
    {
        try
        {
            var history = _claudeAgent.GetHistory();

            foreach (var message in history)
            {
                foreach (var content in message.Content)
                {
                    if (content is Anthropic.SDK.Messaging.ToolResultContent toolResult)
                    {
                        try
                        {
                            // Extract text content from tool result
                            var textContent = toolResult.Content
                                ?.OfType<Anthropic.SDK.Messaging.TextContent>()
                                .FirstOrDefault()?.Text ?? "{}";

                            var json = JsonDocument.Parse(textContent);

                            // Check if this is a successful task creation result
                            if (json.RootElement.TryGetProperty("success", out var successProp) &&
                                successProp.GetBoolean() &&
                                json.RootElement.TryGetProperty("task", out var taskProp))
                            {
                                var createdTask = ParseCreatedTask(taskProp);
                                if (createdTask != null)
                                {
                                    context.CreatedTasks.Add(createdTask);
                                    _logger.LogInformation("Parsed created task: {TaskId} - {Content}",
                                        createdTask.TodoistId, createdTask.Content);
                                }
                            }
                        }
                        catch (JsonException ex)
                        {
                            _logger.LogWarning(ex, "Failed to parse tool result as JSON");
                        }
                    }
                }
            }

            _logger.LogInformation("Parsed {Count} created tasks from agent history", context.CreatedTasks.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse created tasks from agent history");
        }
    }

    /// <summary>
    /// Parses a single created task from JSON.
    /// </summary>
    private CreatedTask? ParseCreatedTask(JsonElement taskElement)
    {
        try
        {
            if (!taskElement.TryGetProperty("TaskId", out var taskIdProp))
                return null;

            if (!taskElement.TryGetProperty("Content", out var contentProp))
                return null;

            if (!taskElement.TryGetProperty("Priority", out var priorityProp))
                return null;

            if (!taskElement.TryGetProperty("TaskUrl", out var urlProp))
                return null;

            string? dueDate = null;
            if (taskElement.TryGetProperty("DueDate", out var dueDateProp) &&
                dueDateProp.ValueKind != JsonValueKind.Null)
            {
                var dueDateValue = dueDateProp.GetDateTime();
                dueDate = dueDateValue.ToString("yyyy-MM-dd");
            }

            string? description = null;
            if (taskElement.TryGetProperty("Description", out var descProp) &&
                descProp.ValueKind != JsonValueKind.Null)
            {
                description = descProp.GetString();
            }

            DateTime createdAt = DateTime.UtcNow;
            if (taskElement.TryGetProperty("CreatedAt", out var createdAtProp))
            {
                createdAt = createdAtProp.GetDateTime();
            }

            return new CreatedTask
            {
                TodoistId = taskIdProp.GetString() ?? string.Empty,
                Content = contentProp.GetString() ?? string.Empty,
                Description = description,
                Priority = priorityProp.GetInt32(),
                DueDate = dueDate,
                Url = urlProp.GetString() ?? string.Empty,
                CreatedAt = createdAt
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse created task");
            return null;
        }
    }

    /// <summary>
    /// Registers user-specific plugins with the Claude agent's kernel.
    /// Creates plugin instances with the user's OAuth credentials.
    /// </summary>
    /// <param name="userId">The user ID for plugin authentication.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    private async Task RegisterPluginsWithKernelAsync(Guid userId, CancellationToken cancellationToken)
    {
        await Task.CompletedTask; // Make async

        try
        {
            _logger.LogInformation("Registering user-specific plugins for user {UserId}", userId);

            // Clear existing plugins to avoid conflicts
            _claudeAgent.ClearPlugins();

            // Create Gmail plugin with user's OAuth credentials
            var gmailPlugin = new GmailPlugin(
                _logger as ILogger<GmailPlugin> ?? throw new InvalidOperationException("Logger type mismatch"),
                _httpClientFactory,
                userId);
            _claudeAgent.RegisterPlugin(gmailPlugin, "Gmail");

            // Create Google Calendar plugin with user's OAuth credentials
            var calendarPlugin = new GoogleCalendarPlugin(
                _logger as ILogger<GoogleCalendarPlugin> ?? throw new InvalidOperationException("Logger type mismatch"),
                _httpClientFactory,
                userId);
            _claudeAgent.RegisterPlugin(calendarPlugin, "GoogleCalendar");

            // Create Todoist plugin with user's OAuth credentials
            var todoistPlugin = new TodoistPlugin(
                _logger as ILogger<TodoistPlugin> ?? throw new InvalidOperationException("Logger type mismatch"),
                _httpClientFactory,
                userId);
            _claudeAgent.RegisterPlugin(todoistPlugin, "Todoist");

            _logger.LogInformation("Successfully registered all plugins for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to register plugins for user {UserId}", userId);
            throw;
        }
    }

    /// <summary>
    /// Gets the end of week date (next Friday) in YYYY-MM-DD format.
    /// </summary>
    private static string GetEndOfWeekDate()
    {
        var today = DateTime.Today;
        var daysUntilFriday = ((int)DayOfWeek.Friday - (int)today.DayOfWeek + 7) % 7;

        if (daysUntilFriday == 0)
            daysUntilFriday = 7; // If today is Friday, get next Friday

        var nextFriday = today.AddDays(daysUntilFriday);
        return nextFriday.ToString("yyyy-MM-dd");
    }

    /// <summary>
    /// Updates tasks in Todoist with prioritization data.
    /// </summary>
    /// <param name="prioritizedTasks">The prioritized tasks.</param>
    /// <param name="userId">The user ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    private async Task UpdateTasksWithPrioritizationAsync(
        List<PrioritizedTask> prioritizedTasks,
        Guid userId,
        CancellationToken cancellationToken)
    {
        try
        {
            // Note: In the current architecture, tasks are already created in Todoist by Claude
            // during the task creation phase. This method would update those tasks with
            // prioritization data if we had task update capability.

            // For now, we log the prioritization recommendations
            foreach (var task in prioritizedTasks)
            {
                var todoistPriority = MapTodoistPriority(task.PriorityLevel);

                var schedulingInfo = task.SchedulingMetadata?.SuggestedTimeSlot != null
                    ? $" | Suggested time: {task.SchedulingMetadata.SuggestedTimeSlot.Start:HH:mm}"
                    : "";

                _logger.LogInformation(
                    "Task '{Title}' - Priority: {Priority} (Todoist: {TodoistPriority}) | Score: {Score:F0} | {Explanation}{SchedulingInfo}",
                    task.Title,
                    task.PriorityLevel,
                    todoistPriority,
                    task.FinalScore,
                    task.Explanation,
                    schedulingInfo);
            }

            // Future enhancement: Call Todoist API to update task priorities
            // This would require implementing a task update capability in TodoistPlugin
            _logger.LogInformation(
                "Prioritization data logged for {Count} tasks. Task updates require Todoist API enhancement.",
                prioritizedTasks.Count);

            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating tasks with prioritization data");
        }
    }

    /// <summary>
    /// Parses Claude's response into RawTask objects for prioritization.
    /// </summary>
    /// <param name="claudeResponse">The Claude agent's response containing task data.</param>
    /// <param name="userId">The user ID for context.</param>
    /// <returns>List of raw tasks ready for prioritization.</returns>
    private List<RawTask> ParseClaudeResponseToRawTasks(string claudeResponse, Guid userId)
    {
        var rawTasks = new List<RawTask>();

        try
        {
            // Extract tasks from agent conversation history (tasks are created via tool calls)
            var history = _claudeAgent.GetHistory();

            foreach (var message in history)
            {
                foreach (var content in message.Content)
                {
                    // Look for tool use content where Claude calls the CreateTask tool
                    if (content is Anthropic.SDK.Messaging.ToolUseContent toolUse &&
                        toolUse.Name == "Todoist-CreateTask")
                    {
                        try
                        {
                            var inputJson = JsonSerializer.Serialize(toolUse.Input);
                            var taskData = JsonDocument.Parse(inputJson);

                            var title = taskData.RootElement.GetProperty("content").GetString() ?? "Untitled Task";
                            var description = taskData.RootElement.TryGetProperty("description", out var descProp)
                                ? descProp.GetString()
                                : null;

                            DateTime? deadline = null;
                            if (taskData.RootElement.TryGetProperty("dueDate", out var dueProp) &&
                                dueProp.ValueKind != JsonValueKind.Null &&
                                !string.IsNullOrWhiteSpace(dueProp.GetString()))
                            {
                                if (DateTime.TryParse(dueProp.GetString(), out var parsedDate))
                                {
                                    deadline = parsedDate;
                                }
                            }

                            var rawTask = new RawTask
                            {
                                Title = title,
                                Description = description,
                                Source = TaskSource.Email, // Default to Email, could be enhanced to detect calendar vs email
                                Deadline = deadline,
                                EstimatedDuration = 30, // Default 30 minutes, could be enhanced
                                Category = ExtractCategoryFromTitle(title),
                                Keywords = ExtractKeywordsFromText(title + " " + (description ?? "")),
                                EmailSender = ExtractEmailSenderFromDescription(description)
                            };

                            rawTasks.Add(rawTask);

                            _logger.LogDebug(
                                "Parsed raw task from Claude response: '{Title}' (deadline: {Deadline})",
                                rawTask.Title, rawTask.Deadline);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to parse task from tool use");
                        }
                    }
                }
            }

            _logger.LogInformation("Parsed {Count} raw tasks from Claude response", rawTasks.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error parsing Claude response to raw tasks");
        }

        return rawTasks;
    }

    /// <summary>
    /// Maps PriorityLevel to Todoist priority (1-4).
    /// </summary>
    /// <param name="priorityLevel">The priority level from prioritization.</param>
    /// <returns>Todoist priority value (1=Low, 4=Critical).</returns>
    private static int MapTodoistPriority(PriorityLevel priorityLevel)
    {
        return priorityLevel switch
        {
            PriorityLevel.Critical => 4,
            PriorityLevel.High => 3,
            PriorityLevel.Medium => 2,
            PriorityLevel.Low => 1,
            _ => 2 // Default to medium priority
        };
    }

    /// <summary>
    /// Retrieves today's calendar events for conflict detection.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of calendar events for today.</returns>
    private async Task<List<CalendarEvent>> GetTodayCalendarEventsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var calendarEvents = new List<CalendarEvent>();

        try
        {
            // Get calendar events from the agent's conversation history
            var history = _claudeAgent.GetHistory();

            foreach (var message in history)
            {
                foreach (var content in message.Content)
                {
                    if (content is Anthropic.SDK.Messaging.ToolResultContent toolResult)
                    {
                        try
                        {
                            var textContent = toolResult.Content
                                ?.OfType<Anthropic.SDK.Messaging.TextContent>()
                                .FirstOrDefault()?.Text ?? "{}";

                            var json = JsonDocument.Parse(textContent);

                            // Check if this is a calendar event result
                            if (json.RootElement.TryGetProperty("events", out var eventsProp) &&
                                eventsProp.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var eventElement in eventsProp.EnumerateArray())
                                {
                                    if (eventElement.TryGetProperty("EventId", out var idProp) &&
                                        eventElement.TryGetProperty("Summary", out var summaryProp) &&
                                        eventElement.TryGetProperty("StartTime", out var startProp) &&
                                        eventElement.TryGetProperty("EndTime", out var endProp))
                                    {
                                        var startTime = DateTime.Parse(startProp.GetString() ?? DateTime.Now.ToString());
                                        var endTime = DateTime.Parse(endProp.GetString() ?? DateTime.Now.AddHours(1).ToString());

                                        // Filter for today's events only
                                        if (startTime.Date == DateTime.Today)
                                        {
                                            var calendarEvent = new CalendarEvent
                                            {
                                                Id = idProp.GetString() ?? Guid.NewGuid().ToString(),
                                                Title = summaryProp.GetString() ?? "Untitled Event",
                                                StartTime = startTime,
                                                EndTime = endTime,
                                                IsMandatory = true
                                            };

                                            calendarEvents.Add(calendarEvent);

                                            _logger.LogDebug(
                                                "Parsed calendar event: '{Title}' ({Start} - {End})",
                                                calendarEvent.Title,
                                                calendarEvent.StartTime.ToString("HH:mm"),
                                                calendarEvent.EndTime.ToString("HH:mm"));
                                        }
                                    }
                                }
                            }
                        }
                        catch (JsonException)
                        {
                            // Ignore JSON parsing errors
                        }
                    }
                }
            }

            _logger.LogInformation("Retrieved {Count} calendar events for today", calendarEvents.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving calendar events");
        }

        return await Task.FromResult(calendarEvents);
    }

    /// <summary>
    /// Extracts category from task title (simple heuristic).
    /// </summary>
    private static string? ExtractCategoryFromTitle(string title)
    {
        var lowerTitle = title.ToLowerInvariant();

        if (lowerTitle.Contains("meeting") || lowerTitle.Contains("call"))
            return "Meeting";
        if (lowerTitle.Contains("email") || lowerTitle.Contains("reply") || lowerTitle.Contains("respond"))
            return "Communication";
        if (lowerTitle.Contains("review") || lowerTitle.Contains("analyze"))
            return "Review";
        if (lowerTitle.Contains("code") || lowerTitle.Contains("develop") || lowerTitle.Contains("implement"))
            return "Development";
        if (lowerTitle.Contains("document") || lowerTitle.Contains("write"))
            return "Documentation";

        return "General";
    }

    /// <summary>
    /// Extracts keywords from text (simple word extraction).
    /// </summary>
    private static List<string> ExtractKeywordsFromText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new List<string>();

        // Simple keyword extraction: split by space and take words > 4 characters
        var words = text.Split(new[] { ' ', ',', '.', ';', ':', '\n', '\r' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return words
            .Where(w => w.Length > 4)
            .Select(w => w.ToLowerInvariant())
            .Distinct()
            .Take(5) // Take top 5 keywords
            .ToList();
    }

    /// <summary>
    /// Extracts email sender from task description if present.
    /// </summary>
    private static string? ExtractEmailSenderFromDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return null;

        // Look for email patterns in description
        var emailRegex = new Regex(@"from\s+([a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,})",
            RegexOptions.IgnoreCase);

        var match = emailRegex.Match(description);
        if (match.Success && match.Groups.Count > 1)
        {
            return match.Groups[1].Value;
        }

        return null;
    }
}

/// <summary>
/// Internal context object to track workflow execution state.
/// </summary>
internal sealed class WorkflowExecutionContext
{
    public Guid ExecutionId { get; init; }
    public Guid UserId { get; init; }
    public DateTime StartedAt { get; init; }
    public string? AnalysisSummary { get; set; }
    public int EmailsAnalyzed { get; set; }
    public int CalendarEventsAnalyzed { get; set; }
    public List<CreatedTask> CreatedTasks { get; init; } = new();
    public List<string> Errors { get; init; } = new();
    public bool MemoryContextIncluded { get; set; }
    public bool PreferencesApplied { get; set; }
}
