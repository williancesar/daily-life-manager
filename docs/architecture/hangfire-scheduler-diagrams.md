# Hangfire Scheduler - Architecture Diagrams

**Project**: Daily Life Manager
**Component**: Scheduler Visual Reference

---

## Component Architecture

```mermaid
graph TB
    subgraph "Scheduler Worker Service"
        PS[Program.cs<br/>Host Configuration]
        HHS[HangfireHostedService<br/>Server Lifecycle]
        SSS[ScheduleSyncService<br/>Periodic Sync]

        subgraph "Job Execution"
            DTJ[DailyTodoJob<br/>Job Implementation]
            USM[UserScheduleManager<br/>Schedule Management]
            EHS[ExecutionHistoryService<br/>Tracking]
        end

        subgraph "Hangfire"
            Server[Hangfire Server]
            Dashboard[Dashboard UI]
        end

        subgraph "Resilience"
            Retry[Retry Policy]
            CB[Circuit Breaker]
            Timeout[Timeout Policy]
        end
    end

    subgraph "External Dependencies"
        Redis[(Redis<br/>Job Storage)]
        Postgres[(PostgreSQL<br/>App Data)]
        Orchestrator[DailyTodoOrchestrator<br/>Agent Project]
    end

    PS --> HHS
    PS --> SSS
    HHS --> Server
    Server --> Dashboard
    Server --> DTJ

    SSS --> USM
    USM --> Server
    USM --> Postgres

    DTJ --> EHS
    DTJ --> Retry
    Retry --> CB
    CB --> Timeout
    Timeout --> Orchestrator

    EHS --> Postgres
    Server --> Redis

    style Server fill:#e1f5ff
    style DTJ fill:#fff4e6
    style Redis fill:#ffe6e6
    style Postgres fill:#ffe6e6
    style Orchestrator fill:#e8f5e9
```

---

## Job Execution Flow

```mermaid
sequenceDiagram
    participant Timer as Cron Timer
    participant Server as Hangfire Server
    participant Redis as Redis Storage
    participant Job as DailyTodoJob
    participant History as ExecutionHistoryService
    participant Orchestrator as DailyTodoOrchestrator
    participant DB as PostgreSQL

    Note over Timer,DB: Scheduled execution at user's preferred time

    Timer->>Server: Trigger job (daily-todo-{userId})
    Server->>Redis: Acquire distributed lock
    Redis-->>Server: Lock acquired ✓

    Server->>Job: ExecuteAsync(userId, context, ct)
    activate Job

    Job->>History: CreateExecutionRecordAsync(userId, jobId)
    activate History
    History->>DB: INSERT execution_history<br/>(status=InProgress)
    DB-->>History: executionId
    History-->>Job: executionId
    deactivate History

    Job->>Orchestrator: GenerateDailyTodoListAsync(userId)
    activate Orchestrator
    Note over Orchestrator: Fetch Gmail emails<br/>Fetch Calendar events<br/>Generate tasks

    alt Success Path
        Orchestrator-->>Job: DailyTodoResult<br/>(Success=true, tasks=[...])
        deactivate Orchestrator

        Job->>History: UpdateExecutionSuccessAsync(executionId, result)
        activate History
        History->>DB: UPDATE execution_history<br/>(status=Success, task_count=5)
        DB-->>History: ✓
        deactivate History

        Job-->>Server: Job completed successfully
        deactivate Job

        Server->>Redis: Update job state (succeeded)
        Server->>Redis: Release lock

    else Failure Path
        Orchestrator-->>Job: DailyTodoResult<br/>(Success=false, error=...)
        deactivate Orchestrator

        Job->>History: UpdateExecutionFailureAsync(executionId, error)
        activate History
        History->>DB: UPDATE execution_history<br/>(status=Failed, errors=[...])
        DB-->>History: ✓
        deactivate History

        Job-->>Server: Job failed
        deactivate Job

        Server->>Redis: Update job state (failed)
        Server->>Redis: Release lock

        alt Retry Available
            Note over Server: Wait for exponential backoff
            Server->>Server: Schedule retry attempt
        else Max Retries Exceeded
            Server->>Redis: Move to failed set
            Note over Server: Alert admin
        end
    end
```

---

## Schedule Synchronization Flow

