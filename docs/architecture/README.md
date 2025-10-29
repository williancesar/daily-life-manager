# Daily Life Manager - Architecture Documentation

This directory contains comprehensive architecture documentation for the Daily Life Manager project.

---

## Hangfire Scheduler Architecture

The Hangfire Scheduler is a critical component that automates daily todo list generation for users based on their configured schedules.

### Documentation Structure

#### 1. Main Architecture Document
**File**: [hangfire-scheduler-architecture.md](./hangfire-scheduler-architecture.md)

**Complete 50+ page architecture specification covering**:
- Executive summary and key design decisions
- Architecture overview with system context
- Technology stack with rationale (Hangfire, Redis, Polly, Serilog, OpenTelemetry)
- Component design (jobs, managers, services)
- Job scheduling strategy (per-user cron schedules)
- Configuration design (appsettings.json, options models)
- Error handling and resilience (retry, circuit breaker, timeout)
- Monitoring and observability (logging, metrics, tracing, health checks)
- Scalability considerations (horizontal scaling, load estimates)
- Security considerations (Redis auth, dashboard security, secrets management)
- 6-week implementation roadmap
- Comprehensive appendices (deployment checklist, troubleshooting, configuration reference)

**Use When**: Understanding the complete system, making architectural decisions, planning implementation

---

#### 2. Quick Reference Guide
**File**: [hangfire-scheduler-quick-reference.md](./hangfire-scheduler-quick-reference.md)

**Concise reference guide with**:
- TL;DR key decisions table
- Essential NuGet packages
- Quick start configuration snippets
- Core components summary
- Minimal appsettings.json
- Error handling strategy
- Key metrics to track
- Critical alerts
- Scalability guidance
- Security checklist
- Common issues and quick fixes

**Use When**: Quick lookups during implementation, onboarding new team members, operational reference

---

#### 3. Architecture Diagrams
**File**: [hangfire-scheduler-diagrams.md](./hangfire-scheduler-diagrams.md)

**Visual documentation with Mermaid diagrams**:
- Component architecture diagram
- Job execution flow sequence diagram
- Schedule synchronization flowchart
- Resilience policy stack
- Error handling decision tree
- Data flow: User preferences to job execution
- Horizontal scaling architecture
- Monitoring and observability stack
- Deployment architecture (dev, staging, production)
- State transitions: Job lifecycle
- Redis key structure
- Metrics dashboard layout
- Class diagram: Core services

**Use When**: Understanding system flows, architecture presentations, visual learning

---

#### 4. Code Examples & Snippets
**File**: [hangfire-scheduler-code-examples.md](./hangfire-scheduler-code-examples.md)

**Production-ready code implementations**:
- Complete Program.cs setup
- Configuration models (HangfireOptions, SchedulerOptions)
- Core services:
  - DailyTodoJob (job implementation with resilience)
  - UserScheduleManager (schedule management)
  - ExecutionHistoryService (execution tracking)
- Background services:
  - HangfireHostedService (server lifecycle)
  - ScheduleSyncService (periodic sync)
- Health checks (SchedulerHealthCheck)
- Dashboard authorization filter
- Hangfire filters (logging, tracking)
- Testing examples

**Use When**: Implementing specific components, code reference, copy-paste starting points

---

#### 5. Implementation Guide
**File**: [hangfire-scheduler-implementation-guide.md](./hangfire-scheduler-implementation-guide.md)

**Step-by-step implementation instructions**:
- Document index with usage guide
- Phase-by-phase implementation checklist
  - Phase 1: Foundation (NuGet packages, configuration, basic setup)
  - Phase 2: Core Services (jobs, managers, background services)
  - Phase 3: Health Checks & Monitoring
  - Phase 4: Production Hardening (security, Docker, monitoring, load testing)
- Deployment guide (dev, staging, production, Kubernetes)
- Operational runbook (daily operations, incident response)
- Success criteria per phase
- Support and questions reference

**Use When**: Beginning implementation, following structured approach, deployment

---

## Document Flow

```
1. Start Here
   ↓
   hangfire-scheduler-architecture.md
   (Understand the complete architecture)
   ↓
2. Quick Reference
   ↓
   hangfire-scheduler-quick-reference.md
   (Bookmark for quick lookups)
   ↓
3. Visual Learning
   ↓
   hangfire-scheduler-diagrams.md
   (Understand flows and interactions)
   ↓
4. Implementation
   ↓
   hangfire-scheduler-implementation-guide.md
   (Follow step-by-step checklist)
   ↓
5. Coding
   ↓
   hangfire-scheduler-code-examples.md
   (Reference code during implementation)
```

---

## Key Features

### Multi-User Scheduling
- Each user can configure custom execution times via NotificationPreferences
- Default: 5:00 AM daily
- Timezone-aware scheduling
- Dynamic schedule updates when preferences change

### Resilience Patterns
- **Retry Policy**: 3 retries with exponential backoff for transient failures
- **Circuit Breaker**: Opens after 5 failures, breaks for 30 seconds
- **Timeout Policy**: 15-minute execution timeout
- **Hangfire Automatic Retry**: 3 attempts for infrastructure failures

### Distributed Architecture
- Redis-backed job storage for distributed processing
- Horizontal scaling support (multiple scheduler instances)
- Distributed locks prevent duplicate execution
- Automatic failover

