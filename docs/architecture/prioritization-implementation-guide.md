# Task Prioritization Implementation Guide
## Detailed Technical Specifications

### Quick Reference Implementation Checklist

- [ ] Create Core Models in `Core/Models/Prioritization/`
- [ ] Define Service Interfaces in `Core/Interfaces/Services/`
- [ ] Implement Priority Calculator in `Infrastructure/Services/Prioritization/`
- [ ] Create Calendar Conflict Detector
- [ ] Implement Scheduling Strategies (4 strategies)
- [ ] Build Main Prioritization Service
- [ ] Integrate with ClaudeOrchestrator
- [ ] Add Configuration Support
- [ ] Write Unit Tests (minimum 80% coverage)
- [ ] Create Integration Tests

---

## Detailed Algorithm Specifications

### 1. Email Sender Priority Scoring

```csharp
private float CalculateSenderBoost(GeneratedTask task, UserPreferences preferences)
{
    if (task.Source != TaskSource.Email || string.IsNullOrEmpty(task.SourceReference))
        return 0f;

    var email = task.SourceReference.ToLowerInvariant();

    // Check exact sender match
    if (preferences.PriorityRules?.EmailSenderPriority?.TryGetValue(email, out var priority) == true)
    {
        return priority switch
        {
            "critical" => 30f,
            "high" => 20f,
            "medium" => 10f,
            "low" => -10f,
            _ => 0f
        };
    }

    // Check domain priority
    var domain = ExtractDomain(email);
    if (preferences.PriorityRules?.DomainPriority?.TryGetValue(domain, out var domainPriority) == true)
    {
        return domainPriority switch
        {
            "critical" => 25f,
            "high" => 15f,
            "medium" => 8f,
            "low" => -5f,
            _ => 0f
        };
    }

    return 0f;
}
```

### 2. Keyword Matching Algorithm

```csharp
private float CalculateKeywordBoost(GeneratedTask task, UserPreferences preferences)
{
    if (preferences.PriorityRules?.KeywordPriority == null)
        return 0f;

    var textToSearch = $"{task.TaskTitle} {task.TaskDescription}".ToLowerInvariant();
    var totalBoost = 0f;
    var matchCount = 0;

    foreach (var (keyword, boost) in preferences.PriorityRules.KeywordPriority)
    {
        if (textToSearch.Contains(keyword.ToLowerInvariant()))
        {
            totalBoost += boost;
            matchCount++;
        }
    }

    // Apply diminishing returns for multiple matches
    if (matchCount > 1)
    {
        totalBoost = totalBoost * (1f + (matchCount - 1) * 0.2f) / matchCount;
    }

    return Math.Min(totalBoost, 30f); // Cap at 30 points
}
```

### 3. Deadline Urgency Calculation

```csharp
private float CalculateUrgencyMultiplier(GeneratedTask task, UserPreferences preferences)
{
    if (!task.DueDate.HasValue)
        return 1.0f;

    var today = DateOnly.FromDateTime(DateTime.Today);
    var daysUntilDue = task.DueDate.Value.DayNumber - today.DayNumber;

    // Get threshold from preferences or use default
    var urgencyThreshold = preferences.PriorityRules?.DeadlineUrgencyThreshold ?? 3;

    return daysUntilDue switch
    {
        < 0 => 2.0f,                           // Overdue - maximum urgency
        0 => 1.9f,                             // Due today
        1 => 1.7f,                             // Due tomorrow
        var d when d <= urgencyThreshold => 1.5f,  // Within urgency threshold
        var d when d <= 7 => 1.2f,            // Within a week
        var d when d <= 14 => 1.1f,           // Within two weeks
        _ => 1.0f                             // No urgency boost
    };
}
```

### 4. Time-of-Day Optimization

