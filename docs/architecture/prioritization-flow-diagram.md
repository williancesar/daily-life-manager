# Task Prioritization System - Visual Architecture

## System Overview

```mermaid
graph TB
    subgraph "Input Layer"
        A[Claude Agent] -->|Generated Tasks| B[Task Prioritization Service]
        C[User Preferences] --> B
        D[Calendar Service] -->|Events| B
        E[Task History] -->|Patterns| B
    end

    subgraph "Prioritization Core"
        B --> F[Priority Calculator]
        F --> G[Base Score Calculation]
        F --> H[Urgency Multiplier]
        F --> I[Context Multiplier]
        F --> J[Boosts & Penalties]

        G --> K[Final Score]
        H --> K
        I --> K
        J --> K
    end

    subgraph "Scheduling Layer"
        K --> L[Conflict Detector]
        L --> M[Strategy Selector]

        M --> N[FrontLoad Strategy]
        M --> O[Balanced Strategy]
        M --> P[Energy-Based Strategy]
        M --> Q[Batched Strategy]
    end

    subgraph "Output Layer"
        N --> R[Scheduled Tasks]
        O --> R
        P --> R
        Q --> R

        R --> S[Todoist Integration]
        R --> T[Statistics & Monitoring]
    end
```

## Priority Scoring Flow

```mermaid
flowchart LR
    A[Generated Task] --> B{Has Deadline?}
    B -->|Yes| C[Calculate Urgency]
    B -->|No| D[Base Urgency = 1.0]

    C --> E[Apply Multiplier]
    D --> E

    E --> F{Email Task?}
    F -->|Yes| G[Check Sender Priority]
    F -->|No| H[No Sender Boost]

    G --> I[Apply Sender Boost]
    H --> I

    I --> J{Has Keywords?}
    J -->|Yes| K[Calculate Keyword Boost]
    J -->|No| L[No Keyword Boost]

    K --> M[Apply Category Priority]
    L --> M

    M --> N{Calendar Conflict?}
    N -->|Yes| O[Apply Conflict Penalty]
    N -->|No| P[No Penalty]

    O --> Q[Calculate Final Score]
    P --> Q

    Q --> R[Determine Priority Level]
    R --> S[Output: Prioritized Task]
```

## Scheduling Strategy Selection

```mermaid
stateDiagram-v2
    [*] --> LoadPreferences
    LoadPreferences --> CheckStrategy

    CheckStrategy --> FrontLoad: strategy = "FrontLoad"
    CheckStrategy --> Balanced: strategy = "Balanced"
    CheckStrategy --> EnergyBased: strategy = "EnergyBased"
    CheckStrategy --> Batched: strategy = "Batched"

    FrontLoad --> ScheduleHighPriorityFirst
    ScheduleHighPriorityFirst --> FindEarliestSlot

    Balanced --> DistributeTasks
    DistributeTasks --> BalanceByTimeOfDay

    EnergyBased --> CategorizeByEnergy
    CategorizeByEnergy --> MatchToEnergyLevels

    Batched --> GroupSimilarTasks
    GroupSimilarTasks --> ScheduleInBatches

    FindEarliestSlot --> AssignTimeSlot
    BalanceByTimeOfDay --> AssignTimeSlot
    MatchToEnergyLevels --> AssignTimeSlot
    ScheduleInBatches --> AssignTimeSlot

    AssignTimeSlot --> [*]
```

## Calendar Conflict Detection

```mermaid
sequenceDiagram
    participant T as Task
    participant CD as ConflictDetector
    participant CS as CalendarService
    participant TS as TimeSlotFinder

    T->>CD: Check for conflicts
    CD->>CS: Get calendar events
    CS-->>CD: Return events

    CD->>CD: Calculate overlaps

    alt Has Conflicts
        CD->>TS: Find alternative slots
        TS->>CS: Get available times
        CS-->>TS: Return free slots
        TS-->>CD: Suggested alternatives
        CD-->>T: Conflict + Alternatives
    else No Conflicts
        CD-->>T: No conflicts found
    end
```

## Component Interaction Diagram

