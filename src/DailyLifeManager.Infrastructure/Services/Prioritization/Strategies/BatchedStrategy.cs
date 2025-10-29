using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization.Strategies;

/// <summary>
/// Batched scheduling strategy that groups similar tasks together to reduce context switching.
/// </summary>
public sealed class BatchedStrategy : SchedulingStrategyBase
{
    public BatchedStrategy(
        ILogger<BatchedStrategy> logger,
        ICalendarConflictDetector conflictDetector)
        : base(logger, conflictDetector)
    {
    }

    /// <inheritdoc/>
    public override string GetStrategyName() => "Batched";

    /// <inheritdoc/>
    public override List<PrioritizedTask> ApplyStrategy(
        List<PrioritizedTask> tasks,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents)
    {
        Logger.LogInformation("Applying Batched scheduling strategy to {Count} tasks", tasks.Count);

        var scheduled = new List<PrioritizedTask>();
        var today = DateTime.Today;

        // Get available slots for today
        var availableSlots = ConflictDetector
            .FindAvailableTimeSlotsAsync(today, 15, calendarEvents, workingHours)
            .GetAwaiter()
            .GetResult();

        if (!availableSlots.Any())
        {
            Logger.LogWarning("No available time slots found for batched scheduling");
            return tasks;
        }

        // Group tasks by category and source for batching
        var taskBatches = GroupTasksForBatching(tasks);

        Logger.LogDebug("Created {Count} batches for scheduling", taskBatches.Count);

        // Schedule each batch sequentially
        foreach (var batch in taskBatches)
        {
            Logger.LogDebug(
                "Scheduling batch: {Category} ({Count} tasks)",
                batch.Key, batch.Value.Count);

            foreach (var task in batch.Value)
            {
                var duration = task.EstimatedDuration ?? 30;
                var slot = FindSuitableSlot(availableSlots, duration);

                if (slot != null)
                {
                    var scheduledTask = CreateScheduledTask(
                        task, slot, duration,
                        $"Batched with {batch.Value.Count} similar tasks");

                    scheduled.Add(scheduledTask);
                    availableSlots = UpdateAvailableSlots(availableSlots, slot, duration);

                    Logger.LogDebug(
                        "Scheduled task '{Title}' in batch '{Batch}' at {Start}",
                        task.Title, batch.Key, slot.Start);
                }
                else
                {
                    Logger.LogWarning(
                        "Could not find suitable slot for task '{Title}' in batch '{Batch}'",
                        task.Title, batch.Key);

                    scheduled.Add(task);
                }
            }
        }

        Logger.LogInformation(
            "Batched strategy scheduled {Scheduled} out of {Total} tasks across {Batches} batches",
            scheduled.Count(t => t.SchedulingMetadata?.SuggestedTimeSlot != null),
            tasks.Count,
            taskBatches.Count);

        return scheduled;
    }

    private Dictionary<string, List<PrioritizedTask>> GroupTasksForBatching(List<PrioritizedTask> tasks)
    {
        var batches = new Dictionary<string, List<PrioritizedTask>>();

        // First, group by category
        var categoryGroups = tasks
            .GroupBy(t => t.Category ?? "General")
            .OrderByDescending(g => g.Sum(t => t.FinalScore))
            .ToList();

        foreach (var categoryGroup in categoryGroups)
        {
            var category = categoryGroup.Key;

            // Within each category, further group by source
            var sourceGroups = categoryGroup
                .GroupBy(t => t.Source)
                .OrderByDescending(g => g.Sum(t => t.FinalScore))
                .ToList();

            foreach (var sourceGroup in sourceGroups)
            {
                var batchKey = $"{category}_{sourceGroup.Key}";
                var batchTasks = sourceGroup
                    .OrderByDescending(t => t.FinalScore)
                    .ThenBy(t => t.Deadline ?? DateTime.MaxValue)
                    .ToList();

                batches[batchKey] = batchTasks;

                Logger.LogDebug(
                    "Created batch '{Key}' with {Count} tasks (avg score: {AvgScore:F2})",
                    batchKey, batchTasks.Count, batchTasks.Average(t => t.FinalScore));
            }
        }

        return batches;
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
        string batchInfo)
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
            SchedulingStrategy = SchedulingStrategy.Batched
        };

        var explanation = $"{task.Explanation} {batchInfo}.";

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