```csharp
private float CalculateTimeOfDayBoost(PrioritizedTask task, SchedulingContext context)
{
    var scheduledTime = task.SuggestedSlot?.StartTime.TimeOfDay ?? TimeOnly.MinValue;
    var timeOfDay = DetermineTimeOfDay(scheduledTime);

    // Get time-based preferences
    var timePrefs = context.Preferences.PriorityRules?.TimeBasedPrioritySettings;
    if (timePrefs == null)
        return 0f;

    // Check if task category matches preferred time
    var category = task.Task.Category ?? "General";

    return timeOfDay switch
    {
        TimeOfDay.Morning when timePrefs.MorningCategories.Contains(category) => 15f,
        TimeOfDay.Afternoon when timePrefs.AfternoonCategories.Contains(category) => 15f,
        TimeOfDay.Evening when timePrefs.EveningCategories.Contains(category) => 15f,
        _ => 0f
    };
}

private TimeOfDay DetermineTimeOfDay(TimeOnly time)
{
    return time.Hour switch
    {
        >= 6 and < 9 => TimeOfDay.EarlyMorning,
        >= 9 and < 12 => TimeOfDay.Morning,
        >= 12 and < 15 => TimeOfDay.Afternoon,
        >= 15 and < 18 => TimeOfDay.LateAfternoon,
        >= 18 and < 21 => TimeOfDay.Evening,
        _ => TimeOfDay.Night
    };
}
```

### 5. Calendar Conflict Scoring

```csharp
private float CalculateConflictPenalty(GeneratedTask task, CalendarContext calendar)
{
    if (!task.DueDateTime.HasValue)
        return 0f;

    var taskStart = task.DueDateTime.Value;
    var taskEnd = taskStart.AddMinutes(task.EstimatedDurationMinutes ?? 30);

    var conflicts = calendar.Events
        .Where(e => IsTimeOverlapping(taskStart, taskEnd, e.StartTime, e.EndTime))
        .ToList();

    if (!conflicts.Any())
        return 0f;

    // Calculate penalty based on conflict severity
    var penalty = 0f;
    foreach (var conflict in conflicts)
    {
        var overlapMinutes = CalculateOverlapMinutes(taskStart, taskEnd, conflict.StartTime, conflict.EndTime);
        var overlapPercentage = overlapMinutes / (task.EstimatedDurationMinutes ?? 30);

        // More penalty for important calendar events
        var importanceMultiplier = conflict.IsMandatory ? 2.0f : 1.0f;

        penalty += overlapPercentage * 20f * importanceMultiplier;
    }

    return Math.Min(penalty, 50f); // Cap penalty at 50 points
}
```

---

## Data Models Implementation

### Extended GeneratedTask Properties

```csharp
// Add to GeneratedTask entity or create extension class
public static class GeneratedTaskExtensions
{
    public static bool IsBlockingOthers(this GeneratedTask task)
    {
        // Check if task has dependent tasks
        // This could be determined by AI reasoning or task relationships
        return task.AiReasoning?.Contains("blocking", StringComparison.OrdinalIgnoreCase) ?? false;
    }

    public static bool RequiresFocus(this GeneratedTask task, TaskCategories categories)
    {
        if (categories.CategoryConfigs.TryGetValue(task.Category ?? "", out var config))
        {
            return config.RequiresFocus;
        }

        // Default: Important tasks require focus
        return task.Priority >= TaskPriority.Important;
    }

    public static TimeSpan GetEstimatedDuration(this GeneratedTask task, TaskCategories categories)
    {
        // First, use task's own estimate
        if (task.EstimatedDurationMinutes.HasValue)
            return TimeSpan.FromMinutes(task.EstimatedDurationMinutes.Value);

        // Then, use category default
        if (categories.CategoryConfigs.TryGetValue(task.Category ?? "", out var config)
            && config.DefaultDurationMinutes.HasValue)
        {
            return TimeSpan.FromMinutes(config.DefaultDurationMinutes.Value);
        }

        // Finally, use priority-based default
        return task.Priority switch
        {
            TaskPriority.Critical => TimeSpan.FromMinutes(60),
            TaskPriority.Important => TimeSpan.FromMinutes(45),
            TaskPriority.Normal => TimeSpan.FromMinutes(30),
            TaskPriority.Optional => TimeSpan.FromMinutes(15),
            _ => TimeSpan.FromMinutes(30)
        };
    }
}
```

### Priority Result Models

