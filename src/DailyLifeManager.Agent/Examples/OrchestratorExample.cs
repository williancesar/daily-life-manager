using DailyLifeManager.Agent.Configuration;
using DailyLifeManager.Agent.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Agent.Examples;

/// <summary>
/// Example demonstrating how to use the Daily Todo Orchestrator.
/// </summary>
public static class OrchestratorExample
{
    /// <summary>
    /// Complete example showing how to set up and execute the daily todo orchestrator.
    /// </summary>
    public static async Task RunCompleteExampleAsync()
    {
        // Step 1: Build configuration
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        // Step 2: Set up dependency injection
        var services = new ServiceCollection();

        // Add logging
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
        });

        // Add agent services with validation
        services.AddAgentServicesWithValidation(configuration, validateConfiguration: true);

        // Build service provider
        var serviceProvider = services.BuildServiceProvider();

        // Step 3: Get the orchestrator service
        var orchestrator = serviceProvider.GetRequiredService<DailyTodoOrchestrator>();
        var logger = serviceProvider.GetRequiredService<ILogger<DailyTodoOrchestrator>>();

        // Step 4: Execute the workflow
        var userId = Guid.NewGuid(); // In real usage, this would come from authentication

        logger.LogInformation("Starting daily todo list generation for user {UserId}", userId);

        try
        {
            var result = await orchestrator.GenerateDailyTodoListAsync(
                userId,
                CancellationToken.None);

            // Step 5: Display results
            Console.WriteLine("\n=== Daily Todo List Generation Result ===");
            Console.WriteLine($"Execution ID: {result.ExecutionId}");
            Console.WriteLine($"Success: {result.Success}");
            Console.WriteLine($"Duration: {result.DurationMs}ms");
            Console.WriteLine($"Emails Analyzed: {result.EmailsAnalyzed}");
            Console.WriteLine($"Calendar Events Analyzed: {result.CalendarEventsAnalyzed}");
            Console.WriteLine($"\nCreated {result.CreatedTasks.Count} tasks:");

            foreach (var task in result.CreatedTasks)
            {
                Console.WriteLine($"\n  - [{GetPriorityLabel(task.Priority)}] {task.Content}");
                if (!string.IsNullOrEmpty(task.Description))
                {
                    Console.WriteLine($"    Description: {task.Description}");
                }
                if (!string.IsNullOrEmpty(task.DueDate))
                {
                    Console.WriteLine($"    Due: {task.DueDate}");
                }
                Console.WriteLine($"    URL: {task.Url}");
            }

            if (!string.IsNullOrEmpty(result.AnalysisSummary))
            {
                Console.WriteLine($"\nAnalysis Summary:\n{result.AnalysisSummary}");
            }

            if (!result.Success)
            {
                Console.WriteLine($"\nError: {result.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to generate daily todo list");
            Console.WriteLine($"\nError: {ex.Message}");
        }

        // Cleanup
        if (serviceProvider is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    /// <summary>
    /// Simple example showing minimal setup.
    /// </summary>
    public static async Task RunMinimalExampleAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json")
            .Build();

        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddConsole());
        services.AddAgentServices(configuration);

        var serviceProvider = services.BuildServiceProvider();
        var orchestrator = serviceProvider.GetRequiredService<DailyTodoOrchestrator>();

        var result = await orchestrator.GenerateDailyTodoListAsync(Guid.NewGuid());

        Console.WriteLine($"Success: {result.Success}");
        Console.WriteLine($"Created {result.CreatedTasks.Count} tasks");
    }

    /// <summary>
    /// Example showing how to use the orchestrator in a scheduled job.
    /// </summary>
    public static async Task RunScheduledJobExampleAsync(
        DailyTodoOrchestrator orchestrator,
        Guid userId,
        ILogger logger)
    {
        logger.LogInformation("Starting scheduled daily todo generation for user {UserId}", userId);

        try
        {
            var result = await orchestrator.GenerateDailyTodoListAsync(
                userId,
                CancellationToken.None);

            if (result.Success)
            {
                logger.LogInformation(
                    "Successfully created {TaskCount} tasks for user {UserId}",
                    result.CreatedTasks.Count,
                    userId);

                // In a real application, you might want to:
                // - Store the result in a database
                // - Send a notification to the user
                // - Update user preferences based on success/failure
            }
            else
            {
                logger.LogError(
                    "Failed to generate daily todo list for user {UserId}: {Error}",
                    userId,
                    result.ErrorMessage);

                // Handle failure:
                // - Retry with exponential backoff
                // - Alert administrators
                // - Store failure for later analysis
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Exception in scheduled job for user {UserId}", userId);

            // Exception handling:
            // - Ensure the job doesn't crash the scheduler
            // - Log for monitoring and alerting
            // - Potentially send error notifications
        }
    }

    /// <summary>
    /// Example showing how to test the orchestrator with custom configuration.
    /// </summary>
    public static async Task RunTestExampleAsync()
    {
        // Build in-memory configuration for testing
        var configValues = new Dictionary<string, string>
        {
            ["AgentOptions:AnthropicApiKey"] = "your-test-api-key",
            ["AgentOptions:Model"] = "claude-3-5-sonnet-20241022",
            ["AgentOptions:MaxTokens"] = "4096",
            ["AgentOptions:Temperature"] = "0.7",
            ["AgentOptions:MaxRetries"] = "3",
            ["PluginOptions:Todoist:ApiToken"] = "your-test-todoist-token",
            ["PluginOptions:Todoist:BaseUrl"] = "https://api.todoist.com/rest/v2",
            ["PluginOptions:Gmail:CredentialsPath"] = "test-credentials.json",
            ["PluginOptions:GoogleCalendar:CredentialsPath"] = "test-credentials.json"
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues!)
            .Build();

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Debug);
        });

        // Don't validate in tests (credentials might not exist)
        services.AddAgentServices(configuration);

        var serviceProvider = services.BuildServiceProvider();
        var orchestrator = serviceProvider.GetRequiredService<DailyTodoOrchestrator>();

        // Execute with test user
        var testUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var result = await orchestrator.GenerateDailyTodoListAsync(testUserId);

        // Assert results
        Console.WriteLine($"Test Result: {(result.Success ? "PASS" : "FAIL")}");
        Console.WriteLine($"Duration: {result.DurationMs}ms");
        Console.WriteLine($"Tasks Created: {result.CreatedTasks.Count}");
    }

    /// <summary>
    /// Gets a human-readable priority label.
    /// </summary>
    private static string GetPriorityLabel(int priority)
    {
        return priority switch
        {
            4 => "P4-URGENT",
            3 => "P3-HIGH",
            2 => "P2-MEDIUM",
            1 => "P1-LOW",
            _ => $"P{priority}"
        };
    }
}

