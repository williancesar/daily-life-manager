# Daily Life Manager - Database Architecture

## Overview

This PostgreSQL database schema is designed for an agentic daily todo list manager system that integrates with Semantic Kernel and Claude AI. The architecture emphasizes security, performance, scalability, and maintainability.

## Technology Stack

- **Database**: PostgreSQL 15+
- **Extensions**:
  - `uuid-ossp`: UUID generation
  - `pgcrypto`: Encryption for OAuth tokens
  - `pgvector`: Vector similarity search for semantic memory
- **ORM**: Entity Framework Core 8.0
- **Vector Dimensions**: 1536 (OpenAI ada-002 compatible)

## Core Tables

### 1. UserPreferences
Stores user configuration and preferences for the AI agent.

**Key Features:**
- JSONB columns for flexible configuration storage
- Timezone-aware scheduling
- AI interaction style preferences
- Task generation limits

### 2. ExecutionHistory
Tracks each run of the task generation process.

**Key Features:**
- Comprehensive execution metrics
- Error tracking with JSONB
- AI token usage tracking
- Computed error count column

### 3. SemanticMemory
Implements vector-based memory storage using pgvector.

**Key Features:**
- 1536-dimensional vector embeddings
- IVFFlat index for efficient similarity search
- Relevance scoring and access tracking
- Memory versioning and expiration

### 4. OAuthTokens
Securely stores encrypted OAuth tokens.

**Security Features:**
- AES-256 encryption for tokens
- Token expiry tracking
- Automatic refresh management
- Provider-specific scope storage

### 5. PluginExecutionLogs
Detailed logging of plugin executions.

**Features:**
- Monthly partitioning for performance
- Comprehensive error tracking
- Retry mechanism tracking
- Request/response metadata storage

### 6. GeneratedTasks
Complete audit trail of all generated tasks.

**Features:**
- Monthly partitioning
- Task priority and source tracking
- AI confidence scoring
- Todoist integration tracking

## Key Design Decisions

### 1. Partitioning Strategy
- **Tables**: `plugin_execution_logs`, `generated_tasks`
- **Strategy**: Range partitioning by `created_at`
- **Frequency**: Monthly partitions
- **Benefits**: Improved query performance, easier maintenance

### 2. Indexing Strategy

#### B-tree Indexes
- Primary keys and foreign keys
- Timestamp columns for time-based queries
- Status and enum columns for filtering

#### GIN Indexes
- JSONB columns for flexible querying
- Task labels and categories

#### IVFFlat Index (pgvector)
- Semantic memory embeddings
- Optimized for cosine similarity search
- 100 lists for balanced performance

### 3. Security Measures

#### Encryption
- OAuth tokens encrypted using pgcrypto
- Separate encryption service for application-level encryption
- Key rotation support through configuration

#### Row-Level Security (RLS)
- Enabled on sensitive tables
- User isolation policies
- Prevents cross-user data access

### 4. Data Retention Policies

| Table | Retention Period | Archive Strategy |
|-------|-----------------|------------------|
| ExecutionHistory | 1 year | Archive older records |
| PluginExecutionLogs | 90 days | Delete (high volume) |
| GeneratedTasks | 6 months | Archive older records |
| SemanticMemory | Indefinite | Expire low-relevance after 6 months |
| OAuthTokens | Valid only | Delete expired after 30 days |

## Performance Optimizations

### 1. Query Optimization
- Covering indexes for common queries
- Partial indexes for filtered queries
- Index-only scans where possible

### 2. Connection Management
- Connection pooling configuration
- Prepared statement caching
- Transaction scope optimization

### 3. Caching Strategy
- Materialized views for aggregations
- Application-level caching with Redis
- Query result caching

### 4. Vector Search Optimization
- IVFFlat indexing for large datasets
- Configurable similarity thresholds
- Batch similarity searches

## Migration Guide

### Initial Setup

1. **Install PostgreSQL Extensions**:
```sql
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
CREATE EXTENSION IF NOT EXISTS "pgcrypto";
CREATE EXTENSION IF NOT EXISTS "vector";
```

2. **Run Schema Creation**:
```bash
psql -U username -d database_name -f database-schema.sql
```

