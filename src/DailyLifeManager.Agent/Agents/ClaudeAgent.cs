using System.Diagnostics;
using System.Text;
using Anthropic.SDK;
using Anthropic.SDK.Messaging;
using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Models;
using DailyLifeManager.Core.Models.Preferences;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;

namespace DailyLifeManager.Agent.Agents;

/// <summary>
/// Core orchestrator agent that uses Claude AI to reason about daily tasks.
/// Integrates Anthropic SDK with Semantic Kernel plugins for intelligent task management.
/// </summary>
public sealed class ClaudeAgent
{
    private readonly ILogger<ClaudeAgent> _logger;
    private readonly AgentOptions _options;
    private readonly Kernel _kernel;
    private readonly AnthropicClient _anthropicClient;
    private readonly AnthropicKernelConnector _connector;
    private readonly List<Message> _conversationHistory;

    /// <summary>
    /// Initializes a new instance of the <see cref="ClaudeAgent"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    /// <param name="loggerFactory">Logger factory for creating child loggers.</param>
    /// <param name="options">Agent configuration options.</param>
    /// <param name="kernel">Semantic Kernel instance with registered plugins.</param>
    public ClaudeAgent(
        ILogger<ClaudeAgent> logger,
        ILoggerFactory loggerFactory,
        IOptions<AgentOptions> options,
        Kernel kernel)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _kernel = kernel ?? throw new ArgumentNullException(nameof(kernel));

        // Initialize Anthropic client
        _anthropicClient = new AnthropicClient(new APIAuthentication(_options.AnthropicApiKey));

        // Create connector with its own logger
        var connectorLogger = loggerFactory.CreateLogger<AnthropicKernelConnector>();
        _connector = new AnthropicKernelConnector(
            connectorLogger,
            _kernel,
            _anthropicClient);

        _conversationHistory = new List<Message>();