/// <summary>
/// Example configuration file (appsettings.json) structure.
/// </summary>
public static class ConfigurationExample
{
    /// <summary>
    /// Returns an example appsettings.json structure as a string.
    /// </summary>
    public static string GetExampleConfiguration()
    {
        return @"{
  ""AgentOptions"": {
    ""AnthropicApiKey"": ""your-anthropic-api-key-here"",
    ""Model"": ""claude-3-5-sonnet-20241022"",
    ""MaxTokens"": 4096,
    ""Temperature"": 0.7,
    ""MaxRetries"": 3,
    ""MaxIterations"": 10,
    ""TimeoutSeconds"": 120,
    ""SystemPromptPath"": ""Agents/Prompts/SystemPrompt.txt"",
    ""AnalysisPromptPath"": ""Agents/Prompts/AnalysisPrompt.txt"",
    ""TaskCreationPromptPath"": ""Agents/Prompts/TaskCreationPrompt.txt""
  },
  ""PluginOptions"": {
    ""Gmail"": {
      ""CredentialsPath"": ""credentials.json"",
      ""TokenPath"": ""token.json"",
      ""ApplicationName"": ""Daily Life Manager"",
      ""DefaultMaxResults"": 10,
      ""DefaultHoursBack"": 24
    },
    ""GoogleCalendar"": {
      ""CredentialsPath"": ""credentials.json"",
      ""TokenPath"": ""calendar-token.json"",
      ""ApplicationName"": ""Daily Life Manager"",
      ""CalendarId"": ""primary"",
      ""DefaultHoursAhead"": 24
    },
    ""Todoist"": {
      ""ApiToken"": ""your-todoist-api-token-here"",
      ""BaseUrl"": ""https://api.todoist.com/rest/v2"",
      ""DefaultProject"": ""Inbox"",
      ""DefaultPriority"": 1,
      ""TimeoutSeconds"": 30
    }
  },
  ""Logging"": {
    ""LogLevel"": {
      ""Default"": ""Information"",
      ""Microsoft"": ""Warning"",
      ""System"": ""Warning"",
      ""DailyLifeManager"": ""Debug""
    }
  }
}";
    }
}