```csharp
// Core/Models/Prioritization/PrioritizationResult.cs
namespace DailyLifeManager.Core.Models.Prioritization;

public sealed class PrioritizationResult
{
    public required IEnumerable<PrioritizedTask> PrioritizedTasks { get; init; }
    public required PrioritizationStatistics Statistics { get; init; }
    public IEnumerable<PrioritizationWarning> Warnings { get; init; } = Array.Empty<PrioritizationWarning>();
    public TimeSpan ProcessingTime { get; init; }
}

public sealed class PrioritizationStatistics
{
    public int TotalTasksProcessed { get; init; }
    public int TasksScheduled { get; init; }
    public int TasksDeferred { get; init; }
    public int ConflictsDetected { get; init; }
    public int ConflictsResolved { get; init; }
    public Dictionary<TaskPriority, int> TasksByPriority { get; init; } = new();
    public Dictionary<string, int> TasksByCategory { get; init; } = new();
    public TimeSpan TotalScheduledTime { get; init; }
    public TimeSpan AvailableTime { get; init; }
    public float UtilizationPercentage =>
        AvailableTime > TimeSpan.Zero
            ? (float)(TotalScheduledTime.TotalMinutes / AvailableTime.TotalMinutes * 100)
            : 0f;
}

public sealed class PrioritizationWarning
{
    public WarningType Type { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? TaskId { get; init; }
    public string? RecommendedAction { get; init; }
}

public enum WarningType
{
    WorkloadExceeded,
    InsufficientTime,
    UnresolvedConflict,
    MissingInformation,
    CategoryLimitExceeded,
    LowPriorityTasksSkipped
}
```

---

## Complete Service Implementation

### TaskPrioritizationService Full Implementation