```mermaid
flowchart TD
    Start([ScheduleSyncService<br/>Triggered]) --> CheckEnabled{Schedule Sync<br/>Enabled?}

    CheckEnabled -->|No| End([Skip Sync])
    CheckEnabled -->|Yes| QueryUsers[Query Active Users<br/>from Database]

    QueryUsers --> IterateUsers{For Each<br/>User}

    IterateUsers --> ExtractPrefs[Extract NotificationPreferences<br/>from JSONB]
    ExtractPrefs --> CheckSummary{Summary<br/>Enabled?}

    CheckSummary -->|No| RemoveJob[Remove Recurring Job<br/>if exists]
    CheckSummary -->|Yes| ExtractTime[Extract Time & Timezone<br/>e.g. '05:00' + 'America/New_York']

    ExtractTime --> GenerateCron[Generate Cron Expression<br/>'0 5 * * *']
    GenerateCron --> CreateJob[Create/Update Recurring Job<br/>job ID: daily-todo-{userId}]

    CreateJob --> NextUser[Next User]
    RemoveJob --> NextUser

    NextUser --> IterateUsers

    IterateUsers -->|All Processed| LogComplete[Log Sync Complete]
    LogComplete --> ScheduleNext[Schedule Next Sync<br/>in 5 minutes]
    ScheduleNext --> End

    style Start fill:#e8f5e9
    style End fill:#e8f5e9
    style CreateJob fill:#fff4e6
    style RemoveJob fill:#ffebee
```

---

## Resilience Policy Stack

```mermaid
graph LR
    subgraph "Resilience Policies"
        direction TB
        A[Request] --> B[Timeout Policy<br/>15 minutes]
        B --> C[Circuit Breaker<br/>5 failures → 30s break]
        C --> D[Retry Policy<br/>3 retries, exponential backoff]
        D --> E[Execute Operation]
    end

    E --> F{Result}

    F -->|Success| G[Return Result]
    F -->|Timeout| H[Cancel & Throw<br/>TimeoutException]
    F -->|Transient Error<br/>Retry Available| I[Backoff & Retry]
    F -->|Circuit Open| J[Fast Fail<br/>Service Degraded]
    F -->|Max Retries| K[Throw Exception]

    I --> D
    H --> L[Record Failure]
    J --> L
    K --> L
    G --> M[Record Success]

    style B fill:#e3f2fd
    style C fill:#fff3e0
    style D fill:#f3e5f5
    style G fill:#e8f5e9
    style L fill:#ffebee
```

---

## Error Handling Decision Tree

```mermaid
flowchart TD
    Start[Job Execution] --> Try{Execute}

    Try -->|Exception| CheckType{Exception Type?}

    CheckType -->|HttpRequestException<br/>TaskCanceledException<br/>TimeoutException| Transient[Transient Failure]
    CheckType -->|Other| NonTransient[Non-Transient Failure]

    Transient --> CheckCircuit{Circuit<br/>Breaker State?}

    CheckCircuit -->|Closed| CheckRetries{Retries<br/>Available?}
    CheckCircuit -->|Open| FastFail[Fast Fail<br/>Service Degraded]

    CheckRetries -->|Yes| Backoff[Exponential Backoff<br/>2^attempt seconds]
    CheckRetries -->|No| UpdateFailed[Update ExecutionHistory<br/>Status = Failed]

    Backoff --> WaitRetry[Wait] --> Try

    NonTransient --> UpdateFailed
    FastFail --> UpdateFailed

    UpdateFailed --> LogError[Log Error Details]
    LogError --> CheckAdmin{Error Count<br/>Threshold?}

    CheckAdmin -->|High| AlertAdmin[Send Alert<br/>to Admin]
    CheckAdmin -->|Normal| End

    AlertAdmin --> End([Job Complete])

    Try -->|Success| UpdateSuccess[Update ExecutionHistory<br/>Status = Success]
    UpdateSuccess --> LogSuccess[Log Success Metrics]
    LogSuccess --> End

    style Try fill:#e3f2fd
    style UpdateSuccess fill:#e8f5e9
    style UpdateFailed fill:#ffebee
    style AlertAdmin fill:#fff3e0
```

---

## Data Flow: User Preferences to Job Execution

