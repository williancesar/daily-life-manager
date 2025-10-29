using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;

namespace DailyLifeManager.Core.Tests.TestUtilities;

/// <summary>
/// Builder pattern for creating test data objects.
/// Provides fluent API for constructing complex test entities.
/// </summary>
public static class TestDataBuilder
{
    public static RawTaskBuilder CreateRawTask() => new();
    public static UserPreferencesBuilder CreateUserPreferences() => new();
    public static CalendarEventBuilder CreateCalendarEvent() => new();
    public static PrioritizedTaskBuilder CreatePrioritizedTask() => new();
}

/// <summary>
/// Builder for creating RawTask test instances.
/// </summary>
public class RawTaskBuilder
{
    private string _title = "Test Task";
    private string? _description;
    private TaskSource _source = TaskSource.Manual;
    private string? _category;
    private DateTime? _deadline;
    private int? _estimatedDuration;
    private string? _emailSender;
    private List<string> _keywords = new();

    public RawTaskBuilder WithTitle(string title)
    {
        _title = title;
        return this;
    }

    public RawTaskBuilder WithDescription(string description)
    {
        _description = description;
        return this;
    }

    public RawTaskBuilder WithSource(TaskSource source)
    {
        _source = source;
        return this;
    }

    public RawTaskBuilder WithCategory(string category)
    {
        _category = category;
        return this;
    }

    public RawTaskBuilder WithDeadline(DateTime deadline)
    {
        _deadline = deadline;
        return this;
    }

    public RawTaskBuilder WithDeadlineDaysFromNow(int days)
    {
        _deadline = DateTime.Now.AddDays(days);
        return this;
    }

    public RawTaskBuilder WithEstimatedDuration(int minutes)
    {
        _estimatedDuration = minutes;
        return this;
    }

    public RawTaskBuilder WithEmailSender(string sender)
    {
        _emailSender = sender;
        _source = TaskSource.Email;
        return this;
    }

    public RawTaskBuilder WithKeywords(params string[] keywords)
    {
        _keywords = keywords.ToList();
        return this;
    }

    public RawTaskBuilder AsEmailTask(string sender, string subject)
    {
        _source = TaskSource.Email;
        _emailSender = sender;
        _title = subject;
        return this;
    }

    public RawTaskBuilder AsOverdueTask()
    {
        _deadline = DateTime.Now.AddDays(-1);
        return this;
    }

    public RawTaskBuilder AsTodoistTask()
    {
        _source = TaskSource.Todoist;
        return this;
    }

    public RawTask Build()
    {
        return new RawTask
        {
            Title = _title,
            Description = _description,
            Source = _source,
            Category = _category,
            Deadline = _deadline,
            EstimatedDuration = _estimatedDuration,
            EmailSender = _emailSender,
            Keywords = _keywords
        };
    }
}

/// <summary>
/// Builder for creating UserPreferences test instances.
/// </summary>
public class UserPreferencesBuilder
{
    private string _userId = Guid.NewGuid().ToString();
    private WorkingHours _workingHours = CreateDefaultWorkingHours();
    private TaskCategories _taskCategories = CreateDefaultCategories();
    private PriorityRules _priorityRules = CreateDefaultPriorityRules();
    private TaskFilters _taskFilters = CreateDefaultTaskFilters();
    private NotificationPreferences _notificationPreferences = CreateDefaultNotifications();

    public UserPreferencesBuilder WithUserId(string userId)
    {
        _userId = userId;
        return this;
    }

    public UserPreferencesBuilder WithWorkingHours(string start, string end, params string[] daysOfWeek)
    {
        _workingHours = new WorkingHours
        {
            StartTime = start,
            EndTime = end,
            DaysOfWeek = daysOfWeek
        };
        return this;
    }

    public UserPreferencesBuilder WithCategoryConfig(string category, int priority, string color = "#000000")
    {
        _taskCategories.CategoryConfigs[category] = new CategoryConfig
        {
            DefaultPriority = priority,
            Color = color
        };
        return this;
    }

    public UserPreferencesBuilder WithEmailSenderPriority(string email, string priority)
    {
        _priorityRules.EmailSenderPriority[email] = priority;
        return this;
    }

    public UserPreferencesBuilder WithKeywordPriority(string keyword, decimal boost)
    {
        _priorityRules.KeywordPriority[keyword] = boost;
        return this;
    }

    public UserPreferencesBuilder WithMaxTasksPerDay(int maxTasks)
    {
        _taskFilters.MaxTasksPerDay = maxTasks;
        return this;
    }

    public UserPreferences Build()
    {
        return new UserPreferences
        {
            UserId = _userId,
            WorkingHours = _workingHours,
            TaskCategories = _taskCategories,
            PriorityRules = _priorityRules,
            TaskFilters = _taskFilters,
            NotificationPreferences = _notificationPreferences
        };
    }

