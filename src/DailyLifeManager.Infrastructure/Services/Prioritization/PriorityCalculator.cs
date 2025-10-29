using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization;

/// <summary>
/// Implementation of priority calculator using configurable scoring algorithms.
/// </summary>
public sealed class PriorityCalculator : IPriorityCalculator
{
    private readonly ILogger<PriorityCalculator> _logger;

    public PriorityCalculator(ILogger<PriorityCalculator> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc/>
    public decimal CalculateBaseScore(RawTask task, UserPreferences preferences)
    {
        // Base score starts from category priority (1-5 scale, normalized to 0-100)
        var categoryScore = 50m; // Default medium priority

        if (!string.IsNullOrEmpty(task.Category) &&
            preferences.TaskCategories.CategoryConfigs.TryGetValue(task.Category, out var categoryConfig))
        {
            // Map 1-5 priority to 0-100 scale
            categoryScore = (categoryConfig.DefaultPriority - 1) * 25m;
        }

        _logger.LogDebug("Base score for task '{Title}': {Score}", task.Title, categoryScore);
        return categoryScore;
    }

    /// <inheritdoc/>
    public decimal CalculateUrgencyMultiplier(RawTask task, DateTime? deadline)
    {
        if (!deadline.HasValue)
        {
            return 1.0m; // No urgency boost
        }

        var now = DateTime.Now;
        var daysUntilDue = (deadline.Value - now).TotalDays;

        var multiplier = daysUntilDue switch
        {
            < 0 => 3.0m,        // Overdue - maximum urgency
            <= 1 => 2.0m,       // Due today or tomorrow
            <= 3 => 1.5m,       // Due within 3 days
            <= 7 => 1.2m,       // Due within a week
            _ => 1.0m           // No urgency boost
        };

        _logger.LogDebug(
            "Urgency multiplier for task '{Title}' (due in {Days} days): {Multiplier}",
            task.Title, daysUntilDue, multiplier);

        return multiplier;
    }

    /// <inheritdoc/>
    public decimal CalculateContextMultiplier(
        RawTask task,
        List<CalendarEvent> calendarEvents,
        WorkingHours workingHours)
    {
        // Context multiplier based on time of day and energy levels
        var now = DateTime.Now;
        var currentHour = now.Hour;

        // Morning high-energy time (9-12): 1.2x
        // Afternoon focus time (13-15): 1.1x
        // Late afternoon (15-17): 1.0x
        // Evening low-energy (17+): 0.9x
        // Outside working hours: 0.8x

        var multiplier = currentHour switch
        {
            >= 9 and < 12 => 1.2m,
            >= 12 and < 15 => 1.1m,
            >= 15 and < 17 => 1.0m,
            >= 17 and < 21 => 0.9m,
            _ => 0.8m
        };

        _logger.LogDebug(
            "Context multiplier for task '{Title}' at hour {Hour}: {Multiplier}",
            task.Title, currentHour, multiplier);

        return multiplier;
    }

    /// <inheritdoc/>
    public decimal CalculateBoosts(RawTask task, UserPreferences preferences)
    {
        decimal totalBoost = 0;

        // Sender boost (for email tasks)
        if (task.Source == TaskSource.Email && !string.IsNullOrEmpty(task.EmailSender))
        {
            totalBoost += CalculateSenderBoost(task.EmailSender, preferences);
        }

        // Keyword boost
        totalBoost += CalculateKeywordBoost(task, preferences);

        // Category boost
        if (!string.IsNullOrEmpty(task.Category))
        {
            totalBoost += CalculateCategoryBoost(task.Category, preferences);
        }

        // Blocking task boost
        if (IsBlockingTask(task))
        {
            totalBoost += 15m;
            _logger.LogDebug("Task '{Title}' is blocking other tasks, adding +15 boost", task.Title);
        }

        _logger.LogDebug("Total boost for task '{Title}': {Boost}", task.Title, totalBoost);
        return Math.Min(totalBoost, 50m); // Cap total boosts at 50 points
    }

    /// <inheritdoc/>
    public decimal CalculatePenalties(
        RawTask task,
        List<CalendarEvent> calendarEvents,
        object? context = null)
    {
        decimal totalPenalty = 0;

        // Calendar conflict penalty
        if (task.Deadline.HasValue)
        {
            var conflictPenalty = CalculateConflictPenalty(task, calendarEvents);
            totalPenalty += conflictPenalty;
        }

        // Workload penalty (if context provides workload info)
        // This would be calculated based on current task load

        _logger.LogDebug("Total penalty for task '{Title}': {Penalty}", task.Title, totalPenalty);
        return totalPenalty;
    }

    #region Private Helper Methods

    private decimal CalculateSenderBoost(string emailSender, UserPreferences preferences)
    {
        var email = emailSender.ToLowerInvariant();

        // Check exact sender match
        if (preferences.PriorityRules.EmailSenderPriority.TryGetValue(email, out var priority))
        {
            var boost = priority.ToLowerInvariant() switch
            {
                "critical" => 30m,
                "high" => 20m,
                "medium" => 10m,
                "low" => -10m,
                _ => 0m
            };

            _logger.LogDebug("Sender '{Email}' matched with priority '{Priority}': {Boost}",
                email, priority, boost);
            return boost;
        }

        // Check domain priority
        var domain = ExtractDomain(email);
        if (!string.IsNullOrEmpty(domain) &&
            preferences.PriorityRules.DomainPriority.TryGetValue(domain, out var domainPriority))
        {
            var boost = domainPriority.ToLowerInvariant() switch
            {
                "critical" => 25m,
                "high" => 15m,
                "medium" => 8m,
                "low" => -5m,
                _ => 0m
            };

            _logger.LogDebug("Domain '{Domain}' matched with priority '{Priority}': {Boost}",
                domain, domainPriority, boost);
            return boost;
        }

        return 0m;
    }

    private decimal CalculateKeywordBoost(RawTask task, UserPreferences preferences)
    {
        if (!preferences.PriorityRules.KeywordPriority.Any())
        {
            return 0m;
        }

        var textToSearch = $"{task.Title} {task.Description}".ToLowerInvariant();
        decimal totalBoost = 0;
        var matchCount = 0;

        foreach (var (keyword, boost) in preferences.PriorityRules.KeywordPriority)
        {
            if (textToSearch.Contains(keyword.ToLowerInvariant()))
            {
                totalBoost += boost;
                matchCount++;
                _logger.LogDebug("Keyword '{Keyword}' matched in task '{Title}': +{Boost}",
                    keyword, task.Title, boost);
            }
        }

        // Apply diminishing returns for multiple keyword matches
        if (matchCount > 1)
        {
            totalBoost = totalBoost * (1m + (matchCount - 1) * 0.2m) / matchCount;
        }

        // Cap keyword boost at 30 points
        return Math.Min(totalBoost, 30m);
    }

    private decimal CalculateCategoryBoost(string category, UserPreferences preferences)
    {
        if (preferences.TaskCategories.CategoryConfigs.TryGetValue(category, out var config))
        {
            // High priority categories (4-5) get a small boost
            if (config.DefaultPriority >= 4)
            {
                return 5m;
            }
        }

        return 0m;
    }

    private decimal CalculateConflictPenalty(RawTask task, List<CalendarEvent> calendarEvents)
    {
        if (!task.Deadline.HasValue || !task.EstimatedDuration.HasValue)
        {
            return 0m;
        }

        var taskStart = task.Deadline.Value;
        var taskEnd = taskStart.AddMinutes(task.EstimatedDuration.Value);

        var conflicts = calendarEvents
            .Where(e => IsTimeOverlapping(taskStart, taskEnd, e.StartTime, e.EndTime))
            .ToList();

        if (!conflicts.Any())
        {
            return 0m;
        }

        decimal penalty = 0;
        foreach (var conflict in conflicts)
        {
            var overlapMinutes = CalculateOverlapMinutes(taskStart, taskEnd, conflict.StartTime, conflict.EndTime);
            var overlapPercentage = overlapMinutes / task.EstimatedDuration.Value;

            // More penalty for mandatory calendar events
            var importanceMultiplier = conflict.IsMandatory ? 2.0m : 1.0m;

            penalty += (decimal)overlapPercentage * 20m * importanceMultiplier;

            _logger.LogDebug(
                "Task '{Title}' conflicts with event '{Event}': {Overlap}% overlap, penalty {Penalty}",
                task.Title, conflict.Title, overlapPercentage * 100, penalty);
        }

        // Cap conflict penalty at 50 points
        return Math.Min(penalty, 50m);
    }

    private bool IsBlockingTask(RawTask task)
    {
        // Check if task has keywords indicating it's blocking
        var blockingKeywords = new[] { "blocking", "blocked", "dependency", "prerequisite" };
        var text = $"{task.Title} {task.Description}".ToLowerInvariant();

        return blockingKeywords.Any(keyword => text.Contains(keyword));
    }

    private static string ExtractDomain(string email)
    {
        var atIndex = email.LastIndexOf('@');
        return atIndex >= 0 ? email[(atIndex + 1)..] : string.Empty;
    }

    private static bool IsTimeOverlapping(
        DateTime start1, DateTime end1,
        DateTime start2, DateTime end2)
    {
        return start1 < end2 && start2 < end1;
    }

    private static double CalculateOverlapMinutes(
        DateTime start1, DateTime end1,
        DateTime start2, DateTime end2)
    {
        var overlapStart = start1 > start2 ? start1 : start2;
        var overlapEnd = end1 < end2 ? end1 : end2;

        if (overlapEnd <= overlapStart)
        {
            return 0;
        }

        return (overlapEnd - overlapStart).TotalMinutes;
    }

    #endregion
}