```csharp
// Infrastructure/Services/Prioritization/TaskPrioritizationService.cs
namespace DailyLifeManager.Infrastructure.Services.Prioritization;

public class TaskPrioritizationService : ITaskPrioritizationService
{
    private readonly IPriorityCalculator _priorityCalculator;
    private readonly ICalendarConflictDetector _conflictDetector;
    private readonly ISchedulingStrategyFactory _strategyFactory;
    private readonly IPreferenceService _preferenceService;
    private readonly ILogger<TaskPrioritizationService> _logger;

    public async Task<PrioritizationResult> PrioritizeTasksAsync(
        IEnumerable<GeneratedTask> tasks,
        PrioritizationContext context,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var warnings = new List<PrioritizationWarning>();

        try
        {
            _logger.LogInformation("Starting prioritization for {TaskCount} tasks", tasks.Count());

            // Step 1: Calculate priority scores
            var prioritizedTasks = await CalculatePrioritiesAsync(tasks, context, cancellationToken);

            // Step 2: Detect calendar conflicts
            var conflicts = await _conflictDetector.DetectConflictsAsync(
                tasks,
                context.CalendarEvents,
                cancellationToken);

            // Step 3: Apply conflict penalties
            ApplyConflictPenalties(prioritizedTasks, conflicts);

            // Step 4: Sort by final score
            var sortedTasks = prioritizedTasks
                .OrderByDescending(t => t.Score.FinalScore)
                .ToList();

            // Step 5: Apply task limits
            var (selectedTasks, deferredTasks) = ApplyTaskLimits(sortedTasks, context, warnings);

            // Step 6: Apply scheduling strategy
            var strategy = _strategyFactory.GetStrategy(
                context.Preferences.WorkingHours?.PreferredSchedulingStrategy ?? SchedulingStrategy.Balanced);

            var schedulingContext = BuildSchedulingContext(context);
            var scheduledTasks = strategy.Schedule(selectedTasks, schedulingContext);

            // Step 7: Assign ranks
            AssignRanks(scheduledTasks);

            // Step 8: Build statistics
            var statistics = BuildStatistics(scheduledTasks, deferredTasks, conflicts);

            stopwatch.Stop();

            return new PrioritizationResult
            {
                PrioritizedTasks = scheduledTasks,
                Statistics = statistics,
                Warnings = warnings,
                ProcessingTime = stopwatch.Elapsed
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during task prioritization");
            throw;
        }
    }

    private async Task<List<PrioritizedTask>> CalculatePrioritiesAsync(
        IEnumerable<GeneratedTask> tasks,
        PrioritizationContext context,
        CancellationToken cancellationToken)
    {
        var calendarContext = new CalendarContext
        {
            Events = context.CalendarEvents,
            AvailableSlots = await _conflictDetector.FindAvailableSlotsAsync(
                context.TargetDate.ToDateTime(TimeOnly.MinValue),
                context.TargetDate.ToDateTime(TimeOnly.MaxValue),
                context.CalendarEvents,
                context.Preferences.WorkingHours ?? new WorkingHours
                {
                    DefaultStart = "09:00",
                    DefaultEnd = "17:00"
                },
                cancellationToken)
        };

        var prioritizedTasks = new List<PrioritizedTask>();

        foreach (var task in tasks)
        {
            var score = _priorityCalculator.Calculate(task, context.Preferences, calendarContext);

            prioritizedTasks.Add(new PrioritizedTask
            {
                Task = task,
                Score = score,
                ScheduleToday = ShouldScheduleToday(task, score, context)
            });
        }

        return prioritizedTasks;
    }

    private bool ShouldScheduleToday(GeneratedTask task, PriorityScore score, PrioritizationContext context)
    {
        // Always schedule if due today or overdue
        if (task.DueDate.HasValue && task.DueDate.Value <= context.TargetDate)
            return true;

        // Schedule high priority tasks
        if (score.Priority >= TaskPriority.Important)
            return true;

        // Check if there's available capacity
        if (context.Workload?.CurrentTaskCount < context.MaxTasks)
            return true;

        return false;
    }

    private (IEnumerable<PrioritizedTask> selected, IEnumerable<PrioritizedTask> deferred)
        ApplyTaskLimits(List<PrioritizedTask> sortedTasks, PrioritizationContext context, List<PrioritizationWarning> warnings)
    {
        var selected = new List<PrioritizedTask>();
        var deferred = new List<PrioritizedTask>();
        var categoryCount = new Dictionary<string, int>();

        foreach (var task in sortedTasks)
        {
            // Check overall task limit
            if (selected.Count >= context.MaxTasks)
            {
                deferred.Add(task);
                continue;
            }

            // Check category limits
            var category = task.Task.Category ?? "General";
            if (context.Preferences.TaskCategories?.CategoryConfigs.TryGetValue(category, out var config) == true)
            {
                if (config.MaxTasksPerDay.HasValue)
                {
                    var currentCount = categoryCount.GetValueOrDefault(category, 0);
                    if (currentCount >= config.MaxTasksPerDay.Value)
                    {
                        warnings.Add(new PrioritizationWarning
                        {
                            Type = WarningType.CategoryLimitExceeded,
                            Message = $"Category '{category}' has reached its daily limit of {config.MaxTasksPerDay} tasks",
                            TaskId = task.Task.TaskId.ToString()
                        });
                        deferred.Add(task);
                        continue;
                    }
                    categoryCount[category] = currentCount + 1;
                }
            }

            // Skip optional tasks if not included
            if (task.Score.Priority == TaskPriority.Optional && !context.IncludeOptional)
            {
                deferred.Add(task);
                continue;
            }

            selected.Add(task);
        }

        if (deferred.Any())
        {
            warnings.Add(new PrioritizationWarning
            {
                Type = WarningType.LowPriorityTasksSkipped,
                Message = $"{deferred.Count} tasks were deferred due to limits or low priority"
            });
        }

        return (selected, deferred);
    }
}
```

---

## Testing Scenarios

### Complete Test Coverage Requirements

