# Daily Life Manager - Semantic Kernel Plugins

This directory contains Semantic Kernel plugins for the Daily Life Manager agentic system, enabling Claude AI agent to interact with Gmail, Google Calendar, and Todoist.

## Plugins Overview

### 1. GmailPlugin
Fetches important and unread emails from Gmail.

**Function:** `GetImportantEmailsAsync`
- Parameters:
  - `maxResults` (int): Number of emails to fetch (default: 10)
  - `hoursBack` (int): Fetch emails from last N hours (default: 24)
- Returns: JSON with email summaries including subject, sender, date, snippet, and labels

### 2. GoogleCalendarPlugin
Retrieves today's calendar events.

**Function:** `GetTodayEventsAsync`
- Parameters:
  - `hoursAhead` (int): Include events from the next N hours (default: 24)
- Returns: JSON with event details including title, start/end time, location, attendees, and description

### 3. TodoistPlugin
Creates tasks in Todoist.

**Function:** `CreateTaskAsync`
- Parameters:
  - `content` (string): Task title/content (required)
  - `description` (string): Task description (optional)
  - `priority` (int): Priority level 1-4, where 4 is urgent (default: 1)
  - `dueDate` (string): Due date in YYYY-MM-DD format (optional)
  - `project` (string): Project name or ID (optional)
- Returns: JSON with created task info including ID, content, priority, due date, and URL

## Setup Instructions

### Prerequisites

1. **NuGet Packages Required:**
   ```bash
   dotnet add package Microsoft.SemanticKernel --version 1.66.0
   dotnet add package Google.Apis.Gmail.v1
   dotnet add package Google.Apis.Calendar.v3
   dotnet add package Google.Apis.Auth
   dotnet add package Microsoft.Extensions.Options.ConfigurationExtensions
   dotnet add package Microsoft.Extensions.Http
   ```

