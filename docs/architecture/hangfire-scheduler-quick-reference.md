# Hangfire Scheduler - Quick Reference Guide

**Project**: Daily Life Manager
**Component**: Scheduler Worker Service
**Purpose**: Automated daily todo generation based on user-specific schedules

---

## TL;DR - Key Decisions

| Aspect | Decision | Why |
|--------|----------|-----|
| **Job Framework** | Hangfire 1.8.14 with Redis storage | Mature, distributed, excellent dashboard |
| **Storage** | Redis (existing infrastructure) | Already available, supports distributed locks |
| **Host** | .NET Worker Service | Continuous background processing |
| **Scheduling** | Per-user recurring jobs | Each user has custom execution time |
| **Resilience** | Polly (retry, circuit breaker, timeout) | Industry-standard resilience patterns |
| **Logging** | Serilog with structured logging | Rich ecosystem, multiple sinks |
| **Metrics** | Prometheus + OpenTelemetry | Vendor-neutral observability |

---

## Quick Start - Essential Packages

```xml
<!-- Core Hangfire -->
<PackageReference Include="Hangfire.Core" Version="1.8.14" />
<PackageReference Include="Hangfire.AspNetCore" Version="1.8.14" />
<PackageReference Include="Hangfire.Redis.StackExchange" Version="1.9.3" />

<!-- Resilience -->
<PackageReference Include="Polly" Version="8.4.2" />
<PackageReference Include="Polly.Extensions" Version="8.4.2" />

<!-- Logging -->
<PackageReference Include="Serilog.Extensions.Hosting" Version="8.0.0" />
<PackageReference Include="Serilog.Sinks.Console" Version="6.0.0" />
<PackageReference Include="Serilog.Sinks.File" Version="6.0.0" />
```

---

## Architecture at a Glance

```
Hangfire Cron Timer
      ↓
Hangfire Server (Redis Storage)
      ↓
DailyTodoJob.ExecuteAsync(userId)
      ↓
Create ExecutionHistory (InProgress)
      ↓
DailyTodoOrchestrator.GenerateDailyTodoListAsync(userId)
      ↓
Update ExecutionHistory (Success/Failed)
```

---

## Core Components

### 1. DailyTodoJob
**File**: `Services/DailyTodoJob.cs`

```csharp
public interface IDailyTodoJob
{
    Task ExecuteAsync(Guid userId, PerformContext context, CancellationToken ct);
}
```

**Responsibilities**:
- Execute daily todo generation for a user
- Track execution in ExecutionHistory
- Handle errors and retries
- Emit metrics

### 2. UserScheduleManager
**File**: `Services/UserScheduleManager.cs`

```csharp
public interface IUserScheduleManager
{
    Task SynchronizeAllSchedulesAsync(CancellationToken ct = default);
    Task UpdateUserScheduleAsync(Guid userId, CancellationToken ct = default);
    Task RemoveUserScheduleAsync(Guid userId);
}
```

**Responsibilities**:
- Create/update recurring jobs per user
- Convert user time preferences to cron expressions
- Handle timezone conversions
- Sync schedules from database

### 3. ExecutionHistoryService
**File**: `Services/ExecutionHistoryService.cs`

```csharp
public interface IExecutionHistoryService
{
    Task<Guid> CreateExecutionRecordAsync(Guid userId, string jobId, CancellationToken ct);
    Task UpdateExecutionSuccessAsync(Guid executionId, DailyTodoResult result, CancellationToken ct);
    Task UpdateExecutionFailureAsync(Guid executionId, string error, CancellationToken ct);
}
```

**Responsibilities**:
- Create ExecutionHistory records before job execution
- Update with success/failure results
- Map DailyTodoResult to database entity

### 4. ScheduleSyncService
**File**: `BackgroundServices/ScheduleSyncService.cs`

**Responsibilities**:
- Background service running every 5 minutes
- Synchronizes user schedules from database
- Handles new users and preference changes

---

## Scheduling Strategy

### How It Works

1. **User Preference Storage**:
   ```json
   {
     "summary": {
       "enabled": true,
       "time": "05:00"  // User's preferred execution time
     }
   }
   ```

2. **Cron Expression Generation**:
   ```csharp
   // "05:00" → "0 5 * * *" (daily at 5:00 AM)
   string cron = $"{minute} {hour} * * *";
   ```

3. **Recurring Job Creation**:
   ```csharp
   RecurringJob.AddOrUpdate<IDailyTodoJob>(
       recurringJobId: $"daily-todo-{userId}",
       methodCall: job => job.ExecuteAsync(userId, null!, CancellationToken.None),
       cronExpression: "0 5 * * *",
       options: new RecurringJobOptions
       {
           TimeZone = TimeZoneInfo.FindSystemTimeZoneById(userTimezone)
       }
   );
   ```

### Schedule Synchronization

- **Initial Sync**: At startup, sync all active users
- **Periodic Sync**: Every 5 minutes (configurable)
- **Real-time Update**: API endpoint can trigger immediate sync (optional)

---

## Configuration - Minimal appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=dailylifemanager;...",
    "Redis": "localhost:6379"
  },

  "Hangfire": {
    "ServerName": "DailyLifeManager.Scheduler",
    "WorkerCount": 5,
    "Queues": ["default", "critical", "low"],
    "DashboardEnabled": true,
    "DashboardPath": "/hangfire",
    "RetryAttempts": 3,
    "Redis": {
      "Database": 1,
      "Prefix": "dailylife:hangfire:"
    }
  },

  "Scheduler": {
    "SyncIntervalMinutes": 5,
    "DefaultExecutionTime": "05:00",
    "JobTimeoutMinutes": 15
  }
}
```

---

## Error Handling Strategy

### Three Layers of Resilience

1. **Hangfire Automatic Retry**:
   - 3 attempts with exponential backoff
   - Handles infrastructure failures

2. **Polly Retry Policy**:
   - 3 retries for transient HTTP errors
   - Exponential backoff: 2s, 4s, 8s

3. **Circuit Breaker**:
   - Opens after 5 consecutive failures
   - Breaks for 30 seconds
   - Prevents cascading failures

### Combined Policy

```csharp
var resiliencePolicy = Policy.WrapAsync(
    timeoutPolicy,       // 15 minute timeout
    circuitBreaker,      // Protect external services
    retryPolicy          // Retry transient failures
);