        _logger.LogInformation("ClaudeAgent initialized with model: {Model}", _options.Model);
    }

    /// <summary>
    /// Clears all currently registered plugins from the kernel.
    /// </summary>
    public void ClearPlugins()
    {
        _kernel.Plugins.Clear();
        _logger.LogInformation("Cleared all plugins from kernel");
    }

    /// <summary>
    /// Registers a plugin with the kernel.
    /// </summary>
    /// <param name="plugin">The plugin instance to register.</param>
    /// <param name="pluginName">The name to register the plugin under.</param>
    public void RegisterPlugin(object plugin, string pluginName)
    {
        if (plugin == null)
        {
            throw new ArgumentNullException(nameof(plugin));
        }

        if (string.IsNullOrWhiteSpace(pluginName))
        {
            throw new ArgumentException("Plugin name cannot be empty.", nameof(pluginName));
        }

        _kernel.ImportPluginFromObject(plugin, pluginName);
        _logger.LogInformation("Registered plugin: {PluginName}", pluginName);
    }

    /// <summary>
    /// Executes the main workflow: gather information, analyze, and generate task creation instructions.
    /// </summary>
    /// <param name="userPrompt">Initial user prompt to start the workflow.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent's final response containing task creation summary.</returns>
    public async Task<string> ExecuteWorkflowAsync(
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            _logger.LogInformation("Starting Claude agent workflow");

            // Load system prompt
            var systemPrompt = await LoadSystemPromptAsync();

            // Get available tools from Semantic Kernel plugins
            var tools = _connector.GetAnthropicTools();

            _logger.LogInformation("Agent has access to {ToolCount} tools", tools.Count);

            // Add user message to conversation
            _conversationHistory.Add(new Message
            {
                Role = RoleType.User,
                Content = new List<ContentBase> { new Anthropic.SDK.Messaging.TextContent { Text = userPrompt } }
            });

            // Execute agent loop with function calling
            var finalResponse = await ExecuteAgentLoopAsync(
                systemPrompt,
                tools,
                cancellationToken);

            stopwatch.Stop();
            _logger.LogInformation("Claude agent workflow completed in {Duration}ms", stopwatch.ElapsedMilliseconds);

            return finalResponse;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error executing Claude agent workflow");
            throw;
        }
    }

    /// <summary>
    /// Executes the agent loop with function calling support.
    /// Continues until Claude provides a final text response or max iterations reached.
    /// </summary>
    private async Task<string> ExecuteAgentLoopAsync(
        string systemPrompt,
        List<Anthropic.SDK.Common.Tool> tools,
        CancellationToken cancellationToken)
    {
        var iteration = 0;
        var maxIterations = _options.MaxIterations;

        while (iteration < maxIterations)
        {
            iteration++;
            _logger.LogDebug("Agent iteration {Iteration}/{MaxIterations}", iteration, maxIterations);

            try
            {
                // Create message request
                var request = new MessageParameters
                {
                    Model = _options.Model,
                    MaxTokens = _options.MaxTokens,
                    Temperature = (decimal?)_options.Temperature,
                    System = new List<SystemMessage> { new SystemMessage(systemPrompt) },
                    Messages = _conversationHistory,
                    Tools = tools
                };

                // Call Claude API
                var response = await _anthropicClient.Messages.GetClaudeMessageAsync(
                    request,
                    cancellationToken);

                if (response == null)
                {
                    throw new InvalidOperationException("Received null response from Claude API");
                }

                _logger.LogDebug("Claude response - StopReason: {StopReason}", response.StopReason);

                // Add assistant response to history
                _conversationHistory.Add(new Message
                {
                    Role = RoleType.Assistant,
                    Content = response.Content
                });

                // Check if we need to execute tools
                if (response.StopReason == "tool_use")
                {
                    var toolResults = await ExecuteToolsAsync(response.Content, cancellationToken);

                    // Add tool results to conversation
                    _conversationHistory.Add(new Message
                    {
                        Role = RoleType.User,
                        Content = toolResults
                    });

                    // Continue loop to get next response
                    continue;
                }

                // If we get here, Claude has finished (stop reason is "end_turn" or "max_tokens")
                // Extract final text response
                var finalText = ExtractTextFromContent(response.Content);

                if (string.IsNullOrWhiteSpace(finalText))
                {
                    _logger.LogWarning("Claude finished but provided no text response");
                    return "Agent completed but provided no response.";
                }

                return finalText;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in agent loop iteration {Iteration}", iteration);
                throw;
            }
        }

        _logger.LogWarning("Agent reached maximum iterations ({MaxIterations})", maxIterations);
        return "Agent reached maximum iterations without completing the task.";
    }

    /// <summary>
    /// Executes all tool calls in the response content.
    /// </summary>
    private async Task<List<ContentBase>> ExecuteToolsAsync(
        List<ContentBase> content,
        CancellationToken cancellationToken)
    {
        var toolResults = new List<ContentBase>();

        foreach (var contentBlock in content)
        {
            if (contentBlock is ToolUseContent toolUse)
            {
                _logger.LogInformation("Executing tool: {ToolName} (ID: {ToolId})",
                    toolUse.Name, toolUse.Id);

                var result = await _connector.ExecuteToolAsync(toolUse, cancellationToken);
                toolResults.Add(result);

                var resultText = result.Content?.FirstOrDefault() is Anthropic.SDK.Messaging.TextContent tc ? tc.Text : "";
                _logger.LogDebug("Tool {ToolName} result: {ResultPreview}",
                    toolUse.Name,
                    resultText?.Length > 100
                        ? resultText[..100] + "..."
                        : resultText);
            }
        }

        _logger.LogInformation("Executed {Count} tools", toolResults.Count);
        return toolResults;
    }

    /// <summary>
    /// Extracts text content from Claude's response content blocks.
    /// </summary>
    private static string ExtractTextFromContent(List<ContentBase> content)
    {
        var textBuilder = new StringBuilder();

        foreach (var contentBlock in content)
        {
            if (contentBlock is Anthropic.SDK.Messaging.TextContent textContent)
            {
                textBuilder.AppendLine(textContent.Text);
            }
        }

        return textBuilder.ToString().Trim();
    }

    /// <summary>
    /// Loads the system prompt from file.
    /// </summary>
    private async Task<string> LoadSystemPromptAsync()
    {
        try
        {
            var promptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _options.SystemPromptPath);

            if (!File.Exists(promptPath))
            {
                _logger.LogWarning("System prompt file not found at {Path}, using default", promptPath);
                return GetDefaultSystemPrompt();
            }

            var prompt = await File.ReadAllTextAsync(promptPath);
            _logger.LogDebug("Loaded system prompt from {Path} ({Length} characters)", promptPath, prompt.Length);

            return prompt;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load system prompt file, using default");
            return GetDefaultSystemPrompt();
        }
    }

    /// <summary>
    /// Gets the default system prompt if file loading fails.
    /// </summary>
    private static string GetDefaultSystemPrompt()
    {
        return @"You are a personal productivity manager AI assistant. Your job is to help users manage their daily tasks effectively by analyzing multiple data sources and creating a balanced, prioritized daily plan.

Use the available functions to gather information from emails and calendar, analyze the data, and create tasks in Todoist.";
    }

    /// <summary>
    /// Clears the conversation history.
    /// Useful for starting a fresh conversation with the agent.
    /// </summary>
    public void ClearHistory()
    {
        _conversationHistory.Clear();
        _logger.LogInformation("Conversation history cleared");
    }

    /// <summary>
    /// Gets the current conversation history.
    /// </summary>
    public IReadOnlyList<Message> GetHistory() => _conversationHistory.AsReadOnly();

    /// <summary>
    /// Executes the workflow with user preferences applied to the system prompt.
    /// </summary>
    /// <param name="userPrompt">Initial user prompt to start the workflow.</param>
    /// <param name="preferences">User preferences to apply.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent's final response containing task creation summary.</returns>
    public async Task<string> ExecuteWorkflowWithPreferencesAsync(
        string userPrompt,
        UserPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            _logger.LogInformation("Starting Claude agent workflow with user preferences");

            // Load system prompt with preferences
            var systemPrompt = await LoadSystemPromptWithPreferencesAsync(preferences);

            // Get available tools from Semantic Kernel plugins
            var tools = _connector.GetAnthropicTools();

            _logger.LogInformation("Agent has access to {ToolCount} tools", tools.Count);

            // Add user message to conversation
            _conversationHistory.Add(new Message
            {
                Role = RoleType.User,
                Content = new List<ContentBase> { new Anthropic.SDK.Messaging.TextContent { Text = userPrompt } }
            });

            // Execute agent loop with function calling
            var finalResponse = await ExecuteAgentLoopAsync(
                systemPrompt,
                tools,
                cancellationToken);

            stopwatch.Stop();
            _logger.LogInformation("Claude agent workflow completed in {Duration}ms", stopwatch.ElapsedMilliseconds);

            return finalResponse;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error executing Claude agent workflow");
            throw;
        }
    }

    /// <summary>
    /// Loads the system prompt and appends user preference context.
    /// </summary>
    /// <param name="preferences">User preferences to include in the prompt.</param>
    /// <returns>The complete system prompt with preferences.</returns>
    private async Task<string> LoadSystemPromptWithPreferencesAsync(UserPreferences preferences)
    {
        var basePrompt = await LoadSystemPromptAsync();
        var preferenceContext = BuildPreferenceContext(preferences);

        return $"{basePrompt}\n\n{preferenceContext}";
    }

    /// <summary>
    /// Builds a formatted preference context string from user preferences.
    /// </summary>
    /// <param name="preferences">User preferences to format.</param>
    /// <returns>Formatted preference context for the system prompt.</returns>
    private static string BuildPreferenceContext(UserPreferences preferences)
    {
        var context = PreferenceContext.FromUserPreferences(preferences);
        return context.ToPromptFormat();
    }
}
