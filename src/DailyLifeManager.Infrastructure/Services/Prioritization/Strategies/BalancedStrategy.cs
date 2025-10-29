using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization.Strategies;

/// <summary>
/// Balanced scheduling strategy that distributes tasks evenly throughout the day.
/// </summary>
public sealed class BalancedStrategy : SchedulingStrategyBase
{
    public BalancedStrategy(
        ILogger<BalancedStrategy> logger,
        ICalendarConflictDetector conflictDetector)
        : base(logger, conflictDetector)
    {
    }

    /// <inheritdoc/>
    public override string GetStrategyName() => "Balanced";

    /// <inheritdoc/>
    public override List<PrioritizedTask> ApplyStrategy(
        List<PrioritizedTask> tasks,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents)
    {
        Logger.LogInformation("Applying Balanced scheduling strategy to {Count} tasks", tasks.Count);

        var scheduled = new List<PrioritizedTask>();
        var today = DateTime.Today;

        // Get available slots for today
        var availableSlots = ConflictDetector
            .FindAvailableTimeSlotsAsync(today, 15, calendarEvents, workingHours)
            .GetAwaiter()
            .GetResult();

        if (!availableSlots.Any())
        {
            Logger.LogWarning("No available time slots found for balanced scheduling");
            return tasks;
        }

        // Group tasks by priority level
        var tasksByPriority = tasks
            .OrderByDescending(t => t.FinalScore)
            .GroupBy(t => t.PriorityLevel)
            .ToList();

        // Calculate total available time
        var totalAvailableMinutes = availableSlots.Sum(s => s.Duration.TotalMinutes);
        var totalRequiredMinutes = tasks.Sum(t => t.EstimatedDuration ?? 30);

        Logger.LogDebug(
            "Total available: {Available} min, Total required: {Required} min",
            totalAvailableMinutes, totalRequiredMinutes);

        // Distribute tasks across time periods
        var timePeriodsCount = Math.Min(3, availableSlots.Count); // Morning, Afternoon, Evening
        var slotsPerPeriod = DivideIntoTimePeriods(availableSlots, timePeriodsCount);

        var slotIndex = 0;
        foreach (var priorityGroup in tasksByPriority)
        {
            foreach (var task in priorityGroup)
            {
                var duration = task.EstimatedDuration ?? 30;

                // Rotate through time periods for balance
                var periodIndex = slotIndex % timePeriodsCount;
                var periodSlots = slotsPerPeriod[periodIndex];

                var slot = FindSuitableSlotInPeriod(periodSlots, duration);

                if (slot != null)
                {
                    var scheduledTask = CreateScheduledTask(task, slot, duration);
                    scheduled.Add(scheduledTask);

                    // Update the slots in this period
                    slotsPerPeriod[periodIndex] = UpdateAvailableSlots(periodSlots, slot, duration);

                    Logger.LogDebug(
                        "Scheduled task '{Title}' in period {Period} at {Start}",
                        task.Title, periodIndex + 1, slot.Start);
                }
                else
                {
                    Logger.LogWarning(
                        "Could not find suitable slot in period {Period} for task '{Title}'",
                        periodIndex + 1, task.Title);

                    scheduled.Add(task);
                }

                slotIndex++;
            }
        }

        Logger.LogInformation(
            "Balanced strategy scheduled {Scheduled} out of {Total} tasks",
            scheduled.Count(t => t.SchedulingMetadata?.SuggestedTimeSlot != null),
            tasks.Count);

        return scheduled;
    }

    private List<List<TimeSlot>> DivideIntoTimePeriods(List<TimeSlot> slots, int periodCount)
    {
        var periods = new List<List<TimeSlot>>();
        var slotsPerPeriod = Math.Max(1, slots.Count / periodCount);

        for (int i = 0; i < periodCount; i++)
        {
            var periodSlots = slots
                .Skip(i * slotsPerPeriod)
                .Take(slotsPerPeriod)
                .ToList();

            if (periodSlots.Any())
            {
                periods.Add(periodSlots);
            }
        }

        // If we have leftover slots, add them to the last period
        var remainingSlots = slots.Skip(periodCount * slotsPerPeriod).ToList();
        if (remainingSlots.Any() && periods.Any())
        {
            periods[^1].AddRange(remainingSlots);
        }

        return periods;
    }

    private TimeSlot? FindSuitableSlotInPeriod(List<TimeSlot> periodSlots, int requiredDuration)
    {
        return periodSlots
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
            SchedulingStrategy = SchedulingStrategy.Balanced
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