var result = await resiliencePolicy.ExecuteAsync(async () =>
{
    return await _orchestrator.GenerateDailyTodoListAsync(userId, ct);
});
```

---

## Monitoring Essentials

### Key Metrics to Track

| Metric | Type | Description |
|--------|------|-------------|
| `dailytodo_jobs_executed_total` | Counter | Total jobs executed (by status) |
| `dailytodo_job_duration_seconds` | Histogram | Job execution duration |
| `dailytodo_tasks_created` | Gauge | Tasks created per execution |
| `dailytodo_job_failures_total` | Counter | Total job failures (by error type) |
| `dailytodo_active_jobs` | Gauge | Number of active recurring jobs |

### Critical Alerts

| Alert | Condition | Action |
|-------|-----------|--------|
| Job Failure Rate High | >10% failures in 1 hour | Investigate logs |
| Redis Down | Unreachable for >1 minute | Page on-call |
| Database Down | Unreachable for >1 minute | Page on-call |
| No Workers Running | Worker count = 0 | Restart scheduler |

### Log Events

```csharp
// Job started
_logger.LogInformation(
    "Daily todo job started for user {UserId} (ExecutionId: {ExecutionId})",
    userId, executionId
);

// Job completed
_logger.LogInformation(
    "Daily todo job completed. Created {TaskCount} tasks in {DurationMs}ms",
    taskCount, durationMs
);

// Job failed
_logger.LogError(
    exception,
    "Daily todo job failed for user {UserId} after {RetryCount} retries",
    userId, retryCount
);
```

---

## Scalability Guidance

### Single Instance (Up to 10,000 users)

```json
{
  "Hangfire": {
    "WorkerCount": 5
  }
}
```

### Horizontal Scaling (10,000+ users)

Deploy multiple instances:

```yaml
# Kubernetes deployment
spec:
  replicas: 3  # 3 instances × 5 workers = 15 concurrent jobs
```

**Key Points**:
- Redis ensures distributed lock (no duplicate executions)
- Jobs distributed across all workers
- Automatic failover if instance crashes

### Load Capacity Estimates

| Users | Instances | Workers | Peak Throughput |
|-------|-----------|---------|-----------------|
| 1,000 | 1 | 5 | 5 jobs/min |
| 10,000 | 3 | 15 | 15 jobs/min |
| 100,000 | 10 | 50 | 50 jobs/min |

---

## Security Checklist

- [ ] Redis authentication enabled in production
- [ ] Hangfire dashboard protected with authentication
- [ ] Secrets stored in Key Vault/Secrets Manager (not appsettings.json)
- [ ] TLS enabled for Redis connections
- [ ] Database user has minimal required permissions
- [ ] Scheduler deployed in private network

---

## Implementation Phases

### Phase 1: Foundation (Week 1)
- Install NuGet packages
- Configure Hangfire with Redis
- Implement basic DailyTodoJob
- Enable Hangfire dashboard

### Phase 2: User Scheduling (Week 2)
- Implement UserScheduleManager
- Implement ScheduleSyncService
- Handle per-user cron expressions
- Test with multiple users

### Phase 3: Execution Tracking (Week 3)
- Implement ExecutionHistoryService
- Map DailyTodoResult to ExecutionHistory
- Add Hangfire filters (logging, tracking)

### Phase 4: Resilience (Week 4)
- Configure Polly policies
- Implement circuit breaker
- Test failure scenarios

### Phase 5: Monitoring (Week 5)
- Add structured logging
- Implement Prometheus metrics
- Create Grafana dashboards
- Set up alerting

### Phase 6: Production (Week 6)
- Security hardening
- Performance tuning
- Load testing
- Deployment

---

## Useful Commands

### View Hangfire Dashboard
```
http://localhost:5000/hangfire
```

### Manually Trigger Job (for testing)
```csharp
BackgroundJob.Enqueue<IDailyTodoJob>(job =>
    job.ExecuteAsync(userId, null!, CancellationToken.None)
);
```

### View Execution History (SQL)
```sql
SELECT execution_id, user_id, status, duration_ms, total_tasks_generated
FROM execution_history
WHERE user_id = '...'
ORDER BY execution_timestamp DESC
LIMIT 10;
```

### Check Redis Keys
```bash
redis-cli --scan --pattern "dailylife:hangfire:*"
```

---

## Common Issues & Quick Fixes

**Jobs not executing?**
- Check Hangfire dashboard → Servers tab (workers running?)
- Verify Redis connection
- Check logs for errors

**High failure rate?**
- Check ExecutionHistory.errors_encountered (JSONB)
- Review external service status (Gmail, Calendar, Todoist)
- Check circuit breaker status in logs

**Performance issues?**
- Increase worker count
- Optimize DailyTodoOrchestrator
- Check database query performance

---

## Next Steps

1. Review full architecture document: `/docs/architecture/hangfire-scheduler-architecture.md`
2. Begin Phase 1 implementation
3. Set up development environment with Redis
4. Test with single user before scaling

---

**Questions?** Refer to the full architecture document or contact the backend system architect.