    private static WorkingHours CreateDefaultWorkingHours()
    {
        return new WorkingHours
        {
            StartTime = "09:00",
            EndTime = "17:00",
            DaysOfWeek = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" }
        };
    }

    private static TaskCategories CreateDefaultCategories()
    {
        return new TaskCategories
        {
            CategoryConfigs = new Dictionary<string, CategoryConfig>
            {
                ["high"] = new CategoryConfig { DefaultPriority = 5, Color = "#FF0000" },
                ["medium"] = new CategoryConfig { DefaultPriority = 3, Color = "#FFA500" },
                ["low"] = new CategoryConfig { DefaultPriority = 1, Color = "#00FF00" }
            }
        };
    }

    private static PriorityRules CreateDefaultPriorityRules()
    {
        return new PriorityRules
        {
            EmailSenderPriority = new Dictionary<string, string>(),
            DomainPriority = new Dictionary<string, string>(),
            KeywordPriority = new Dictionary<string, decimal>
            {
                ["urgent"] = 15m,
                ["critical"] = 20m
            }
        };
    }

    private static TaskFilters CreateDefaultTaskFilters()
    {
        return new TaskFilters
        {
            MaxTasksPerDay = 10,
            IncludeWeekends = false
        };
    }

    private static NotificationPreferences CreateDefaultNotifications()
    {
        return new NotificationPreferences
        {
            EmailNotifications = true,
            DailySummaryEnabled = true,
            DailySummaryTime = "08:00"
        };
    }
}

/// <summary>
/// Builder for creating CalendarEvent test instances.
/// </summary>
public class CalendarEventBuilder
{
    private string _title = "Test Event";
    private DateTime _startTime = DateTime.Now.AddHours(1);
    private DateTime _endTime = DateTime.Now.AddHours(2);
    private bool _isMandatory = false;

    public CalendarEventBuilder WithTitle(string title)
    {
        _title = title;
        return this;
    }

    public CalendarEventBuilder WithTimeRange(DateTime start, DateTime end)
    {
        _startTime = start;
        _endTime = end;
        return this;
    }

    public CalendarEventBuilder WithDuration(DateTime start, int durationMinutes)
    {
        _startTime = start;
        _endTime = start.AddMinutes(durationMinutes);
        return this;
    }

    public CalendarEventBuilder AsMandatory(bool mandatory = true)
    {
        _isMandatory = mandatory;
        return this;
    }

    public CalendarEventBuilder StartingIn(int hours)
    {
        _startTime = DateTime.Now.AddHours(hours);
        _endTime = _startTime.AddHours(1);
        return this;
    }

    public CalendarEvent Build()
    {
        return new CalendarEvent
        {
            Title = _title,
            StartTime = _startTime,
            EndTime = _endTime,
            IsMandatory = _isMandatory
        };
    }
}

/// <summary>
/// Builder for creating PrioritizedTask test instances.
/// </summary>
public class PrioritizedTaskBuilder
{
    private readonly RawTask _rawTask;
    private decimal _finalScore = 50m;
    private PriorityLevel _priorityLevel = PriorityLevel.Medium;
    private ScoringBreakdown _scoringBreakdown;
    private string _explanation = "Test task priority";

    public PrioritizedTaskBuilder()
    {
        _rawTask = TestDataBuilder.CreateRawTask().Build();
        _scoringBreakdown = new ScoringBreakdown
        {
            BaseScore = 50m,
            UrgencyMultiplier = 1.0m,
            ContextMultiplier = 1.0m,
            Explanation = "Test scoring"
        };
    }

    public PrioritizedTaskBuilder FromRawTask(RawTask task)
    {
        return this;
    }

    public PrioritizedTaskBuilder WithFinalScore(decimal score)
    {
        _finalScore = score;
        _priorityLevel = score switch
        {
            >= 80 => PriorityLevel.Critical,
            >= 60 => PriorityLevel.High,
            >= 40 => PriorityLevel.Medium,
            >= 20 => PriorityLevel.Low,
            _ => PriorityLevel.VeryLow
        };
        return this;
    }

    public PrioritizedTaskBuilder WithPriorityLevel(PriorityLevel level)
    {
        _priorityLevel = level;
        return this;
    }

    public PrioritizedTaskBuilder WithExplanation(string explanation)
    {
        _explanation = explanation;
        return this;
    }

    public PrioritizedTask Build()
    {
        return new PrioritizedTask
        {
            Title = _rawTask.Title,
            Description = _rawTask.Description,
            Source = _rawTask.Source,
            Category = _rawTask.Category,
            Deadline = _rawTask.Deadline,
            EstimatedDuration = _rawTask.EstimatedDuration,
            Keywords = _rawTask.Keywords,
            FinalScore = _finalScore,
            PriorityLevel = _priorityLevel,
            ScoringBreakdown = _scoringBreakdown,
            Explanation = _explanation
        };
    }
}