2. **Google API Setup (Gmail & Calendar):**
   - Go to [Google Cloud Console](https://console.cloud.google.com/)
   - Create a new project or select existing
   - Enable Gmail API and Google Calendar API
   - Create OAuth 2.0 credentials (Desktop app)
   - Download credentials as `credentials.json`
   - Place in the application root directory

3. **Todoist API Setup:**
   - Go to [Todoist Integrations](https://todoist.com/app/settings/integrations)
   - Scroll to "Developer" section
   - Copy your API token
   - Add to configuration (see below)

### Configuration

Copy `appsettings.example.json` to `appsettings.json` and update:

```json
{
  "PluginOptions": {
    "Gmail": {
      "CredentialsPath": "credentials.json",
      "TokenPath": "token.json",
      "ApplicationName": "Daily Life Manager"
    },
    "GoogleCalendar": {
      "CredentialsPath": "credentials.json",
      "TokenPath": "calendar-token.json",
      "CalendarId": "primary"
    },
    "Todoist": {
      "ApiToken": "YOUR_TODOIST_API_TOKEN_HERE"
    }
  }
}
```

### Dependency Injection Setup

In your `Program.cs` or `Startup.cs`:

```csharp
using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Plugins;
using Microsoft.SemanticKernel;

// Configure options
builder.Services.Configure<PluginOptions>(
    builder.Configuration.GetSection(PluginOptions.SectionName));

// Register HttpClient for TodoistPlugin
builder.Services.AddHttpClient<TodoistPlugin>();

// Register plugins
builder.Services.AddSingleton<GmailPlugin>();
builder.Services.AddSingleton<GoogleCalendarPlugin>();
builder.Services.AddSingleton<TodoistPlugin>();

// Add plugins to Semantic Kernel
var kernelBuilder = Kernel.CreateBuilder();

kernelBuilder.Services.AddSingleton(sp => sp.GetRequiredService<GmailPlugin>());
kernelBuilder.Services.AddSingleton(sp => sp.GetRequiredService<GoogleCalendarPlugin>());
kernelBuilder.Services.AddSingleton(sp => sp.GetRequiredService<TodoistPlugin>());

var kernel = kernelBuilder.Build();

// Import plugins
kernel.ImportPluginFromObject(new GmailPlugin(logger, options), "Gmail");
kernel.ImportPluginFromObject(new GoogleCalendarPlugin(logger, options), "GoogleCalendar");
kernel.ImportPluginFromObject(new TodoistPlugin(logger, httpClient, options), "Todoist");
```

## Usage Examples

### Using with Semantic Kernel

```csharp
var kernel = builder.Build();

// Example 1: Fetch important emails
var emailsResult = await kernel.InvokeAsync(
    "Gmail",
    "GetImportantEmailsAsync",
    new KernelArguments
    {
        ["maxResults"] = 5,
        ["hoursBack"] = 12
    });

Console.WriteLine(emailsResult);

// Example 2: Get today's calendar events
var eventsResult = await kernel.InvokeAsync(
    "GoogleCalendar",
    "GetTodayEventsAsync",
    new KernelArguments
    {
        ["hoursAhead"] = 8
    });

Console.WriteLine(eventsResult);

// Example 3: Create a Todoist task
var taskResult = await kernel.InvokeAsync(
    "Todoist",
    "CreateTaskAsync",
    new KernelArguments
    {
        ["content"] = "Review important emails",
        ["description"] = "Check and respond to urgent messages",
        ["priority"] = 3,
        ["dueDate"] = "2025-10-21"
    });

Console.WriteLine(taskResult);
```

### Using with AI Agent (Auto Function Calling)

When integrated with a Claude AI agent using Semantic Kernel's auto function calling:

```csharp
var settings = new OpenAIPromptExecutionSettings
{
    ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions
};

var prompt = @"
Please help me manage my day:
1. Check my important emails from the last 6 hours
2. Show me my calendar for today
3. Create a task to follow up on any urgent items
";

var result = await kernel.InvokePromptAsync(prompt, new(settings));
Console.WriteLine(result);
```

The agent will automatically:
1. Call `GmailPlugin.GetImportantEmailsAsync` to fetch emails
2. Call `GoogleCalendarPlugin.GetTodayEventsAsync` to get calendar events
3. Analyze the information
4. Call `TodoistPlugin.CreateTaskAsync` to create relevant tasks

## Authentication Flow

### Google APIs (Gmail & Calendar)
1. First run will open browser for OAuth consent
2. Authorize the application
3. Token saved to `token.json` / `calendar-token.json`
4. Subsequent runs use cached token
5. Token refreshes automatically when expired

### Todoist API
- Uses API token authentication (Bearer token)
- No OAuth flow required
- Token stored in configuration

## Error Handling

All plugins implement comprehensive error handling:
- Network errors return descriptive JSON error messages
- API rate limits are detected and reported
- Authentication failures are logged with instructions
- Invalid parameters are validated and logged

Example error response:
```json
{
  "success": false,
  "error": "Rate limit exceeded. Please try again later.",
  "timestamp": "2025-10-20T10:30:00Z"
}
```

## Security Considerations

1. **Never commit credentials:**
   - Add `credentials.json`, `token.json`, and `appsettings.json` to `.gitignore`
   - Use environment variables or Azure Key Vault for production

2. **API Token Security:**
   - Todoist API token has full account access
   - Store securely using secrets management
   - Rotate tokens periodically

3. **OAuth Scopes:**
   - Gmail: `GmailService.Scope.GmailReadonly` (read-only access)
   - Calendar: `CalendarService.Scope.CalendarReadonly` (read-only access)
   - Minimize scope to required permissions only

## Troubleshooting

### Gmail/Calendar: "File not found: credentials.json"
- Download OAuth credentials from Google Cloud Console
- Place in application root directory
- Check `CredentialsPath` in configuration

### Gmail/Calendar: "Access token expired"
- Delete `token.json` / `calendar-token.json`
- Re-run application to re-authenticate
- Check system clock is accurate

### Todoist: "401 Unauthorized"
- Verify API token in configuration
- Check token hasn't been revoked
- Ensure token is from correct Todoist account

### Todoist: "429 Too Many Requests"
- Todoist rate limit: ~450 requests per 15 minutes
- Implement exponential backoff
- Cache results when possible

## Models

Located in `Plugins/Models/`:

- **EmailSummary.cs**: Represents Gmail email data
- **CalendarEvent.cs**: Represents Google Calendar events
- **TodoistTask.cs**: Represents Todoist tasks

All models use C# 12 features:
- `required` properties
- `init` accessors
- File-scoped namespaces
- Nullable reference types

## Contributing

When adding new plugins:
1. Implement `[KernelFunction]` attribute on public methods
2. Add `[Description]` attributes for function and parameters
3. Return JSON strings for consistency
4. Add comprehensive error handling
5. Use structured logging
6. Add XML documentation comments
7. Follow existing naming conventions

## License

Part of Daily Life Manager - see root LICENSE file.
