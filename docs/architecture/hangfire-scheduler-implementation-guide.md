# Hangfire Scheduler - Implementation Guide

**Project**: Daily Life Manager
**Target Audience**: C# Pro Agent (Implementation)
**Status**: Ready for Implementation

---

## Overview

This guide provides step-by-step instructions for implementing the Hangfire-based scheduler for the Daily Life Manager project. All architectural decisions, code examples, and configuration have been designed and documented.

---

## Document Index

The complete Hangfire Scheduler architecture consists of four comprehensive documents:

### 1. Main Architecture Document
**File**: `hangfire-scheduler-architecture.md`
**Contents**:
- Complete architecture overview
- Technology stack and rationale
- Component design details
- Job scheduling strategy
- Configuration design
- Error handling and resilience patterns
- Monitoring and observability
- Scalability considerations
- Security considerations
- 6-week implementation roadmap
- Appendices with troubleshooting and deployment checklists

**Use For**: Understanding the complete system architecture, design rationale, and implementation phases

### 2. Quick Reference Guide
**File**: `hangfire-scheduler-quick-reference.md`
**Contents**:
- TL;DR key decisions
- Essential NuGet packages
- Quick start configuration
- Core components summary
- Scheduling strategy overview
- Error handling summary
- Monitoring essentials
- Scalability guidance
- Security checklist
- Common issues and quick fixes

**Use For**: Quick lookups during implementation, team onboarding, operational reference

### 3. Architecture Diagrams
**File**: `hangfire-scheduler-diagrams.md`
**Contents**:
- Component architecture diagram
- Job execution flow sequence diagram
- Schedule synchronization flowchart
- Resilience policy stack
- Error handling decision tree
- Data flow diagrams
- Horizontal scaling architecture
- Monitoring stack diagram
- Deployment architecture
- State transition diagrams
- Redis key structure
- Metrics dashboard layout
- Class diagrams

**Use For**: Visual understanding of system flows, architecture presentations, documentation

### 4. Code Examples & Snippets
**File**: `hangfire-scheduler-code-examples.md`
**Contents**:
- Complete Program.cs setup
- Configuration model implementations
- All core service implementations (DailyTodoJob, UserScheduleManager, ExecutionHistoryService)
- Background service implementations
- Health check implementations
- Dashboard authorization
- Hangfire filters
- Testing examples

**Use For**: Direct code reference during implementation, copy-paste starting points

---

## Implementation Checklist

### Phase 1: Foundation (Week 1)

#### Step 1.1: Add NuGet Packages
```bash
cd src/DailyLifeManager.Scheduler

# Core Hangfire
dotnet add package Hangfire.Core --version 1.8.14
dotnet add package Hangfire.AspNetCore --version 1.8.14
dotnet add package Hangfire.Redis.StackExchange --version 1.9.3

# Redis
dotnet add package StackExchange.Redis --version 2.8.16

# Resilience
dotnet add package Polly --version 8.4.2
dotnet add package Polly.Extensions --version 8.4.2

# Logging
dotnet add package Serilog.Extensions.Hosting --version 8.0.0
dotnet add package Serilog.Sinks.Console --version 6.0.0
dotnet add package Serilog.Sinks.File --version 6.0.0
dotnet add package Serilog.Enrichers.Environment --version 3.0.1
dotnet add package Serilog.Enrichers.Thread --version 4.0.0

# Health Checks
dotnet add package Microsoft.Extensions.Diagnostics.HealthChecks --version 9.0.0
dotnet add package AspNetCore.HealthChecks.NpgSql --version 8.0.0
dotnet add package AspNetCore.HealthChecks.Redis --version 8.0.0
```

**Verification**: Run `dotnet restore` and ensure all packages resolve successfully.

---

#### Step 1.2: Create Project Structure

Create the following folders and files:

```
src/DailyLifeManager.Scheduler/
├── Configuration/
│   ├── HangfireOptions.cs
│   └── SchedulerOptions.cs
├── Services/
│   ├── DailyTodoJob.cs
│   ├── UserScheduleManager.cs
│   ├── ExecutionHistoryService.cs
│   └── HealthCheckService.cs
├── BackgroundServices/
│   ├── HangfireHostedService.cs
│   └── ScheduleSyncService.cs
├── Filters/
│   ├── LoggingFilter.cs
│   └── HangfireDashboardAuthorizationFilter.cs
└── Program.cs
```

**Reference**: Use code from `hangfire-scheduler-code-examples.md` for each file.

