using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Preferences;
using DailyLifeManager.Core.Models.Prioritization;
using DailyLifeManager.Infrastructure.Services.Prioritization.Strategies;
using Microsoft.Extensions.Logging;

namespace DailyLifeManager.Infrastructure.Services.Prioritization;

/// <summary>
/// Main service for task prioritization coordinating all prioritization components.
/// </summary>
public sealed class TaskPrioritizationService : ITaskPrioritizationService
{
    private readonly IPriorityCalculator _priorityCalculator;
    private readonly ICalendarConflictDetector _conflictDetector;
    private readonly ILogger<TaskPrioritizationService> _logger;
    private readonly Dictionary<SchedulingStrategy, ISchedulingStrategy> _strategies;

    public TaskPrioritizationService(
        IPriorityCalculator priorityCalculator,
        ICalendarConflictDetector conflictDetector,
        FrontLoadStrategy frontLoadStrategy,
        BalancedStrategy balancedStrategy,
        EnergyBasedStrategy energyBasedStrategy,
        BatchedStrategy batchedStrategy,
        ILogger<TaskPrioritizationService> logger)
    {
        _priorityCalculator = priorityCalculator;
        _conflictDetector = conflictDetector;
        _logger = logger;

        // Register all strategies
        _strategies = new Dictionary<SchedulingStrategy, ISchedulingStrategy>
        {
            [SchedulingStrategy.FrontLoad] = frontLoadStrategy,
            [SchedulingStrategy.Balanced] = balancedStrategy,
            [SchedulingStrategy.EnergyBased] = energyBasedStrategy,
            [SchedulingStrategy.Batched] = batchedStrategy
        };
    }

    /// <inheritdoc/>
    public async Task<List<PrioritizedTask>> PrioritizeTasksAsync(
        List<RawTask> tasks,
        UserPreferences preferences,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Starting prioritization for {TaskCount} tasks with strategy {Strategy}",
            tasks.Count, preferences.WorkingHours.PreferredSchedulingStrategy);

        try
        {
            // Step 1: Calculate priority scores for each task
            var prioritizedTasks = new List<PrioritizedTask>();
            foreach (var task in tasks)
            {
                var scoring = await CalculatePriorityScoreAsync(
                    task, preferences, calendarEvents, cancellationToken);

                var prioritizedTask = MapToPrioritizedTask(task, scoring);
                prioritizedTasks.Add(prioritizedTask);
            }

            _logger.LogDebug("Calculated priority scores for {Count} tasks", prioritizedTasks.Count);

            // Step 2: Detect calendar conflicts
            var conflicts = await _conflictDetector.DetectConflictsAsync(
                prioritizedTasks,
                calendarEvents,
                preferences.WorkingHours,
                cancellationToken);

            // Step 3: Apply penalties for conflicts
            prioritizedTasks = ApplyConflictPenalties(prioritizedTasks, conflicts);

            // Step 4: Sort by final score
            prioritizedTasks = prioritizedTasks
                .OrderByDescending(t => t.FinalScore)
                .ThenBy(t => t.Deadline ?? DateTime.MaxValue)
                .ToList();

            _logger.LogDebug(
                "Sorted tasks - Top task: '{Title}' (score: {Score})",
                prioritizedTasks.FirstOrDefault()?.Title ?? "None",
                prioritizedTasks.FirstOrDefault()?.FinalScore ?? 0);

            // Step 5: Apply scheduling strategy
            var strategy = preferences.WorkingHours.PreferredSchedulingStrategy;
            var scheduledTasks = await ApplySchedulingStrategyAsync(
                prioritizedTasks,
                strategy,
                preferences.WorkingHours,
                calendarEvents,
                cancellationToken);

            _logger.LogInformation(
                "Prioritization complete: {Total} tasks, {Scheduled} scheduled",
                scheduledTasks.Count,
                scheduledTasks.Count(t => t.SchedulingMetadata?.SuggestedTimeSlot != null));

            return scheduledTasks;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during task prioritization");
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<ScoringBreakdown> CalculatePriorityScoreAsync(
        RawTask task,
        UserPreferences preferences,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default)
    {
        // Calculate all score components
        var baseScore = _priorityCalculator.CalculateBaseScore(task, preferences);
        var urgencyMultiplier = _priorityCalculator.CalculateUrgencyMultiplier(task, task.Deadline);
        var contextMultiplier = _priorityCalculator.CalculateContextMultiplier(
            task, calendarEvents, preferences.WorkingHours);
        var boosts = _priorityCalculator.CalculateBoosts(task, preferences);
        var penalties = _priorityCalculator.CalculatePenalties(task, calendarEvents);

        // Calculate final score
        var finalScore = (baseScore * urgencyMultiplier * contextMultiplier) + boosts - penalties;
        finalScore = Math.Max(0, Math.Min(100, finalScore)); // Clamp to 0-100

        // Generate explanation
        var explanation = GenerateScoreExplanation(
            task, baseScore, urgencyMultiplier, contextMultiplier, boosts, penalties, finalScore);

        var scoring = new ScoringBreakdown
        {
            BaseScore = baseScore,
            UrgencyMultiplier = urgencyMultiplier,
            ContextMultiplier = contextMultiplier,
            SenderBoost = 0, // Individual boosts are aggregated in CalculateBoosts
            KeywordBoost = 0,
            CategoryBoost = 0,
            DeadlineBoost = boosts,
            CalendarPenalty = penalties,
            WorkloadPenalty = 0,
            Explanation = explanation
        };

        _logger.LogDebug(
            "Calculated score for '{Title}': {Score} (base: {Base}, urgency: {Urgency}x, context: {Context}x)",
            task.Title, finalScore, baseScore, urgencyMultiplier, contextMultiplier);

        return await Task.FromResult(scoring);
    }

    /// <inheritdoc/>
    public async Task<List<PrioritizedTask>> ApplySchedulingStrategyAsync(
        List<PrioritizedTask> tasks,
        SchedulingStrategy strategy,
        WorkingHours workingHours,
        List<CalendarEvent> calendarEvents,
        CancellationToken cancellationToken = default)
    {
        if (!_strategies.TryGetValue(strategy, out var strategyImpl))
        {
            _logger.LogWarning(
                "Strategy {Strategy} not found, falling back to Balanced",
                strategy);
            strategyImpl = _strategies[SchedulingStrategy.Balanced];
        }

        _logger.LogInformation(
            "Applying {Strategy} scheduling strategy to {Count} tasks",
            strategyImpl.GetStrategyName(), tasks.Count);

        var scheduledTasks = await Task.Run(
            () => strategyImpl.ApplyStrategy(tasks, workingHours, calendarEvents),
            cancellationToken);

        return scheduledTasks;
    }

    #region Private Helper Methods

    private PrioritizedTask MapToPrioritizedTask(RawTask task, ScoringBreakdown scoring)
    {
        var finalScore = (scoring.BaseScore * scoring.UrgencyMultiplier * scoring.ContextMultiplier)
            + scoring.TotalBoost - scoring.TotalPenalty;

        finalScore = Math.Max(0, Math.Min(100, finalScore));

        var priorityLevel = DeterminePriorityLevel(finalScore);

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
            FinalScore = finalScore,
            PriorityLevel = priorityLevel,
            ScoringBreakdown = scoring,
            Explanation = scoring.Explanation
        };
    }

