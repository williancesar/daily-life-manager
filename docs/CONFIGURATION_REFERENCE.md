# Configuration Quick Reference

Fast lookup reference for configuration keys and their purposes.

## Configuration Keys Map

### Database & Cache

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `ConnectionStrings:DefaultConnection` | `DATABASE_CONNECTION_STRING` | PostgreSQL connection string |
| `ConnectionStrings:Redis` | `REDIS_CONNECTION_STRING` | Redis cache connection string |

### Security & Encryption

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `Encryption:Key` | `ENCRYPTION_KEY` | AES-256 encryption key (Base64, 32 bytes) |
| `JWT:Secret` | `JWT_SECRET` | JWT signing secret (Base64, 64 bytes) |
| `JWT:Issuer` | `JWT_ISSUER` | JWT token issuer |
| `JWT:Audience` | `JWT_AUDIENCE` | JWT token audience |
| `JWT:ExpirationMinutes` | `JWT_EXPIRATION_MINUTES` | JWT token lifetime |

### AI Services

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `Anthropic:ApiKey` | `ANTHROPIC_API_KEY` | Anthropic Claude API key |
| `OpenAI:ApiKey` | `OPENAI_API_KEY` | OpenAI API key (for embeddings) |
| `Agent:ModelName` | `AGENT_MODEL_NAME` | AI model to use |
| `Agent:MaxTokens` | `AGENT_MAX_TOKENS` | Maximum tokens per request |
| `Agent:Temperature` | `AGENT_TEMPERATURE` | Model temperature (0.0-1.0) |
| `Agent:EnableCaching` | `AGENT_ENABLE_CACHING` | Enable prompt caching |
| `Agent:EnableMemory` | `AGENT_ENABLE_MEMORY` | Enable agent memory |

### Google OAuth

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `OAuth:Google:ClientId` | `GOOGLE_CLIENT_ID` | Google OAuth client ID |
| `OAuth:Google:ClientSecret` | `GOOGLE_CLIENT_SECRET` | Google OAuth client secret |
| `OAuth:Google:RedirectUri` | `GOOGLE_REDIRECT_URI` | OAuth redirect URI |

### Todoist OAuth

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `OAuth:Todoist:ClientId` | `TODOIST_CLIENT_ID` | Todoist OAuth client ID |
| `OAuth:Todoist:ClientSecret` | `TODOIST_CLIENT_SECRET` | Todoist OAuth client secret |
| `OAuth:Todoist:RedirectUri` | `TODOIST_REDIRECT_URI` | OAuth redirect URI |

### Hangfire

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `Hangfire:Dashboard:Username` | `HANGFIRE_DASHBOARD_USERNAME` | Dashboard username |
| `Hangfire:Dashboard:Password` | `HANGFIRE_DASHBOARD_PASSWORD` | Dashboard password |
| `Hangfire:ServerName` | `HANGFIRE_SERVER_NAME` | Hangfire server name |
| `Hangfire:WorkerCount` | `HANGFIRE_WORKER_COUNT` | Number of worker threads |

### Scheduler

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `Scheduler:SyncIntervalMinutes` | `SCHEDULER_SYNC_INTERVAL_MINUTES` | Sync interval in minutes |
| `Scheduler:EnableScheduleSync` | `SCHEDULER_ENABLE_SYNC` | Enable automatic sync |
| `Scheduler:MaxConcurrentJobs` | `SCHEDULER_MAX_CONCURRENT_JOBS` | Max concurrent jobs |
| `Scheduler:JobTimeoutMinutes` | `SCHEDULER_JOB_TIMEOUT_MINUTES` | Job timeout |

### Plugins

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `GmailPlugin:Enabled` | `GMAIL_PLUGIN_ENABLED` | Enable Gmail plugin |
| `GmailPlugin:MaxEmails` | `GMAIL_MAX_EMAILS` | Max emails to fetch |
| `GmailPlugin:DaysBack` | `GMAIL_DAYS_BACK` | Days of history to fetch |
| `CalendarPlugin:Enabled` | `CALENDAR_PLUGIN_ENABLED` | Enable Calendar plugin |
| `CalendarPlugin:DaysAhead` | `CALENDAR_DAYS_AHEAD` | Days ahead to fetch |
| `TodoistPlugin:Enabled` | `TODOIST_PLUGIN_ENABLED` | Enable Todoist plugin |

