# Daily Life Manager - Agent

AI-powered task orchestration using Claude 3.5 Sonnet and Semantic Kernel to automatically generate prioritized daily todo lists from emails and calendar events.

## Overview

The Daily Life Manager Agent is an intelligent orchestrator that:

1. Analyzes your Gmail inbox for important and unread emails
2. Checks your Google Calendar for today's events
3. Uses Claude AI to understand context and prioritize tasks
4. Automatically creates actionable tasks in Todoist

## Architecture

### Core Components

#### 1. **ClaudeAgent** (`Agents/ClaudeAgent.cs`)
The main AI agent that uses Anthropic's Claude 3.5 Sonnet for reasoning about daily tasks.

- Integrates Anthropic SDK with Semantic Kernel plugins
- Manages conversation history and context
- Executes multi-step workflows with function calling
- Supports iterative reasoning with max iterations safety limit

#### 2. **AnthropicKernelConnector** (`Agents/AnthropicKernelConnector.cs`)
Custom bridge between Anthropic SDK and Semantic Kernel.

- Converts Semantic Kernel functions to Anthropic tool definitions
- Handles function execution and result passing
- Maps parameter types between systems
- Provides error handling for tool execution

#### 3. **DailyTodoOrchestrator** (`Services/DailyTodoOrchestrator.cs`)
High-level service that orchestrates the complete workflow.

- Manages execution lifecycle
- Implements retry logic with exponential backoff
- Parses and tracks created tasks
- Collects metrics and execution metadata

### Plugins

Three Semantic Kernel plugins provide data and actions:

- **GmailPlugin**: Fetches important and unread emails
- **GoogleCalendarPlugin**: Retrieves today's calendar events
- **TodoistPlugin**: Creates tasks in Todoist

These plugins are automatically registered and made available to Claude as tools.

## Getting Started

### Prerequisites

- .NET 9.0 SDK
- Anthropic API key (Claude access)
- Todoist API token
- Google OAuth credentials for Gmail and Calendar

### Configuration

Create an `appsettings.json` file:

```json
{
  "AgentOptions": {
    "AnthropicApiKey": "your-anthropic-api-key-here",
    "Model": "claude-3-5-sonnet-20241022",
    "MaxTokens": 4096,
    "Temperature": 0.7,
    "MaxRetries": 3,
    "MaxIterations": 10,
    "TimeoutSeconds": 120
  },
  "PluginOptions": {
    "Gmail": {
      "CredentialsPath": "credentials.json",
      "TokenPath": "token.json",
      "ApplicationName": "Daily Life Manager",
      "DefaultMaxResults": 10,
      "DefaultHoursBack": 24
    },
    "GoogleCalendar": {
      "CredentialsPath": "credentials.json",
      "TokenPath": "calendar-token.json",
      "ApplicationName": "Daily Life Manager",
      "CalendarId": "primary",
      "DefaultHoursAhead": 24
    },
    "Todoist": {
      "ApiToken": "your-todoist-api-token-here",
      "BaseUrl": "https://api.todoist.com/rest/v2",
      "DefaultProject": "Inbox",
      "DefaultPriority": 1,
      "TimeoutSeconds": 30
    }
  }
}
```

### Usage

#### Basic Usage

```csharp
using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

// Set up configuration and DI
var configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json")
    .Build();

var services = new ServiceCollection();
services.AddLogging(builder => builder.AddConsole());
services.AddAgentServices(configuration);

var serviceProvider = services.BuildServiceProvider();

// Get orchestrator and execute
var orchestrator = serviceProvider.GetRequiredService<DailyTodoOrchestrator>();
var userId = Guid.NewGuid(); // Your user ID

var result = await orchestrator.GenerateDailyTodoListAsync(userId);

if (result.Success)
{
    Console.WriteLine($"Created {result.CreatedTasks.Count} tasks!");
    foreach (var task in result.CreatedTasks)
    {
        Console.WriteLine($"  - {task.Content} (Priority: {task.Priority})");
    }
}
```

#### With Configuration Validation

```csharp
services.AddAgentServicesWithValidation(configuration, validateConfiguration: true);
```

This will validate that all required configuration values are present at startup.

#### In a Scheduled Job

```csharp
public async Task DailyTaskGenerationJob(
    DailyTodoOrchestrator orchestrator,
    Guid userId,
    ILogger logger)
{
    logger.LogInformation("Starting daily task generation");

    var result = await orchestrator.GenerateDailyTodoListAsync(userId);

    if (result.Success)
    {
        logger.LogInformation("Created {Count} tasks", result.CreatedTasks.Count);
        // Store result, send notification, etc.
    }
    else
    {
        logger.LogError("Failed: {Error}", result.ErrorMessage);
        // Handle failure, retry, alert, etc.
    }
}
```

## Workflow