```mermaid
graph LR
    subgraph "Database"
        UP[(UserPreference<br/>Table)]
        NP[NotificationPreferences<br/>JSONB Column]
        UP --> NP
    end

    subgraph "Preference Structure"
        JSON{"{<br/> 'summary': {<br/>  'enabled': true,<br/>  'time': '05:00'<br/> }<br/>}"}
        NP --> JSON
    end

    subgraph "Schedule Sync"
        Parse[Parse JSONB]
        Extract[Extract:<br/>enabled=true<br/>time='05:00']
        TZ[Apply User Timezone<br/>'America/New_York']
        Cron[Generate Cron<br/>'0 5 * * *']

        JSON --> Parse
        Parse --> Extract
        Extract --> TZ
        TZ --> Cron
    end

    subgraph "Hangfire"
        RJ[Recurring Job<br/>daily-todo-{userId}]
        Schedule[Schedule:<br/>5:00 AM EST daily]

        Cron --> RJ
        RJ --> Schedule
    end

    subgraph "Execution"
        Trigger[Cron Triggers Job]
        Execute[Execute<br/>DailyTodoJob]

        Schedule --> Trigger
        Trigger --> Execute
    end

    style JSON fill:#fff4e6
    style Cron fill:#e8f5e9
    style Execute fill:#e3f2fd
```

---

## Horizontal Scaling Architecture

```mermaid
graph TB
    subgraph "Load Balancer"
        LB[Kubernetes Service<br/>or Load Balancer]
    end

    subgraph "Scheduler Instances"
        S1[Scheduler Pod 1<br/>5 workers]
        S2[Scheduler Pod 2<br/>5 workers]
        S3[Scheduler Pod 3<br/>5 workers]
    end

    subgraph "Shared Storage"
        Redis[(Redis<br/>Job Queue & State)]
        Postgres[(PostgreSQL<br/>User Data & History)]
    end

    subgraph "Distributed Job Processing"
        Lock1[Distributed Lock<br/>User A job]
        Lock2[Distributed Lock<br/>User B job]
        Lock3[Distributed Lock<br/>User C job]
    end

    LB --> S1
    LB --> S2
    LB --> S3

    S1 --> Redis
    S2 --> Redis
    S3 --> Redis

    S1 --> Postgres
    S2 --> Postgres
    S3 --> Postgres

    Redis --> Lock1
    Redis --> Lock2
    Redis --> Lock3

    Lock1 -.-> S1
    Lock2 -.-> S2
    Lock3 -.-> S3

    Note1[No Duplicate Execution<br/>Redis ensures one worker<br/>processes each job]

    style Redis fill:#ffe6e6
    style Postgres fill:#ffe6e6
    style Note1 fill:#fff4e6
```

---

## Monitoring & Observability Stack

```mermaid
graph TB
    subgraph "Scheduler Service"
        Job[DailyTodoJob]
        Metrics[Metrics Emission]
        Logs[Structured Logging]
        Traces[Distributed Tracing]
    end

    subgraph "Collection"
        Prom[Prometheus<br/>Metrics Scraper]
        Serilog[Serilog Sinks<br/>File + Console]
        OTEL[OpenTelemetry<br/>Collector]
    end

    subgraph "Storage"
        PromDB[(Prometheus<br/>Time Series DB)]
        LogFiles[(Log Files)]
        Jaeger[(Jaeger<br/>Trace Storage)]
    end

    subgraph "Visualization"
        Grafana[Grafana Dashboards<br/>Metrics & Graphs]
        Kibana[Kibana/Seq<br/>Log Search]
        JaegerUI[Jaeger UI<br/>Trace Analysis]
    end

    subgraph "Alerting"
        AlertMgr[Prometheus<br/>Alertmanager]
        Slack[Slack Notifications]
        Email[Email Alerts]
        Pager[PagerDuty]
    end

    Job --> Metrics
    Job --> Logs
    Job --> Traces

    Metrics --> Prom
    Logs --> Serilog
    Traces --> OTEL

    Prom --> PromDB
    Serilog --> LogFiles
    OTEL --> Jaeger

    PromDB --> Grafana
    LogFiles --> Kibana
    Jaeger --> JaegerUI

    PromDB --> AlertMgr
    AlertMgr --> Slack
    AlertMgr --> Email
    AlertMgr --> Pager

    style Job fill:#e3f2fd
    style Grafana fill:#e8f5e9
    style AlertMgr fill:#fff3e0
```

---

## Deployment Architecture