```csharp
// Tests/TestData/PrioritizationTestData.cs
namespace DailyLifeManager.Tests.TestData;

public static class PrioritizationTestData
{
    public static GeneratedTask CreateTask(
        string title,
        TaskPriority priority = TaskPriority.Normal,
        TaskSource source = TaskSource.Manual,
        int? dueInDays = null,
        int? durationMinutes = null,
        string? category = null,
        string? sourceReference = null)
    {
        return new GeneratedTask
        {
            TaskId = Guid.NewGuid(),
            TaskTitle = title,
            Priority = priority,
            Source = source,
            SourceReference = sourceReference,
            DueDate = dueInDays.HasValue
                ? DateOnly.FromDateTime(DateTime.Today.AddDays(dueInDays.Value))
                : null,
            EstimatedDurationMinutes = durationMinutes,
            Category = category,
            AiConfidenceScore = 0.9f
        };
    }

    public static UserPreferences CreatePreferences(
        Dictionary<string, string>? senderPriorities = null,
        Dictionary<string, float>? keywordBoosts = null,
        SchedulingStrategy strategy = SchedulingStrategy.Balanced)
    {
        return new UserPreferences
        {
            PriorityRules = new PriorityRules
            {
                PriorityFactors = new List<string> { "deadline", "importance", "category" },
                DeadlineUrgencyThreshold = 3,
                AutoPrioritizeBlockers = true,
                EmailSenderPriority = senderPriorities ?? new(),
                KeywordPriority = keywordBoosts ?? new()
            },
            WorkingHours = new WorkingHours
            {
                DefaultStart = "09:00",
                DefaultEnd = "17:00",
                PreferredSchedulingStrategy = strategy
            }
        };
    }

    public static CalendarEvent CreateEvent(
        string title,
        DateTime start,
        DateTime end,
        bool isMandatory = true)
    {
        return new CalendarEvent
        {
            Title = title,
            StartTime = start,
            EndTime = end,
            IsMandatory = isMandatory
        };
    }
}
```

---

## Performance Optimization Tips

### 1. Batch Processing for Large Task Sets

```csharp
public async Task<IEnumerable<PriorityScore>> CalculateScoresInBatchAsync(
    IEnumerable<GeneratedTask> tasks,
    PrioritizationContext context,
    CancellationToken cancellationToken)
{
    const int batchSize = 50;
    var results = new ConcurrentBag<PriorityScore>();

    var batches = tasks.Chunk(batchSize);

    await Parallel.ForEachAsync(batches, cancellationToken, async (batch, ct) =>
    {
        foreach (var task in batch)
        {
            var score = await CalculateScoreAsync(task, context, ct);
            results.Add(score);
        }
    });

    return results;
}
```

### 2. Caching Calendar Data

```csharp
public class CachedCalendarService : ICalendarService
{
    private readonly IMemoryCache _cache;
    private readonly ICalendarService _innerService;

    public async Task<IEnumerable<CalendarEvent>> GetEventsAsync(
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"calendar_{start:yyyyMMdd}_{end:yyyyMMdd}";

        if (_cache.TryGetValue<IEnumerable<CalendarEvent>>(cacheKey, out var cached))
        {
            return cached;
        }

        var events = await _innerService.GetEventsAsync(start, end, cancellationToken);

        _cache.Set(cacheKey, events, TimeSpan.FromMinutes(5));

        return events;
    }
}
```

---

## Configuration Examples

### appsettings.json

```json
{
  "Prioritization": {
    "Weights": {
      "AiPriorityWeight": 0.3,
      "CategoryPriorityWeight": 0.2,
      "UserImportanceWeight": 0.5,
      "DeadlineWeight": 0.4,
      "ContextWeight": 0.3
    },
    "Boosts": {
      "HighPrioritySenderBoost": 20,
      "MediumPrioritySenderBoost": 10,
      "KeywordMatchBoost": 15,
      "BlockerTaskBoost": 25,
      "FocusTimeBoost": 10,
      "CategoryMatchBoost": 5
    },
    "Penalties": {
      "CalendarConflictPenalty": 30,
      "WorkloadExceededPenalty": 20,
      "LowEnergyTimePenalty": 15,
      "OutsideWorkingHoursPenalty": 40
    },
    "Thresholds": {
      "UrgentDeadlineDays": 3,
      "MaxTasksPerDay": 10,
      "MinTaskDurationMinutes": 15,
      "MaxTaskDurationMinutes": 240,
      "MinPriorityScore": 25
    }
  }
}
```