3. **EF Core Migrations**:
```bash
dotnet ef migrations add InitialCreate
dotnet ef database update
```

### Partition Management

Create partitions for the next 3 months:
```sql
SELECT create_monthly_partitions();
```

### Data Retention Execution

Run all retention policies:
```sql
SELECT * FROM run_all_retention_policies();
```

## Monitoring Queries

### User Activity
```sql
SELECT * FROM v_recent_executions
WHERE execution_timestamp >= CURRENT_DATE - INTERVAL '7 days';
```

### Token Status
```sql
SELECT * FROM v_oauth_token_status
WHERE token_status IN ('expired', 'expiring_soon');
```

### Task Generation Statistics
```sql
SELECT * FROM get_user_task_statistics(
    'user_uuid'::UUID,
    CURRENT_DATE - INTERVAL '30 days',
    CURRENT_DATE
);
```

### Memory Search
```sql
SELECT * FROM search_similar_memories(
    'user_uuid'::UUID,
    'query_embedding_vector'::vector,
    10,  -- limit
    0.7  -- threshold
);
```

## Entity Framework Core Configuration

### Required NuGet Packages
```xml
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="8.0.0" />
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL.NodaTime" Version="8.0.0" />
<PackageReference Include="Pgvector.EntityFrameworkCore" Version="0.2.0" />
<PackageReference Include="BCrypt.Net-Next" Version="4.0.3" />
```

### Connection String
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=dailylife;Username=app_user;Password=secure_password;Include Error Detail=true"
  },
  "Encryption": {
    "Key": "your-256-bit-encryption-key-here"
  }
}
```

### DbContext Registration
```csharp
services.AddDbContext<DailyLifeManagerDbContext>(options =>
    options.UseNpgsql(
        configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions
            .UseVector()
            .UseNodaTime()
            .EnableRetryOnFailure()
    ));
```

## Backup Strategy

### Automated Backups
```bash
# Daily backup script
pg_dump -U username -d dailylife -f backup_$(date +%Y%m%d).sql

# Backup with compression
pg_dump -U username -d dailylife -Fc -f backup_$(date +%Y%m%d).dump
```

### Point-in-Time Recovery
```sql
-- Enable continuous archiving
ALTER SYSTEM SET archive_mode = on;
ALTER SYSTEM SET archive_command = 'cp %p /backup/archive/%f';
```

## Troubleshooting

### Common Issues

1. **Vector dimension mismatch**
   - Ensure all embeddings use the same dimension (1536)
   - Check embedding model configuration

2. **Partition not found**
   - Run `create_monthly_partitions()` function
   - Check partition creation schedule

3. **Token decryption failures**
   - Verify encryption key configuration
   - Check for key rotation issues

4. **Slow similarity searches**
   - Rebuild IVFFlat index with adjusted list count
   - Consider reducing search threshold

## Security Checklist

- [ ] Encryption keys stored securely (Key Vault/Secret Manager)
- [ ] Database user has minimal required permissions
- [ ] RLS policies enabled and tested
- [ ] SSL/TLS enforced for connections
- [ ] Audit logging enabled
- [ ] Regular security updates applied
- [ ] Backup encryption enabled
- [ ] Access logs monitored

## Performance Benchmarks

Expected performance metrics (with proper indexing):

- User preference lookup: < 5ms
- Task generation write: < 50ms
- Vector similarity search (10 results): < 100ms
- Token refresh: < 20ms
- Plugin execution log write: < 10ms
- Recent executions query: < 50ms

## Future Enhancements

1. **Planned Improvements**
   - Graph database integration for task relationships
   - Time-series optimization for metrics
   - CDC (Change Data Capture) for real-time sync
   - Multi-tenant sharding strategy

2. **Scalability Roadmap**
   - Read replica configuration
   - Geographic distribution
   - Citus extension for horizontal scaling
   - Redis cache layer integration

## Support and Maintenance

For database-related issues:
1. Check logs in `/var/log/postgresql/`
2. Review slow query logs
3. Monitor disk usage and IOPS
4. Verify connection pool health
5. Check for lock contentions