### Logging

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| `Logging:LogLevel:Default` | `LOG_LEVEL` | Minimum log level |
| `Serilog:WriteTo:File:Args:path` | `LOG_FILE_PATH` | Log file directory |
| `Serilog:WriteTo:File:Args:retainedFileCountLimit` | `LOG_RETENTION_DAYS` | Days to keep logs |

### Application

| Configuration Key | Environment Variable | Description |
|------------------|---------------------|-------------|
| N/A | `ASPNETCORE_ENVIRONMENT` | Environment name (Development/Staging/Production) |
| N/A | `ASPNETCORE_URLS` | URLs to listen on |
| `AllowedHosts` | N/A | Allowed host headers |
| `CORS:AllowedOrigins` | `CORS_ALLOWED_ORIGINS` | CORS allowed origins |

## Environment Variable Naming Convention

.NET Configuration uses **double underscore (`__`)** in environment variables to represent colons (`:`) in configuration keys.

**Examples:**

| Configuration Key | Environment Variable |
|------------------|---------------------|
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` |
| `OAuth:Google:ClientId` | `OAuth__Google__ClientId` |
| `Hangfire:Dashboard:Username` | `Hangfire__Dashboard__Username` |

## Common Configuration Snippets

### Set Database Connection (User Secrets)

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=dailylifemanager;Username=user;Password=pass" \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

### Set Database Connection (Environment Variable)

```bash
# Linux/Mac
export ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;..."

# Windows PowerShell
$env:ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;..."
```

### Generate Encryption Keys

```bash
# Encryption Key (256-bit)
openssl rand -base64 32

# JWT Secret (512-bit)
openssl rand -base64 64
```

### Set Multiple Secrets at Once

```bash
#!/bin/bash
PROJECT="src/DailyLifeManager.Api/DailyLifeManager.Api.csproj"

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;..." --project $PROJECT
dotnet user-secrets set "OAuth:Google:ClientId" "your-client-id" --project $PROJECT
dotnet user-secrets set "OAuth:Google:ClientSecret" "your-secret" --project $PROJECT
dotnet user-secrets set "Encryption:Key" "$(openssl rand -base64 32)" --project $PROJECT
```

## Docker Compose Environment Variables

Example `.env` file for Docker Compose:

```env
# Database
DATABASE_CONNECTION_STRING=Host=postgres;Port=5432;Database=dailylifemanager;Username=user;Password=pass
REDIS_CONNECTION_STRING=redis:6379

# AI
ANTHROPIC_API_KEY=sk-ant-...
OPENAI_API_KEY=sk-...

# OAuth
GOOGLE_CLIENT_ID=...
GOOGLE_CLIENT_SECRET=...
TODOIST_CLIENT_ID=...
TODOIST_CLIENT_SECRET=...

# Security
ENCRYPTION_KEY=...
HANGFIRE_DASHBOARD_USERNAME=admin
HANGFIRE_DASHBOARD_PASSWORD=...
```

Reference in `docker-compose.yml`:

```yaml
services:
  api:
    environment:
      ConnectionStrings__DefaultConnection: ${DATABASE_CONNECTION_STRING}
      OAuth__Google__ClientId: ${GOOGLE_CLIENT_ID}
      OAuth__Google__ClientSecret: ${GOOGLE_CLIENT_SECRET}
      Encryption__Key: ${ENCRYPTION_KEY}
```

## Configuration Priority Order

```
1. appsettings.json              (Lowest priority - defaults)
2. appsettings.{Environment}.json
3. User Secrets (Development only)
4. Environment Variables
5. Command-line arguments        (Highest priority)
```

Later sources override earlier ones.

## Troubleshooting Commands

```bash
# List all user secrets for a project
dotnet user-secrets list --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# Check UserSecretsId
grep UserSecretsId src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# Verify environment
echo $ASPNETCORE_ENVIRONMENT

# Test configuration loading (add temporary code)
# In Program.cs:
foreach (var config in builder.Configuration.AsEnumerable())
{
    Console.WriteLine($"{config.Key} = {config.Value}");
}
```

## Security Checklist

- [ ] All `.env` files are in `.gitignore`
- [ ] User secrets initialized for API and Scheduler projects
- [ ] Different secrets for dev/staging/production
- [ ] Encryption keys are properly generated (256-bit)
- [ ] Strong passwords used for Hangfire dashboard
- [ ] OAuth redirect URIs match environment
- [ ] Secrets rotation schedule documented
- [ ] Production secrets stored in cloud secret manager

For complete documentation, see [CONFIGURATION.md](../CONFIGURATION.md).