### User Preferences JSON Example

```json
{
  "priorityRules": {
    "priorityFactors": ["deadline", "importance", "category"],
    "deadlineUrgencyThreshold": 3,
    "autoPrioritizeBlockers": true,
    "emailSenderPriority": {
      "boss@company.com": "critical",
      "team@company.com": "high",
      "notifications@service.com": "low"
    },
    "domainPriority": {
      "company.com": "high",
      "clients.com": "high",
      "vendors.com": "medium"
    },
    "keywordPriority": {
      "urgent": 20,
      "asap": 15,
      "deadline": 10,
      "meeting": 5,
      "fyi": -5
    },
    "timeBasedPrioritySettings": {
      "morningCategories": ["Deep Work", "Writing", "Analysis"],
      "afternoonCategories": ["Meetings", "Collaboration", "Reviews"],
      "eveningCategories": ["Planning", "Email", "Administrative"]
    }
  },
  "workingHours": {
    "defaultStart": "09:00",
    "defaultEnd": "17:00",
    "customHours": {
      "Monday": { "start": "08:00", "end": "16:00" },
      "Friday": { "start": "09:00", "end": "15:00" }
    },
    "breakPeriods": [
      { "start": "12:00", "end": "13:00" }
    ],
    "preferredSchedulingStrategy": "Balanced",
    "maxHoursPerDay": 8
  },
  "taskCategories": {
    "enabledCategories": ["Work", "Personal", "Health", "Learning"],
    "categoryConfigs": {
      "Work": {
        "displayName": "Work Tasks",
        "color": "#4A90E2",
        "defaultPriority": 3,
        "defaultDurationMinutes": 45,
        "requiresFocus": true,
        "maxTasksPerDay": 6
      },
      "Personal": {
        "displayName": "Personal Tasks",
        "color": "#7ED321",
        "defaultPriority": 2,
        "defaultDurationMinutes": 30,
        "requiresFocus": false,
        "maxTasksPerDay": 4
      }
    },
    "defaultCategory": "General"
  }
}
```

---

## Troubleshooting Guide

### Common Issues and Solutions

1. **Tasks Not Being Prioritized Correctly**
   - Check user preferences are loaded correctly
   - Verify score calculation logs
   - Ensure calendar events are being fetched
   - Review priority weights configuration

2. **Calendar Conflicts Not Detected**
   - Verify calendar service is returning events
   - Check timezone handling
   - Ensure time overlap calculation is correct
   - Review conflict detection logs

3. **Scheduling Strategy Not Applied**
   - Confirm strategy is registered in DI
   - Check strategy factory implementation
   - Verify scheduling context has required data
   - Review strategy selection logs

4. **Performance Issues**
   - Enable batch processing for large task sets
   - Implement caching for calendar data
   - Use async/await properly
   - Profile score calculation methods

5. **Memory Leaks**
   - Dispose of DbContext properly
   - Clear caches periodically
   - Use value types where appropriate
   - Monitor memory usage in production

---

## Migration Guide

### From Existing System

If migrating from an existing prioritization system:

1. **Data Migration**
   ```sql
   -- Example migration for existing priority data
   INSERT INTO priority_configurations (user_id, config_json)
   SELECT
       user_id,
       JSON_BUILD_OBJECT(
           'weights', JSON_BUILD_OBJECT(
               'aiPriorityWeight', 0.3,
               'categoryPriorityWeight', 0.2
           )
       )
   FROM users;
   ```

2. **Preference Migration**
   ```csharp
   public async Task MigrateUserPreferencesAsync()
   {
       var oldPreferences = await _oldService.GetPreferencesAsync();

       var newPreferences = new UserPreferences
       {
           PriorityRules = MapPriorityRules(oldPreferences),
           WorkingHours = MapWorkingHours(oldPreferences),
           TaskCategories = MapCategories(oldPreferences)
       };

       await _preferenceService.SaveAsync(newPreferences);
   }
   ```

---

This implementation guide provides all the detailed technical specifications needed for the C# Pro agent to implement the task prioritization system successfully.