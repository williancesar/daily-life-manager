# Daily Life Manager - Quick Start Guide

Get your Daily Life Manager agent up and running in 5 minutes!

## Prerequisites

- .NET 8.0 SDK or later
- Google account (for Gmail and Calendar)
- Todoist account
- Anthropic API key (for Claude)

## Step 1: Install NuGet Packages

```bash
cd /home/willian/Repos/daily-life-manager/src/DailyLifeManager.Agent

dotnet add package Microsoft.SemanticKernel --version 1.66.0
dotnet add package Google.Apis.Gmail.v1
dotnet add package Google.Apis.Calendar.v3
dotnet add package Google.Apis.Auth
dotnet add package Microsoft.Extensions.Options.ConfigurationExtensions
dotnet add package Microsoft.Extensions.Http
```

## Step 2: Set Up Google API Credentials

1. Go to [Google Cloud Console](https://console.cloud.google.com/)
2. Create a new project: "Daily Life Manager"
3. Enable APIs:
   - Gmail API
   - Google Calendar API
4. Create credentials:
   - Go to "Credentials" → "Create Credentials" → "OAuth 2.0 Client ID"
   - Application type: "Desktop app"
   - Name: "Daily Life Manager Desktop"
5. Download credentials as `credentials.json`
6. Place in project root: `/home/willian/Repos/daily-life-manager/src/DailyLifeManager.Agent/credentials.json`

## Step 3: Get Todoist API Token

1. Log in to [Todoist](https://todoist.com)
2. Go to Settings → Integrations
3. Scroll to "Developer" section
4. Copy your API token

## Step 4: Configure Application

Create `appsettings.json`:

```bash
cp appsettings.example.json appsettings.json
```

Edit `appsettings.json`:

```json
{
  "Anthropic": {
    "ApiKey": "your-anthropic-api-key-here"
  },
  "PluginOptions": {
    "Gmail": {
      "CredentialsPath": "credentials.json",
      "TokenPath": "gmail-token.json",
      "ApplicationName": "Daily Life Manager"
    },
    "GoogleCalendar": {
      "CredentialsPath": "credentials.json",
      "TokenPath": "calendar-token.json",
      "ApplicationName": "Daily Life Manager"
    },
    "Todoist": {
      "ApiToken": "your-todoist-api-token-here"
    }
  }
}
```

## Step 5: Create Your Agent Program

Use the provided `Program.example.cs` as a template:

```bash
cp Program.example.cs Program.cs
```

Or create your own minimal version:

```csharp
using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Plugins;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.SemanticKernel;

var builder = Host.CreateApplicationBuilder(args);

// Configure options
builder.Services.Configure<PluginOptions>(
    builder.Configuration.GetSection(PluginOptions.SectionName));

// Register plugins
builder.Services.AddDailyLifeManagerPlugins();

// Add Semantic Kernel with Claude
var apiKey = builder.Configuration["Anthropic:ApiKey"]!;
builder.Services.AddKernel()
    .AddAnthropicChatCompletion(
        modelId: "claude-3-5-sonnet-20241022",
        apiKey: apiKey);

var host = builder.Build();
var kernel = host.Services.GetRequiredService<Kernel>();

// Import plugins
kernel.ImportDailyLifeManagerPlugins(host.Services);

// Test the plugins
var result = await kernel.InvokeAsync(
    "Gmail",
    "GetImportantEmailsAsync",
    new KernelArguments { ["maxResults"] = 5 });

Console.WriteLine(result);
```

## Step 6: Run the Application

```bash
dotnet run
```

On first run:
1. Browser will open for Google OAuth consent
2. Select your Google account
3. Grant permissions for Gmail and Calendar (read-only)
4. Tokens will be saved automatically

## Step 7: Test Each Plugin

### Test Gmail Plugin

```csharp
var emails = await kernel.InvokeAsync(
    "Gmail",
    "GetImportantEmailsAsync",
    new KernelArguments
    {
        ["maxResults"] = 10,
        ["hoursBack"] = 24
    });

Console.WriteLine(emails);
```

### Test Calendar Plugin

```csharp
var events = await kernel.InvokeAsync(
    "GoogleCalendar",
    "GetTodayEventsAsync",
    new KernelArguments
    {
        ["hoursAhead"] = 12
    });

Console.WriteLine(events);
```

### Test Todoist Plugin

```csharp
var task = await kernel.InvokeAsync(
    "Todoist",
    "CreateTaskAsync",
    new KernelArguments
    {
        ["content"] = "Test task from Daily Life Manager",
        ["description"] = "Created via Semantic Kernel plugin",
        ["priority"] = 2,
        ["dueDate"] = "2025-10-21"
    });

Console.WriteLine(task);
```

## Step 8: Enable AI Agent Auto-Calling

```csharp
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Anthropic;

var chatService = kernel.GetRequiredService<IChatCompletionService>();

var settings = new AnthropicPromptExecutionSettings
{
    ToolCallBehavior = AnthropicToolCallBehavior.AutoInvokeKernelFunctions,
    MaxTokens = 4096
};

var chatHistory = new ChatHistory();
chatHistory.AddSystemMessage("You are a helpful daily life manager assistant.");
chatHistory.AddUserMessage("Check my emails and calendar, then create tasks for important items.");

var response = await chatService.GetChatMessageContentAsync(
    chatHistory,
    settings,
    kernel);

Console.WriteLine(response.Content);
```

## Troubleshooting

### "File not found: credentials.json"
- Make sure you downloaded OAuth credentials from Google Cloud Console
- Place in project root directory
- Check file name is exactly `credentials.json`

### "401 Unauthorized" from Todoist
- Verify API token in `appsettings.json`
- Make sure there are no extra spaces or quotes
- Token should start with a long alphanumeric string

### "Invalid OAuth consent"
- Delete `gmail-token.json` and `calendar-token.json`
- Run application again to re-authenticate
- Make sure you're logged into correct Google account

### No emails/events returned
- Check your Gmail has unread/important emails
- Verify time zone settings
- Try increasing `hoursBack` or `hoursAhead` parameters

## Next Steps

1. **Explore the README**: See `/Plugins/README.md` for detailed documentation
2. **Review examples**: Check `Program.example.cs` for advanced patterns
3. **Customize prompts**: Tailor the system message for your workflow
4. **Add error handling**: Implement retry logic and logging
5. **Deploy**: Consider containerization with Docker

## Security Checklist

- [ ] Add `credentials.json` to `.gitignore`
- [ ] Add `*-token.json` to `.gitignore`
- [ ] Add `appsettings.json` to `.gitignore`
- [ ] Use environment variables for production
- [ ] Never commit API keys or tokens
- [ ] Regularly rotate Todoist API token

## Support

For detailed documentation, see:
- `/Plugins/README.md` - Plugin documentation
- `IMPLEMENTATION_SUMMARY.md` - Technical details
- [Semantic Kernel Docs](https://learn.microsoft.com/en-us/semantic-kernel/)
- [Google APIs .NET](https://developers.google.com/api-client-library/dotnet)
- [Todoist API](https://developer.todoist.com/rest/v2/)

---

Happy automating!