```mermaid
graph TB
    subgraph "Development"
        DevLocal[Local Development<br/>Docker Compose]
        DevRedis[Redis Container]
        DevDB[PostgreSQL Container]

        DevLocal --> DevRedis
        DevLocal --> DevDB
    end

    subgraph "Staging"
        StageK8s[Kubernetes Cluster]
        StageScheduler[Scheduler Deployment<br/>replicas: 2]
        StageRedis[Redis StatefulSet]
        StageDB[PostgreSQL StatefulSet]

        StageK8s --> StageScheduler
        StageScheduler --> StageRedis
        StageScheduler --> StageDB
    end

    subgraph "Production"
        ProdK8s[Kubernetes Cluster<br/>Multi-AZ]
        ProdScheduler[Scheduler Deployment<br/>replicas: 5, HPA enabled]
        ProdRedis[Managed Redis<br/>AWS ElastiCache / Azure Cache]
        ProdDB[Managed PostgreSQL<br/>AWS RDS / Azure Database]
        ProdSecrets[Key Vault<br/>Secrets Management]

        ProdK8s --> ProdScheduler
        ProdScheduler --> ProdRedis
        ProdScheduler --> ProdDB
        ProdScheduler --> ProdSecrets
    end

    DevLocal -.Git Push.-> StageK8s
    StageK8s -.Promote.-> ProdK8s

    style DevLocal fill:#e8f5e9
    style StageK8s fill:#fff4e6
    style ProdK8s fill:#e3f2fd
```

---

## State Transitions: Job Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Scheduled: Recurring job created<br/>by UserScheduleManager

    Scheduled --> Enqueued: Cron timer triggers

    Enqueued --> Processing: Worker picks up job<br/>Acquire Redis lock

    Processing --> ExecutionHistory: Create record<br/>status=InProgress

    ExecutionHistory --> Executing: Call DailyTodoOrchestrator

    Executing --> Success: Workflow completes<br/>tasks created
    Executing --> TransientFailure: HTTP error, timeout, etc.
    Executing --> PermanentFailure: Non-retryable error

    TransientFailure --> Retry: Retries available<br/>exponential backoff
    TransientFailure --> Failed: Max retries exceeded

    Retry --> Enqueued: Re-enqueue job

    Success --> UpdateDB: Update ExecutionHistory<br/>status=Success
    Failed --> UpdateDB: Update ExecutionHistory<br/>status=Failed
    PermanentFailure --> UpdateDB: Update ExecutionHistory<br/>status=Failed

    UpdateDB --> ReleaseResources: Release Redis lock<br/>Emit metrics

    ReleaseResources --> [*]: Job complete

    Scheduled --> Scheduled: Wait for next<br/>scheduled time

    note right of Success
        Tasks created in Todoist
        Metrics emitted
        Logs written
    end note

    note right of Failed
        Errors stored in DB
        Alert sent if threshold
        Circuit breaker may open
    end note
```

---

## Redis Key Structure

```mermaid
graph TB
    subgraph "Redis Database 1"
        Root[dailylife:hangfire:]

        subgraph "Server Keys"
            Servers[servers:{serverId}<br/>Server heartbeat]
        end

        subgraph "Queue Keys"
            Queues[queues:default<br/>Job queue]
            QueuesCritical[queues:critical<br/>Priority queue]
        end

        subgraph "Job Keys"
            Jobs[job:{jobId}<br/>Job data]
            JobState[job:{jobId}:state<br/>Job state history]
        end

        subgraph "Recurring Jobs"
            Recurring[recurring-jobs<br/>Hash of all recurring jobs]
            RecurringJob["job data:<br/>{<br/>  jobId: 'daily-todo-{userId}',<br/>  cron: '0 5 * * *',<br/>  timezone: 'America/New_York'<br/>}"]
        end

        subgraph "Sets"
            Succeeded[set:succeeded<br/>Completed jobs]
            Failed[set:failed<br/>Failed jobs]
            Retries[set:retries<br/>Jobs awaiting retry]
        end

        Root --> Servers
        Root --> Queues
        Root --> QueuesCritical
        Root --> Jobs
        Root --> JobState
        Root --> Recurring
        Root --> Succeeded
        Root --> Failed
        Root --> Retries

        Recurring --> RecurringJob
    end

    style Root fill:#e3f2fd
    style Recurring fill:#e8f5e9
    style Failed fill:#ffebee
