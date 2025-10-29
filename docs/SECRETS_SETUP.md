# Quick Start: Setting Up Secrets

This is a quick reference guide for setting up secrets for local development. For the complete configuration guide, see [CONFIGURATION.md](../CONFIGURATION.md).

## TL;DR - First Time Setup

### Linux/Mac:

```bash
cd /path/to/daily-life-manager
./scripts/init-secrets.sh
```

### Windows (PowerShell):

```powershell
cd C:\path\to\daily-life-manager
.\scripts\init-secrets.ps1
```

The script will prompt you for all required secrets and configure both API and Scheduler projects automatically.

## What You'll Need

Before running the setup script, gather:

1. **Database Credentials** (or use defaults for local PostgreSQL/Redis)
2. **AI API Keys:**
   - Anthropic API Key: https://console.anthropic.com/
   - OpenAI API Key: https://platform.openai.com/api-keys
3. **OAuth Credentials:**
   - Google OAuth: https://console.cloud.google.com/apis/credentials
   - Todoist OAuth: https://developer.todoist.com/appconsole.html
4. **Passwords:**
   - Database password
   - Hangfire dashboard password

The script can auto-generate encryption keys for you (recommended).

## Manual Setup (Alternative)

If you prefer to set secrets manually:

```bash
# API Project
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;..." \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

dotnet user-secrets set "OAuth:Google:ClientId" "your-client-id" \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# ... (see CONFIGURATION.md for complete list)
```

## Verify Setup

Check that secrets were configured:

```bash
dotnet user-secrets list --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
dotnet user-secrets list --project src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj
```

## Next Steps

1. Start PostgreSQL and Redis (via Docker or locally)
2. Run database migrations
3. Start the applications:

```bash
# API
dotnet run --project src/DailyLifeManager.Api

# Scheduler (in separate terminal)
dotnet run --project src/DailyLifeManager.Scheduler
```

## Troubleshooting

If you encounter issues, see the [Troubleshooting](../CONFIGURATION.md#troubleshooting) section in CONFIGURATION.md.

## Security Reminder

- Never commit `.env` files or `appsettings.Development.json`
- User secrets are stored outside the project directory
- Use different secrets for development and production
- Rotate secrets regularly

For complete documentation, see [CONFIGURATION.md](../CONFIGURATION.md).
