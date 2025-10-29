using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization.Strategies;

/// <summary>
/// Front-load scheduling strategy that places high-priority tasks early in the day.
/// </summary>
public sealed class FrontLoadStrategy : SchedulingStrategyBase
{
    public FrontLoadStrategy(
        ILogger<FrontLoadStrategy> logger,
        ICalendarConflictDetector conflictDetector)
        : base(logger, conflictDetector)
    {
    }

    /// <inheritdoc/>
    public override string GetStrategyName() => "FrontLoad";

    /// <inheritdoc/>
    public override List<PrioritizedTask> ApplyStrategy(
        List<PrioritizedTask> tasks,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents)
    {
        Logger.LogInformation("Applying FrontLoad scheduling strategy to {Count} tasks", tasks.Count);

        var scheduled = new List<PrioritizedTask>();
        var today = DateTime.Today;

        // Get available slots for today
        var availableSlots = ConflictDetector
            .FindAvailableTimeSlotsAsync(today, 15, calendarEvents, workingHours)
            .GetAwaiter()
            .GetResult();

        // Sort tasks by priority (highest first)
        var sortedTasks = tasks
            .OrderByDescending(t => t.FinalScore)
            .ThenBy(t => t.Deadline ?? DateTime.MaxValue)
            .ToList();

        foreach (var task in sortedTasks)
        {
            var duration = task.EstimatedDuration ?? 30;

            // Find earliest available slot
            var slot = FindEarliestSuitableSlot(availableSlots, duration);

            if (slot != null)
            {
                // Create updated task with scheduling metadata
                var scheduledTask = CreateScheduledTask(task, slot, duration);
                scheduled.Add(scheduledTask);

                // Update available slots
                availableSlots = UpdateAvailableSlots(availableSlots, slot, duration);

                Logger.LogDebug(
                    "Scheduled task '{Title}' at {Start} (priority: {Priority})",
                    task.Title, slot.Start, task.PriorityLevel);
            }
            else
            {
                Logger.LogWarning(
                    "Could not find suitable slot for task '{Title}' requiring {Duration} minutes",
                    task.Title, duration);

                // Add task without scheduling metadata
                scheduled.Add(task);
            }
        }

        Logger.LogInformation(
            "FrontLoad strategy scheduled {Scheduled} out of {Total} tasks",
            scheduled.Count(t => t.SchedulingMetadata?.SuggestedTimeSlot != null),
            tasks.Count);

        return scheduled;
    }

    private TimeSlot? FindEarliestSuitableSlot(List<TimeSlot> availableSlots, int requiredDuration)
    {
        return availableSlots
            .Where(slot => slot.Duration.TotalMinutes >= requiredDuration)
            .OrderBy(slot => slot.Start)
            .FirstOrDefault();
    }

    private PrioritizedTask CreateScheduledTask(PrioritizedTask task, TimeSlot slot, int duration)
    {
        var schedulingMetadata = new SchedulingMetadata
        {
            SuggestedTimeSlot = new TimeSlot
            {
                Start = slot.Start,
                End = slot.Start.AddMinutes(duration),
                IsAvailable = true,
                ConflictingEvents = new List<string>()
            },
            EstimatedDuration = duration,
            RequiresFocusTime = task.SchedulingMetadata?.RequiresFocusTime ?? false,
            BlockingTask = task.SchedulingMetadata?.BlockingTask ?? false,
            DependsOn = task.SchedulingMetadata?.DependsOn ?? new List<Guid>(),
            ConflictsWith = task.SchedulingMetadata?.ConflictsWith ?? new List<Guid>(),
            SchedulingStrategy = SchedulingStrategy.FrontLoad
        };

        return new PrioritizedTask
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            Source = task.Source,
            SourceId = task.SourceId,
            Deadline = task.Deadline,
            EstimatedDuration = task.EstimatedDuration,
            Category = task.Category,
            Keywords = task.Keywords,
            EmailSender = task.EmailSender,
            EmailSubject = task.EmailSubject,
            FinalScore = task.FinalScore,
            PriorityLevel = task.PriorityLevel,
            SchedulingMetadata = schedulingMetadata,
            ScoringBreakdown = task.ScoringBreakdown,
            Explanation = task.Explanation
        };
    }
}