```

---

## Metrics Dashboard Layout

```mermaid
graph TB
    subgraph "Grafana Dashboard: Daily Life Scheduler"
        subgraph "Row 1: Overview"
            Panel1[Total Jobs Executed<br/>Counter - Last 24h]
            Panel2[Success Rate<br/>Gauge - %]
            Panel3[Active Recurring Jobs<br/>Gauge]
            Panel4[Current Workers<br/>Gauge]
        end

        subgraph "Row 2: Performance"
            Panel5[Job Duration<br/>Histogram - p50, p95, p99]
            Panel6[Jobs per Minute<br/>Line Graph]
            Panel7[Tasks Created<br/>Bar Chart by Priority]
        end

        subgraph "Row 3: Errors"
            Panel8[Failure Rate<br/>Line Graph - %]
            Panel9[Failures by Type<br/>Pie Chart]
            Panel10[Circuit Breaker Status<br/>State Timeline]
        end

        subgraph "Row 4: Infrastructure"
            Panel11[Redis Connection Pool<br/>Gauge]
            Panel12[Database Query Time<br/>Histogram]
            Panel13[Memory Usage<br/>Line Graph]
        end
    end

    style Panel2 fill:#e8f5e9
    style Panel8 fill:#ffebee
    style Panel10 fill:#fff3e0
```

---

## Class Diagram: Core Services

```mermaid
classDiagram
    class IDailyTodoJob {
        <<interface>>
        +ExecuteAsync(userId, context, ct) Task
    }

    class DailyTodoJob {
        -ILogger logger
        -DailyTodoOrchestrator orchestrator
        -IExecutionHistoryService historyService
        -IMetrics metrics
        +ExecuteAsync(userId, context, ct) Task
        -CreateExecutionRecord(userId, jobId) Task~Guid~
        -UpdateSuccess(executionId, result) Task
        -UpdateFailure(executionId, error) Task
    }

    class IUserScheduleManager {
        <<interface>>
        +SynchronizeAllSchedulesAsync(ct) Task
        +UpdateUserScheduleAsync(userId, ct) Task
        +RemoveUserScheduleAsync(userId) Task
    }

    class UserScheduleManager {
        -ILogger logger
        -IRecurringJobManager recurringJobManager
        -IDbContextFactory dbFactory
        +SynchronizeAllSchedulesAsync(ct) Task
        +UpdateUserScheduleAsync(userId, ct) Task
        +RemoveUserScheduleAsync(userId) Task
        -GenerateCronExpression(time, timezone) string
        -ExtractScheduleFromPreferences(jsonDoc) Tuple
    }

    class IExecutionHistoryService {
        <<interface>>
        +CreateExecutionRecordAsync(userId, jobId, ct) Task~Guid~
        +UpdateExecutionSuccessAsync(executionId, result, ct) Task
        +UpdateExecutionFailureAsync(executionId, error, ct) Task
    }

    class ExecutionHistoryService {
        -ILogger logger
        -IDbContextFactory dbFactory
        +CreateExecutionRecordAsync(userId, jobId, ct) Task~Guid~
        +UpdateExecutionSuccessAsync(executionId, result, ct) Task
        +UpdateExecutionFailureAsync(executionId, error, ct) Task
        -MapToExecutionHistory(result) ExecutionHistory
    }

    class ScheduleSyncService {
        -ILogger logger
        -IServiceProvider serviceProvider
        -IOptions~SchedulerOptions~ options
        +ExecuteAsync(ct) Task
        -SyncUserSchedules(ct) Task
    }

    class HangfireHostedService {
        -ILogger logger
        -BackgroundJobServer server
        +StartAsync(ct) Task
        +StopAsync(ct) Task
    }

    IDailyTodoJob <|.. DailyTodoJob
    IUserScheduleManager <|.. UserScheduleManager
    IExecutionHistoryService <|.. ExecutionHistoryService

    DailyTodoJob --> IExecutionHistoryService
    DailyTodoJob --> DailyTodoOrchestrator
    ScheduleSyncService --> IUserScheduleManager
    UserScheduleManager --> IRecurringJobManager
```

---

These diagrams provide comprehensive visual documentation for the Hangfire Scheduler architecture. Use them as reference during implementation and for onboarding new team members.