---

#### Step 1.3: Configure appsettings.json

Add configuration sections:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=dailylifemanager;Username=dailylifemanager;Password=dev_password_change_in_production",
    "Redis": "localhost:6379"
  },

  "Hangfire": {
    "ServerName": "DailyLifeManager.Scheduler",
    "WorkerCount": 5,
    "Queues": ["default"],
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
    "EnableScheduleSync": true,
    "DefaultExecutionTime": "05:00",
    "MaxConcurrentJobs": 3,
    "JobTimeoutMinutes": 15
  }
}
```

**Reference**: Full configuration in `hangfire-scheduler-architecture.md` Appendix F.

---

#### Step 1.4: Implement Configuration Models

Create `HangfireOptions.cs` and `SchedulerOptions.cs` in the `Configuration/` folder.

**Reference**: Code in `hangfire-scheduler-code-examples.md` section "Configuration Models".

---

#### Step 1.5: Implement Program.cs

Update `Program.cs` with complete Hangfire setup.

**Key Steps**:
1. Configure Serilog
2. Add Redis connection
3. Add DbContextFactory
4. Register Scheduler services
5. Configure Hangfire with Redis storage
6. Add Hangfire server
7. Register hosted services
8. Add health checks

**Reference**: Complete code in `hangfire-scheduler-code-examples.md` section "Program.cs - Complete Setup".

---

#### Step 1.6: Verify Startup

Run the scheduler:

```bash
cd src/DailyLifeManager.Scheduler
dotnet run
```

**Expected Output**:
```
[12:00:00 INF] Starting Hangfire server
[12:00:00 INF] Hangfire server started successfully
[12:00:00 INF] Schedule sync service starting
```

**Verification**:
- No errors in console
- Redis connection established
- Database connection established

---

### Phase 2: Core Services (Week 2)

#### Step 2.1: Implement DailyTodoJob

Create `Services/DailyTodoJob.cs` with:
- `IDailyTodoJob` interface
- `DailyTodoJob` implementation
- Resilience policies (retry, circuit breaker, timeout)
- Execution history tracking

**Reference**: Complete code in `hangfire-scheduler-code-examples.md` section "DailyTodoJob.cs".

**Key Features**:
- `[AutomaticRetry]` attribute for Hangfire-level retries
- Polly policies for orchestrator calls
- Create ExecutionHistory before execution
- Update ExecutionHistory with success/failure

---

#### Step 2.2: Implement ExecutionHistoryService

Create `Services/ExecutionHistoryService.cs` with:
- `IExecutionHistoryService` interface
- `ExecutionHistoryService` implementation
- Methods: CreateExecutionRecordAsync, UpdateExecutionSuccessAsync, UpdateExecutionFailureAsync

**Reference**: Complete code in `hangfire-scheduler-code-examples.md` section "ExecutionHistoryService.cs".

**Key Features**:
- Maps DailyTodoResult to ExecutionHistory entity
- Tracks task counts by priority
- Stores errors in JSONB field

---

#### Step 2.3: Implement UserScheduleManager

Create `Services/UserScheduleManager.cs` with:
- `IUserScheduleManager` interface
- `UserScheduleManager` implementation
- Cron expression generation
- Timezone handling

**Reference**: Complete code in `hangfire-scheduler-code-examples.md` section "UserScheduleManager.cs".

**Key Features**:
- Queries UserPreference.NotificationPreferences JSONB
- Generates cron expressions from time strings
- Creates recurring Hangfire jobs per user
- Handles timezone conversions

---

#### Step 2.4: Implement ScheduleSyncService

Create `BackgroundServices/ScheduleSyncService.cs` with:
- Background service that runs periodically
- Calls UserScheduleManager.SynchronizeAllSchedulesAsync
- Configurable interval

**Reference**: Complete code in `hangfire-scheduler-code-examples.md` section "ScheduleSyncService.cs".

**Key Features**:
- Runs every N minutes (configurable)
- Handles errors gracefully
- Initial sync on startup

---

#### Step 2.5: Testing

Create a test user in the database:

```sql
INSERT INTO user_preferences (user_id, email, notification_preferences, timezone)
VALUES (
    gen_random_uuid(),
    'test@example.com',
    '{"summary": {"enabled": true, "time": "14:00"}}'::jsonb,
    'America/New_York'
);
```

**Verification**:
1. Run scheduler
2. Wait for ScheduleSyncService to run (check logs)
3. Verify recurring job created in Hangfire (check logs or Redis)
4. Manually trigger job for testing:

```bash
# Use Hangfire dashboard or Redis CLI to verify job creation
redis-cli
> KEYS dailylife:hangfire:recurring-jobs
> HGETALL dailylife:hangfire:recurring-jobs
```

---

### Phase 3: Health Checks & Monitoring (Week 3)

#### Step 3.1: Implement SchedulerHealthCheck

Create `Services/SchedulerHealthCheck.cs`.

**Reference**: Code in `hangfire-scheduler-code-examples.md` section "SchedulerHealthCheck.cs".

---

#### Step 3.2: Add Health Check Endpoint

Update `Program.cs` to expose health checks:

```csharp
// After building the host
var app = host.Build();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