    private PriorityLevel DeterminePriorityLevel(decimal score)
    {
        return score switch
        {
            >= 75 => PriorityLevel.Critical,
            >= 50 => PriorityLevel.High,
            >= 25 => PriorityLevel.Medium,
            _ => PriorityLevel.Low
        };
    }

    private List<PrioritizedTask> ApplyConflictPenalties(
        List<PrioritizedTask> tasks,
        Dictionary<Guid, List<CalendarEvent>> conflicts)
    {
        var updatedTasks = new List<PrioritizedTask>();

        foreach (var task in tasks)
        {
            if (conflicts.TryGetValue(task.Id, out var taskConflicts) && taskConflicts.Any())
            {
                // Apply additional penalty for conflicts
                var conflictPenalty = taskConflicts.Count * 10m; // 10 points per conflict
                var newScore = Math.Max(0, task.FinalScore - conflictPenalty);

                var updatedScoring = new ScoringBreakdown
                {
                    BaseScore = task.ScoringBreakdown.BaseScore,
                    UrgencyMultiplier = task.ScoringBreakdown.UrgencyMultiplier,
                    ContextMultiplier = task.ScoringBreakdown.ContextMultiplier,
                    SenderBoost = task.ScoringBreakdown.SenderBoost,
                    KeywordBoost = task.ScoringBreakdown.KeywordBoost,
                    CategoryBoost = task.ScoringBreakdown.CategoryBoost,
                    DeadlineBoost = task.ScoringBreakdown.DeadlineBoost,
                    CalendarPenalty = task.ScoringBreakdown.CalendarPenalty + conflictPenalty,
                    WorkloadPenalty = task.ScoringBreakdown.WorkloadPenalty,
                    Explanation = $"{task.ScoringBreakdown.Explanation} Calendar conflicts detected: -{conflictPenalty} points."
                };

                updatedTasks.Add(new PrioritizedTask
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
                    FinalScore = newScore,
                    PriorityLevel = DeterminePriorityLevel(newScore),
                    SchedulingMetadata = task.SchedulingMetadata,
                    ScoringBreakdown = updatedScoring,
                    Explanation = updatedScoring.Explanation
                });

                _logger.LogDebug(
                    "Applied conflict penalty to task '{Title}': -{Penalty} points ({Count} conflicts)",
                    task.Title, conflictPenalty, taskConflicts.Count);
            }
            else
            {
                updatedTasks.Add(task);
            }
        }

        return updatedTasks;
    }

    private string GenerateScoreExplanation(
        RawTask task,
        decimal baseScore,
        decimal urgencyMultiplier,
        decimal contextMultiplier,
        decimal boosts,
        decimal penalties,
        decimal finalScore)
    {
        var parts = new List<string>
        {
            $"Base score: {baseScore:F0} points"
        };

        if (urgencyMultiplier > 1.0m)
        {
            parts.Add($"Urgency multiplier: {urgencyMultiplier:F1}x");
        }

        if (contextMultiplier != 1.0m)
        {
            parts.Add($"Context multiplier: {contextMultiplier:F1}x");
        }

        if (boosts > 0)
        {
            parts.Add($"Boosts: +{boosts:F0} points");
        }

        if (penalties > 0)
        {
            parts.Add($"Penalties: -{penalties:F0} points");
        }

        parts.Add($"Final score: {finalScore:F0}/100");

        return string.Join(". ", parts) + ".";
    }

    #endregion
}