### Comprehensive Monitoring
- Structured logging with Serilog
- Prometheus metrics (counters, histograms, gauges)
- Distributed tracing with OpenTelemetry
- Health checks (Redis, PostgreSQL, Hangfire server)
- Alerting for critical failures

### Execution Tracking
- Complete execution history in database
- Success/failure tracking
- Task counts by priority
- Error details in JSONB
- Performance metrics (duration, token usage)

---

## Technology Stack

| Technology | Purpose | Version |
|------------|---------|---------|
| **Hangfire** | Job scheduling and background processing | 1.8.14 |
| **Hangfire.Redis.StackExchange** | Distributed job storage | 1.9.3 |
| **Redis** | Job storage and distributed locks | 7-alpine |
| **Polly** | Resilience patterns | 8.4.2 |
| **Serilog** | Structured logging | 8.0.0 |
| **OpenTelemetry** | Distributed tracing | 1.9.0 |
| **Prometheus** | Metrics collection | 8.2.1 |
| **PostgreSQL** | Application data and execution history | 16 (pgvector) |

---

## Architecture Highlights

### Job Execution Flow
```
Cron Timer → Hangfire Server → DailyTodoJob
    ↓
Create ExecutionHistory (InProgress)
    ↓
DailyTodoOrchestrator.GenerateDailyTodoListAsync
    ↓
Update ExecutionHistory (Success/Failed)
```

### Schedule Synchronization
```
ScheduleSyncService (every 5 minutes)
    ↓
Query UserPreferences from Database
    ↓
Extract NotificationPreferences.summary.time
    ↓
Generate Cron Expression (e.g., "0 5 * * *")
    ↓
Create/Update Recurring Hangfire Job
```

### Resilience Stack
```
Timeout Policy (15 min)
    ↓
Circuit Breaker (5 failures → 30s break)
    ↓
Retry Policy (3 retries, exponential backoff)
    ↓
Execute Operation
```

---

## Scalability

### Single Instance
- **Users**: Up to 10,000
- **Workers**: 5
- **Peak Throughput**: 5 jobs/min

### Horizontal Scaling
- **Users**: 100,000+
- **Instances**: 10
- **Workers**: 50 (10 instances × 5 workers)
- **Peak Throughput**: 50 jobs/min

### Load Estimates
- Average job duration: 30 seconds
- With 50 workers: Can process 100 jobs/min
- Daily capacity: 144,000 jobs (100/min × 60 min × 24 hours)

---

## Security

- Redis authentication in production
- Hangfire dashboard protected with authentication
- Secrets managed via Azure Key Vault / AWS Secrets Manager
- TLS for all network communication
- Least privilege database permissions
- Private network deployment

---

## Monitoring & Alerts

### Key Metrics
- `dailytodo_jobs_executed_total` (counter)
- `dailytodo_job_duration_seconds` (histogram)
- `dailytodo_tasks_created` (gauge)
- `dailytodo_job_failures_total` (counter)

### Critical Alerts
- Job Failure Rate >25% → Page on-call
- Redis Connection Lost >1 min → Page on-call
- Database Connection Lost >1 min → Page on-call
- No Workers Running → Page on-call

---

## Implementation Timeline

| Phase | Duration | Deliverables |
|-------|----------|--------------|
| **Phase 1**: Foundation | Week 1 | Hangfire setup, basic job, dashboard |
| **Phase 2**: User Scheduling | Week 2 | Per-user schedules, schedule sync |
| **Phase 3**: Execution Tracking | Week 3 | ExecutionHistory integration, filters |
| **Phase 4**: Resilience | Week 4 | Polly policies, error handling |
| **Phase 5**: Monitoring | Week 5 | Logging, metrics, health checks |
| **Phase 6**: Production | Week 6 | Security, deployment, load testing |

**Total**: 6 weeks

---

## Quick Links

- [Main Architecture](./hangfire-scheduler-architecture.md) - Complete architecture specification
- [Quick Reference](./hangfire-scheduler-quick-reference.md) - Quick lookup guide
- [Diagrams](./hangfire-scheduler-diagrams.md) - Visual documentation
- [Code Examples](./hangfire-scheduler-code-examples.md) - Implementation code
- [Implementation Guide](./hangfire-scheduler-implementation-guide.md) - Step-by-step instructions

---

## Getting Started

1. **Read**: [Main Architecture Document](./hangfire-scheduler-architecture.md)
2. **Review**: [Architecture Diagrams](./hangfire-scheduler-diagrams.md)
3. **Implement**: Follow [Implementation Guide](./hangfire-scheduler-implementation-guide.md)
4. **Reference**: Use [Code Examples](./hangfire-scheduler-code-examples.md) during coding
5. **Operate**: Bookmark [Quick Reference](./hangfire-scheduler-quick-reference.md)

---

## Status

- **Architecture**: Complete
- **Documentation**: Complete
- **Implementation**: Ready to begin
- **Code Examples**: Production-ready

---

## Support

For questions or clarifications:
- Refer to the appropriate documentation based on your need
- Check the Quick Reference for common questions
- Review diagrams for visual understanding
- Use code examples as implementation templates

---

**Last Updated**: 2025-10-20
**Version**: 1.0
**Author**: Backend System Architect