await app.RunAsync();
```

Note: For Worker Service, you may need to add minimal API support:

```csharp
builder.Services.AddHealthChecksUI().AddInMemoryStorage();
```

---

#### Step 3.3: Test Health Checks

```bash
curl http://localhost:8080/health
```

**Expected Response**:
```json
{
  "status": "Healthy",
  "results": {
    "scheduler": {
      "status": "Healthy",
      "description": "All scheduler components operational"
    }
  }
}
```

---

### Phase 4: Production Hardening (Week 4-6)

#### Step 4.1: Security Hardening

1. **Enable Redis Authentication**:
   - Update docker-compose.yml
   - Add password to connection string
   - Use environment variables for production

2. **Secure Hangfire Dashboard**:
   - Implement `HangfireDashboardAuthorizationFilter`
   - Require authentication in production

3. **Secret Management**:
   - Move sensitive values to environment variables
   - Use Azure Key Vault or AWS Secrets Manager in production

**Reference**: Security section in `hangfire-scheduler-architecture.md`.

---

#### Step 4.2: Docker Integration

Update `docker-compose.yml` to include scheduler service:

```yaml
services:
  scheduler:
    build:
      context: .
      dockerfile: src/DailyLifeManager.Scheduler/Dockerfile
    container_name: dailylifemanager-scheduler
    environment:
      ConnectionStrings__DefaultConnection: "Host=postgres;Port=5432;Database=dailylifemanager;..."
      ConnectionStrings__Redis: "redis:6379"
      Hangfire__ServerName: "Scheduler-1"
      Hangfire__WorkerCount: 5
    depends_on:
      postgres:
        condition: service_healthy
      redis:
        condition: service_healthy
    networks:
      - dailylifemanager-network
    restart: unless-stopped
```

Create `src/DailyLifeManager.Scheduler/Dockerfile`:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj", "src/DailyLifeManager.Scheduler/"]
COPY ["src/DailyLifeManager.Core/DailyLifeManager.Core.csproj", "src/DailyLifeManager.Core/"]
COPY ["src/DailyLifeManager.Infrastructure/DailyLifeManager.Infrastructure.csproj", "src/DailyLifeManager.Infrastructure/"]
COPY ["src/DailyLifeManager.Agent/DailyLifeManager.Agent.csproj", "src/DailyLifeManager.Agent/"]
COPY ["src/DailyLifeManager.Shared/DailyLifeManager.Shared.csproj", "src/DailyLifeManager.Shared/"]

RUN dotnet restore "src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj"
COPY . .
WORKDIR "/src/src/DailyLifeManager.Scheduler"
RUN dotnet build "DailyLifeManager.Scheduler.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "DailyLifeManager.Scheduler.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "DailyLifeManager.Scheduler.dll"]
```

---

#### Step 4.3: Monitoring Setup

1. **Add Prometheus Metrics**:
   ```bash
   dotnet add package prometheus-net --version 8.2.1
   dotnet add package prometheus-net.AspNetCore --version 8.2.1
   ```

2. **Expose Metrics Endpoint**:
   ```csharp
   app.UseMetricServer(port: 9090);
   ```

3. **Create Grafana Dashboard**:
   - Import dashboard template
   - Configure Prometheus data source
   - Add panels for key metrics

**Reference**: Monitoring section in `hangfire-scheduler-architecture.md`.

---

#### Step 4.4: Load Testing

Create test users:

```sql
DO $$
DECLARE
    i INT;
BEGIN
    FOR i IN 1..1000 LOOP
        INSERT INTO user_preferences (user_id, email, notification_preferences, timezone)
        VALUES (
            gen_random_uuid(),
            'user' || i || '@example.com',
            '{"summary": {"enabled": true, "time": "05:00"}}'::jsonb,
            'America/New_York'
        );
    END LOOP;
END $$;
```