```mermaid
graph LR
    subgraph "Core Layer"
        A[ITaskPrioritizationService]
        B[IPriorityCalculator]
        C[ICalendarConflictDetector]
        D[ISchedulingStrategy]
    end

    subgraph "Infrastructure Layer"
        E[TaskPrioritizationService]
        F[PriorityCalculator]
        G[CalendarConflictDetector]
        H[SchedulingStrategyFactory]

        I[FrontLoadStrategy]
        J[BalancedStrategy]
        K[EnergyBasedStrategy]
        L[BatchedStrategy]
    end

    subgraph "Agent Layer"
        M[ClaudeOrchestrator]
        N[TodoistTaskCreator]
    end

    A -.->|implements| E
    B -.->|implements| F
    C -.->|implements| G
    D -.->|implements| I
    D -.->|implements| J
    D -.->|implements| K
    D -.->|implements| L

    M -->|uses| A
    M -->|uses| N

    E -->|uses| B
    E -->|uses| C
    E -->|uses| H

    H -->|creates| I
    H -->|creates| J
    H -->|creates| K
    H -->|creates| L
```

## Data Flow Through System

```mermaid
flowchart TD
    A[Raw Tasks from Claude] --> B[Prioritization Context Builder]
    B --> C{Load User Preferences}
    B --> D{Fetch Calendar Events}
    B --> E{Get Task History}

    C --> F[Build Context Object]
    D --> F
    E --> F

    F --> G[Priority Calculator]
    G --> H[Score Each Task]

    H --> I[Apply Urgency Factors]
    I --> J[Apply User Boosts]
    J --> K[Apply Context Penalties]

    K --> L[Sort by Final Score]
    L --> M[Apply Task Limits]

    M --> N{Select Scheduling Strategy}
    N -->|FrontLoad| O[Pack Early]
    N -->|Balanced| P[Distribute Evenly]
    N -->|Energy| Q[Match Energy Levels]
    N -->|Batched| R[Group Similar]

    O --> S[Scheduled Task List]
    P --> S
    Q --> S
    R --> S

    S --> T[Todoist API]
    S --> U[Monitoring/Analytics]
```

## Score Calculation Breakdown

```mermaid
pie title "Priority Score Components"
    "Base AI Score" : 30
    "User Importance" : 50
    "Category Priority" : 20
    "Urgency Multiplier" : 15
    "Context Multiplier" : 10
    "Sender Boost" : 20
    "Keyword Boost" : 15
    "Conflict Penalty" : -30
```

## Time Slot Allocation

```mermaid
gantt
    title Daily Task Schedule (Example)
    dateFormat HH:mm
    axisFormat %H:%M

    section Work Hours
    Available Time         :done, 09:00, 3h
    Meeting Block          :crit, 12:00, 1h
    Available Time         :done, 13:00, 2h
    Meeting Block          :crit, 15:00, 1h
    Available Time         :done, 16:00, 1h

    section Scheduled Tasks
    Critical Task 1        :active, 09:00, 1h
    Important Task 1       :active, 10:00, 45m
    Normal Task 1         :active, 10:45, 30m
    Break                 :done, 12:00, 1h
    Important Task 2      :active, 13:00, 1h
    Normal Task 2         :active, 14:00, 45m
    Meeting              :crit, 15:00, 1h
    Optional Task 1      :active, 16:00, 30m
```

## Class Hierarchy

```mermaid
classDiagram
    class ITaskPrioritizationService {
        <<interface>>
        +PrioritizeTasksAsync()
        +CalculateScoreAsync()
        +ValidateSchedulingAsync()
    }

    class TaskPrioritizationService {
        -IPriorityCalculator calculator
        -ICalendarConflictDetector detector
        -ISchedulingStrategyFactory factory
        +PrioritizeTasksAsync()
        +CalculateScoreAsync()
    }

    class IPriorityCalculator {
        <<interface>>
        +Calculate()
    }

    class PriorityCalculator {
        +Calculate()
        -CalculateBaseScore()
        -CalculateUrgencyMultiplier()
        -CalculateBoosts()
        -CalculatePenalties()
    }

    class ISchedulingStrategy {
        <<interface>>
        +Schedule()
        +StrategyType
    }

    class SchedulingStrategyBase {
        <<abstract>>
        #Logger
        +Schedule()
        #FindBestSlot()
        #GetSlotScore()
    }

    class FrontLoadStrategy {
        +Schedule()
        #GetSlotScore()
    }

    class BalancedStrategy {
        +Schedule()
        #GetSlotScore()
    }

    class EnergyBasedStrategy {
        +Schedule()
        #GetSlotScore()
    }

    ITaskPrioritizationService <|.. TaskPrioritizationService
    IPriorityCalculator <|.. PriorityCalculator
    ISchedulingStrategy <|.. SchedulingStrategyBase
    SchedulingStrategyBase <|-- FrontLoadStrategy
    SchedulingStrategyBase <|-- BalancedStrategy
    SchedulingStrategyBase <|-- EnergyBasedStrategy

    TaskPrioritizationService --> IPriorityCalculator
    TaskPrioritizationService --> ISchedulingStrategy
```

