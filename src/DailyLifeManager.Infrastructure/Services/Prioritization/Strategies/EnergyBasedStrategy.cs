using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization.Strategies;

/// <summary>
/// Energy-based scheduling strategy that matches tasks to user's energy levels throughout the day.
/// </summary>
public sealed class EnergyBasedStrategy : SchedulingStrategyBase
{
    public EnergyBasedStrategy(
        ILogger<EnergyBasedStrategy> logger,
        ICalendarConflictDetector conflictDetector)
        : base(logger, conflictDetector)
    {
    }

    /// <inheritdoc/>
    public override string GetStrategyName() => "EnergyBased";

    /// <inheritdoc/>
    public override List<PrioritizedTask> ApplyStrategy(
        List<PrioritizedTask> tasks,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents)
    {
        Logger.LogInformation("Applying Energy-Based scheduling strategy to {Count} tasks", tasks.Count);

        var scheduled = new List<PrioritizedTask>();
        var today = DateTime.Today;

        // Get available slots for today
        var availableSlots = ConflictDetector
            .FindAvailableTimeSlotsAsync(today, 15, calendarEvents, workingHours)
            .GetAwaiter()
            .GetResult();

        // Categorize slots by energy level (based on time of day)
        var highEnergySlots = GetHighEnergySlots(availableSlots);
        var mediumEnergySlots = GetMediumEnergySlots(availableSlots);
        var lowEnergySlots = GetLowEnergySlots(availableSlots);

        // Categorize tasks by complexity/energy requirement
        var highEnergyTasks = tasks
            .Where(t => RequiresHighEnergy(t, workingHours))
            .OrderByDescending(t => t.FinalScore)
            .ToList();

        var lowEnergyTasks = tasks
            .Where(t => !RequiresHighEnergy(t, workingHours))
            .OrderByDescending(t => t.FinalScore)
            .ToList();

        Logger.LogDebug(
            "Categorized tasks: {HighEnergy} high-energy, {LowEnergy} low-energy",
            highEnergyTasks.Count, lowEnergyTasks.Count);

        // Schedule high-energy tasks during peak hours
        foreach (var task in highEnergyTasks)
        {
            var duration = task.EstimatedDuration ?? 30;
            var slot = FindSuitableSlot(highEnergySlots, duration);

            if (slot != null)
            {
                var scheduledTask = CreateScheduledTask(task, slot, duration, "High-energy peak time");
                scheduled.Add(scheduledTask);
                highEnergySlots = UpdateAvailableSlots(highEnergySlots, slot, duration);

                Logger.LogDebug(
                    "Scheduled high-energy task '{Title}' during peak hours at {Start}",
                    task.Title, slot.Start);
            }
            else
            {
                // Fallback to medium energy slots
                slot = FindSuitableSlot(mediumEnergySlots, duration);
                if (slot != null)
                {
                    var scheduledTask = CreateScheduledTask(task, slot, duration, "Medium-energy time (fallback)");
                    scheduled.Add(scheduledTask);
                    mediumEnergySlots = UpdateAvailableSlots(mediumEnergySlots, slot, duration);
                }
                else
                {
                    Logger.LogWarning("Could not find suitable slot for high-energy task '{Title}'", task.Title);
                    scheduled.Add(task);
                }
            }
        }

        // Schedule low-energy tasks in remaining slots
        var remainingSlots = highEnergySlots
            .Concat(mediumEnergySlots)
            .Concat(lowEnergySlots)
            .OrderBy(s => s.Start)
            .ToList();

        foreach (var task in lowEnergyTasks)
        {
            var duration = task.EstimatedDuration ?? 30;
            var slot = FindSuitableSlot(remainingSlots, duration);

            if (slot != null)
            {
                var scheduledTask = CreateScheduledTask(task, slot, duration, "Suitable for current energy level");
                scheduled.Add(scheduledTask);
                remainingSlots = UpdateAvailableSlots(remainingSlots, slot, duration);

                Logger.LogDebug(
                    "Scheduled low-energy task '{Title}' at {Start}",
                    task.Title, slot.Start);
            }
            else
            {
                Logger.LogWarning("Could not find suitable slot for task '{Title}'", task.Title);
                scheduled.Add(task);
            }
        }

        Logger.LogInformation(
            "Energy-based strategy scheduled {Scheduled} out of {Total} tasks",
            scheduled.Count(t => t.SchedulingMetadata?.SuggestedTimeSlot != null),
            tasks.Count);

        return scheduled;
    }

    private bool RequiresHighEnergy(PrioritizedTask task, WorkingHours workingHours)
    {
        // High priority tasks require high energy
        if (task.PriorityLevel >= PriorityLevel.High)
        {
            return true;
        }

        // Tasks marked as requiring focus need high energy
        if (task.SchedulingMetadata?.RequiresFocusTime == true)
        {
            return true;
        }

        // Check if category is configured to require focus
        // This could be extended based on TimeBasedPriority settings
        return false;
    }

    private List<TimeSlot> GetHighEnergySlots(List<TimeSlot> slots)
    {
        // Morning hours (9 AM - 12 PM) are typically high-energy
        return slots
            .Where(s => s.Start.Hour >= 9 && s.Start.Hour < 12)
            .ToList();
    }

    private List<TimeSlot> GetMediumEnergySlots(List<TimeSlot> slots)
    {
        // Early afternoon (1 PM - 3 PM) is medium-energy
        return slots
            .Where(s => s.Start.Hour >= 13 && s.Start.Hour < 15)
            .ToList();
    }

    private List<TimeSlot> GetLowEnergySlots(List<TimeSlot> slots)
    {
        // Late afternoon/evening (3 PM onwards) is low-energy
        return slots
            .Where(s => s.Start.Hour >= 15)
            .ToList();
    }

    private TimeSlot? FindSuitableSlot(List<TimeSlot> slots, int requiredDuration)
    {
        return slots
            .Where(slot => slot.Duration.TotalMinutes >= requiredDuration)
            .OrderBy(slot => slot.Start)
            .FirstOrDefault();
    }

    private PrioritizedTask CreateScheduledTask(
        PrioritizedTask task,
        TimeSlot slot,
        int duration,
        string reason)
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
            SchedulingStrategy = SchedulingStrategy.EnergyBased
        };

        var explanation = $"{task.Explanation} Scheduled during {reason}.";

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
            Explanation = explanation
        };
    }
}