The orchestrator executes the following workflow:

1. **Initialize**: Clear agent history, load prompts
2. **Analysis Phase**: Claude gathers data using available tools
   - Calls `GetImportantEmailsAsync` to fetch emails
   - Calls `GetTodaysEventsAsync` to fetch calendar events
   - Analyzes the data for actionable items
3. **Task Creation Phase**: Claude creates prioritized tasks
   - Calls `CreateTaskAsync` for each identified task
   - Includes context, priority, and due dates
4. **Result Compilation**: Parse results and return summary

## Prompts

The agent uses three prompt files located in `Agents/Prompts/`:

### SystemPrompt.txt
Defines the agent's core role and guidelines:
- Task prioritization criteria
- Analysis approach
- Output format

### AnalysisPrompt.txt
Instructs the agent to gather and analyze data:
- Which functions to call
- What to look for in emails and events
- How to identify priorities

### TaskCreationPrompt.txt
Guides the agent in creating tasks:
- Task formatting guidelines
- Example task structures
- Quality criteria

## Models

### DailyTodoResult
Result returned by the orchestrator:

```csharp
public sealed class DailyTodoResult
{
    public Guid ExecutionId { get; init; }
    public DateTime ExecutedAt { get; init; }
    public bool Success { get; init; }
    public List<CreatedTask> CreatedTasks { get; init; }
    public string? ErrorMessage { get; init; }
    public int DurationMs { get; init; }
    public Guid UserId { get; init; }
    public int EmailsAnalyzed { get; init; }
    public int CalendarEventsAnalyzed { get; init; }
    public string? AnalysisSummary { get; init; }
}
```

### CreatedTask
Represents a task created in Todoist:

```csharp
public sealed class CreatedTask
{
    public string TodoistId { get; init; }
    public string Content { get; init; }
    public string? Description { get; init; }
    public int Priority { get; init; } // 1-4, where 4 is urgent
    public string? DueDate { get; init; } // YYYY-MM-DD format
    public string Url { get; init; }
    public DateTime CreatedAt { get; init; }
}
```

## Error Handling

The orchestrator implements comprehensive error handling:

- **Retry Logic**: Failed API calls are retried up to `MaxRetries` times with exponential backoff
- **Graceful Degradation**: If plugins fail, the workflow continues with available data
- **Detailed Logging**: All steps are logged for debugging
- **Exception Safety**: Exceptions are caught and returned in the result object

## Logging

Structured logging is used throughout:

```csharp
services.AddLogging(builder =>
{
    builder.AddConsole();
    builder.SetMinimumLevel(LogLevel.Information);
});
```

Log levels:
- **Debug**: Agent iterations, tool calls, prompt loading
- **Information**: Workflow phases, task creation, success metrics
- **Warning**: Missing configuration, plugin failures, parse errors
- **Error**: Critical failures, exceptions

## Performance Considerations

- **Execution Time**: Typical workflow takes 10-30 seconds
- **Token Usage**: ~2000-4000 tokens per execution (depends on email/calendar data)
- **Rate Limits**: Respects Anthropic and Todoist rate limits with retry logic
- **Caching**: Agent maintains conversation history for context

## Security

- **API Keys**: Stored in configuration, never logged
- **OAuth Tokens**: Managed by Google libraries, stored in token files
- **Input Validation**: All plugin inputs are validated
- **Error Messages**: Don't expose sensitive information

## Testing

See `Examples/OrchestratorExample.cs` for:
- Complete usage examples
- Testing patterns
- Scheduled job integration
- Configuration examples

## Dependencies

- **Semantic Kernel** 1.66.0: Plugin framework and orchestration
- **Anthropic.SDK** 5.6.0: Claude AI integration
- **Google.Apis.Gmail.v1**: Gmail API access
- **Google.Apis.Calendar.v3**: Google Calendar API access
- **Microsoft.Extensions.Logging**: Structured logging
- **Microsoft.Extensions.DependencyInjection**: DI container

## Troubleshooting

### "AnthropicApiKey is required"
Ensure your `appsettings.json` includes the `AgentOptions:AnthropicApiKey` value.

### "Gmail credentials not found"
Place your Google OAuth credentials JSON file at the path specified in `PluginOptions:Gmail:CredentialsPath`.

### "Rate limit exceeded"
The orchestrator automatically retries with exponential backoff. If you consistently hit rate limits, increase the delay between executions.

### "Agent reached maximum iterations"
The agent couldn't complete the task within `MaxIterations` steps. This is a safety limit. Check logs to see where it's stuck.

## Future Enhancements

- Support for multiple calendars
- Custom task filtering rules
- User preference learning
- Task deduplication across executions
- Integration with more data sources (Slack, Teams, etc.)
- Multi-user execution with database persistence

## License

See project root LICENSE file.