## State Machine for Task Processing

```mermaid
stateDiagram-v2
    [*] --> Generated: Task Created by Claude

    Generated --> Scoring: Calculate Priority
    Scoring --> Scored: Score Assigned

    Scored --> ConflictCheck: Check Calendar

    ConflictCheck --> HasConflict: Conflict Found
    ConflictCheck --> NoConflict: No Conflict

    HasConflict --> PenaltyApplied: Apply Penalty
    NoConflict --> Ranked: Direct to Ranking
    PenaltyApplied --> Ranked: After Penalty

    Ranked --> LimitCheck: Check Task Limits

    LimitCheck --> Selected: Within Limits
    LimitCheck --> Deferred: Exceeds Limits

    Selected --> Scheduling: Apply Strategy
    Scheduling --> Scheduled: Time Slot Assigned

    Scheduled --> TodoistReady: Ready for Creation
    TodoistReady --> Created: Created in Todoist
    TodoistReady --> Failed: Creation Failed

    Deferred --> [*]
    Created --> [*]
    Failed --> [*]
```

## Performance Metrics Dashboard Layout

```mermaid
graph TB
    subgraph "Real-time Metrics"
        A[Tasks/Second]
        B[Avg Score Time]
        C[Active Strategies]
    end

    subgraph "Daily Statistics"
        D[Total Processed]
        E[Success Rate]
        F[Conflict Rate]
    end

    subgraph "User Analytics"
        G[Tasks by Priority]
        H[Tasks by Category]
        I[Schedule Utilization]
    end

    subgraph "System Health"
        J[Memory Usage]
        K[CPU Usage]
        L[API Response Time]
    end
```

## Error Handling Flow

```mermaid
flowchart TD
    A[Start Prioritization] --> B{Load Preferences}
    B -->|Success| C[Calculate Scores]
    B -->|Fail| D[Use Defaults]

    C --> E{Get Calendar}
    E -->|Success| F[Detect Conflicts]
    E -->|Fail| G[Log Warning]

    D --> C
    G --> F

    F --> H{Apply Strategy}
    H -->|Success| I[Return Results]
    H -->|Fail| J[Fallback Strategy]

    J --> K{Retry?}
    K -->|Yes| H
    K -->|No| L[Return Partial]

    I --> M[End Success]
    L --> N[End Partial]
```

## Configuration Hierarchy

```mermaid
graph TD
    A[Default Configuration] --> B[System Settings]
    B --> C[User Preferences]
    C --> D[Runtime Overrides]

    D --> E[Final Configuration]

    F[appsettings.json] -.->|loads| A
    G[Database] -.->|loads| C
    H[API Request] -.->|provides| D

    E --> I[Priority Calculator]
    E --> J[Conflict Detector]
    E --> K[Scheduling Strategy]
```

These diagrams provide a comprehensive visual representation of the task prioritization architecture, showing:

1. **System Overview**: High-level component interaction
2. **Priority Scoring Flow**: Step-by-step scoring process
3. **Scheduling Strategy Selection**: Strategy decision flow
4. **Calendar Conflict Detection**: Sequence of conflict checking
5. **Component Interaction**: Detailed component relationships
6. **Data Flow**: Complete data transformation pipeline
7. **Score Calculation Breakdown**: Visual weight distribution
8. **Time Slot Allocation**: Example schedule visualization
9. **Class Hierarchy**: Object-oriented structure
10. **State Machine**: Task lifecycle states
11. **Performance Metrics**: Monitoring dashboard structure
12. **Error Handling**: Fault tolerance flow
13. **Configuration Hierarchy**: Settings precedence

These visualizations complement the architecture documentation and provide clear guidance for implementation.