**Verification**:
1. Run scheduler
2. Wait for schedule sync
3. Verify 1000 recurring jobs created
4. Monitor resource usage (CPU, memory, Redis, database)

**Expected Performance**:
- Schedule sync: <30 seconds for 1000 users
- Memory usage: <500 MB
- CPU usage: <50% with 5 workers

---

## Deployment Guide

### Development Environment

```bash
# Start infrastructure
docker-compose up -d postgres redis

# Run scheduler
cd src/DailyLifeManager.Scheduler
dotnet run
```

### Staging/Production Environment

```bash
# Build and deploy with Docker Compose
docker-compose up -d

# Verify services
docker-compose ps
docker-compose logs scheduler
```

### Kubernetes Deployment

Create `k8s/scheduler-deployment.yaml`:

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: dailylife-scheduler
spec:
  replicas: 3
  selector:
    matchLabels:
      app: dailylife-scheduler
  template:
    metadata:
      labels:
        app: dailylife-scheduler
    spec:
      containers:
      - name: scheduler
        image: dailylife/scheduler:latest
        env:
        - name: ConnectionStrings__Redis
          value: "redis-service:6379"
        - name: Hangfire__WorkerCount
          value: "5"
        resources:
          requests:
            memory: "512Mi"
            cpu: "500m"
          limits:
            memory: "1Gi"
            cpu: "1000m"
```

---

## Operational Runbook

### Daily Operations

1. **Check Dashboard**: http://localhost:5000/hangfire
   - Verify jobs are executing
   - Check success/failure rates
   - Review recent executions

2. **Monitor Metrics**:
   - Jobs executed per hour
   - Success rate (should be >95%)
   - Job duration (p95 should be <60s)

3. **Check Health**:
   ```bash
   curl http://localhost:8080/health
   ```

### Incident Response

#### High Failure Rate (>10%)

1. Check logs for common errors
2. Check external service status (Gmail, Calendar, Todoist)
3. Review ExecutionHistory.errors_encountered
4. If external service issue: Wait for recovery (circuit breaker active)
5. If code issue: Deploy hotfix

#### Scheduler Not Running

1. Check container/service status
2. Verify Redis connectivity
3. Verify database connectivity
4. Check logs for startup errors
5. Restart service if needed

#### Jobs Not Executing

1. Check Hangfire dashboard (servers tab)
2. Verify worker count > 0
3. Check recurring jobs list
4. Verify schedule sync is running
5. Manually trigger schedule sync if needed

---

## Success Criteria

### Phase 1 (Foundation)
- [ ] Hangfire server starts successfully
- [ ] Redis connection established
- [ ] Database connection established
- [ ] Dashboard accessible
- [ ] No errors in logs

### Phase 2 (Core Services)
- [ ] DailyTodoJob executes successfully
- [ ] ExecutionHistory records created
- [ ] User schedules synchronized from database
- [ ] Recurring jobs created per user
- [ ] Jobs execute at scheduled times

### Phase 3 (Monitoring)
- [ ] Health checks return Healthy
- [ ] Metrics exposed and collected
- [ ] Structured logs written
- [ ] Alerts configured

### Phase 4 (Production)
- [ ] Security hardening complete
- [ ] Docker deployment working
- [ ] Load testing passed (1000+ users)
- [ ] Documentation complete
- [ ] Runbook created

---

## Next Steps

1. **Review All Documentation**:
   - Main architecture document
   - Quick reference guide
   - Diagrams
   - Code examples

2. **Begin Phase 1 Implementation**:
   - Follow checklist step-by-step
   - Use code examples as reference
   - Test each step before proceeding

3. **Iterate and Improve**:
   - Gather feedback from testing
   - Optimize based on metrics
   - Add features as needed

---

## Support & Questions

- **Architecture Questions**: Refer to `hangfire-scheduler-architecture.md`
- **Quick Lookups**: Refer to `hangfire-scheduler-quick-reference.md`
- **Visual References**: Refer to `hangfire-scheduler-diagrams.md`
- **Code References**: Refer to `hangfire-scheduler-code-examples.md`

---

**Status**: Architecture Complete - Ready for Implementation
**Estimated Implementation Time**: 4-6 weeks following phased approach
**Complexity**: Medium-High (distributed scheduling, resilience patterns, multi-user)

Good luck with the implementation!
