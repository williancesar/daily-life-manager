# Configuration Setup Summary

This document summarizes the complete configuration system that has been implemented for the Daily Life Manager project.

## What Was Implemented

### 1. .NET User Secrets Configuration

User Secrets have been initialized for both projects:

- **API Project:** `/src/DailyLifeManager.Api/DailyLifeManager.Api.csproj`
  - UserSecretsId: `74b986bd-9471-4570-b57d-1081e2868258`
  
- **Scheduler Project:** `/src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj`
  - UserSecretsId: Already configured

**Example secrets have been set** (with placeholder values) to demonstrate the structure:
- Database connection strings
- OAuth credentials (Google, Todoist)
- Encryption keys
- AI API keys (Anthropic, OpenAI)
- Hangfire dashboard credentials

**Location of User Secrets:**
- Linux/Mac: `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`
- Windows: `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`

### 2. Environment Variable Templates

Three `.env` template files were created:

#### `.env.example` (Root Directory)
- Comprehensive template with all environment variables
- Includes detailed comments and documentation
- Shows where to obtain API keys
- Contains examples for all configuration sections

#### `.env.development.example`
- Development-specific configuration template
- Localhost defaults for database and Redis
- Debug logging enabled
- Development-friendly settings

#### `.env.production.example`
- Production-ready configuration template
- SSL/TLS enabled for connections
- Stricter security settings
- Cloud service examples (Azure Key Vault, AWS Secrets Manager)
- Production monitoring configuration

### 3. Automated Setup Scripts

Two initialization scripts were created to streamline secret configuration:

#### `scripts/init-secrets.sh` (Linux/Mac)
- Interactive bash script
- Prompts for all required secrets
- Auto-generates encryption keys (optional)
- Hidden password input
- Sets User Secrets for both API and Scheduler projects
- Color-coded output for better UX
- Validation and error handling

#### `scripts/init-secrets.ps1` (Windows PowerShell)
- PowerShell equivalent of bash script
- Same functionality as bash version
- Windows-native secure password input
- Color-coded console output
- .NET cryptographic random number generation

**Usage:**
```bash
# Linux/Mac
./scripts/init-secrets.sh

# Windows
.\scripts\init-secrets.ps1
```

### 4. Updated Configuration Files

#### `appsettings.json` (API & Scheduler)
- **Removed hardcoded secrets** (replaced with empty strings)
- Kept configuration structure intact
- Default/public values remain (endpoints, scopes, etc.)
- Secrets must be provided via User Secrets or Environment Variables

**Before:**
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=dailylifemanager;Username=dailylifemanager;Password=dev_password_change_in_production"
  }
}
```

**After:**
```json
{
  "ConnectionStrings": {
    "DefaultConnection": ""
  }
}
```

#### `appsettings.Development.json`
- Removed OAuth secrets
- Kept development-specific logging configuration
- Added development settings (DetailedErrors, etc.)

### 5. Enhanced .gitignore

Updated `.gitignore` to prevent secret leakage:

**Added/Updated Entries:**
- All `.env` variants (`.env.local`, `.env.development`, `.env.production`, etc.)
- `appsettings.Development.json`
- `appsettings.Local.json`
- `appsettings.Secrets.json`
- `credentials.json`
- `token.json` (OAuth tokens)
- User secret files

**Verification:**
```bash
git check-ignore -v src/DailyLifeManager.Api/appsettings.Development.json
# Output: .gitignore:28:**/appsettings.Development.json	src/DailyLifeManager.Api/appsettings.Development.json
```

### 6. Comprehensive Documentation

Four documentation files were created:

#### `CONFIGURATION.md` (Root Directory)
Complete configuration guide covering:
- Configuration hierarchy and priority
- Quick start for local development
- Environment variables reference
- User Secrets management
- Docker configuration
- Production deployment (Azure, AWS, Kubernetes)
- Security best practices
- Troubleshooting common issues
- Secret rotation schedules

**Sections:**
- Overview
- Configuration Hierarchy
- Quick Start
- Environment Variables (with table reference)
- User Secrets (.NET)
- Docker Configuration
- Production Deployment (Azure/AWS/K8s)
- Security Best Practices
- Troubleshooting

#### `docs/SECRETS_SETUP.md`
Quick start guide for first-time setup:
- TL;DR - one-command setup
- Prerequisites checklist
- Manual setup alternative
- Verification steps
- Next steps after configuration

#### `docs/CONFIGURATION_REFERENCE.md`
Quick reference lookup table:
- Configuration keys to environment variables mapping
- Complete table of all configuration options
- Common configuration snippets
- Docker Compose examples
- Troubleshooting commands
- Security checklist

#### `CONFIGURATION_SETUP_SUMMARY.md` (This Document)
Overview of the entire configuration system implementation.

## Configuration Hierarchy

The application loads configuration in the following order (later sources override earlier):

```
1. appsettings.json
   ↓ (overridden by)
2. appsettings.{Environment}.json
   ↓ (overridden by)
3. User Secrets (Development environment only)
   ↓ (overridden by)
4. Environment Variables
   ↓ (overridden by)
5. Command-line arguments
```

## File Structure

```
daily-life-manager/
├── .env.example                          # Main environment variables template
├── .env.development.example              # Development environment template
├── .env.production.example               # Production environment template
├── .gitignore                            # Updated to exclude secrets
├── CONFIGURATION.md                      # Complete configuration guide
├── CONFIGURATION_SETUP_SUMMARY.md        # This document
│
├── docs/
│   ├── SECRETS_SETUP.md                  # Quick start guide
│   └── CONFIGURATION_REFERENCE.md        # Quick reference tables
│
├── scripts/
│   ├── init-secrets.sh                   # Bash initialization script
│   └── init-secrets.ps1                  # PowerShell initialization script
│
└── src/
    ├── DailyLifeManager.Api/
    │   ├── appsettings.json              # Base config (no secrets)
    │   ├── appsettings.Development.json  # Dev overrides (gitignored)
    │   └── DailyLifeManager.Api.csproj   # Contains UserSecretsId
    │
    └── DailyLifeManager.Scheduler/
        ├── appsettings.json              # Base config (no secrets)
        ├── appsettings.Development.json  # Dev overrides (gitignored)
        └── DailyLifeManager.Scheduler.csproj  # Contains UserSecretsId
```

## How to Use

### For Local Development

1. **Clone the repository**
2. **Run the initialization script:**
   ```bash
   ./scripts/init-secrets.sh  # Linux/Mac
   .\scripts\init-secrets.ps1  # Windows
   ```
3. **Verify secrets:**
   ```bash
   dotnet user-secrets list --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
   ```
4. **Start the applications:**
   ```bash
   dotnet run --project src/DailyLifeManager.Api
   dotnet run --project src/DailyLifeManager.Scheduler
   ```

### For Docker Development

1. **Copy and configure .env file:**
   ```bash
   cp .env.example .env
   # Edit .env with your actual values
   ```
2. **Start services:**
   ```bash
   docker-compose up -d
   ```

### For Production Deployment

**Option 1: Azure App Service + Key Vault**
- Store secrets in Azure Key Vault
- Configure managed identity
- Application loads secrets automatically

**Option 2: AWS ECS + Secrets Manager**
- Store secrets in AWS Secrets Manager
- Configure IAM role
- Application loads secrets automatically

**Option 3: Kubernetes**
- Create Kubernetes Secrets
- Mount as environment variables
- Reference in deployment manifests

See [CONFIGURATION.md](CONFIGURATION.md#production-deployment) for detailed instructions.

## Required Secrets

### Minimum Required for Development

| Secret | Purpose | How to Obtain |
|--------|---------|---------------|
| `DATABASE_CONNECTION_STRING` | PostgreSQL database | Local: `Host=localhost;Port=5432;Database=dailylifemanager;Username=user;Password=pass` |
| `ENCRYPTION_KEY` | Data encryption | Generate: `openssl rand -base64 32` |
| `ANTHROPIC_API_KEY` | AI agent | https://console.anthropic.com/ |

### Optional (for full functionality)

| Secret | Purpose | How to Obtain |
|--------|---------|---------------|
| `OPENAI_API_KEY` | Memory embeddings | https://platform.openai.com/api-keys |
| `GOOGLE_CLIENT_ID` | Google OAuth | https://console.cloud.google.com/apis/credentials |
| `GOOGLE_CLIENT_SECRET` | Google OAuth | https://console.cloud.google.com/apis/credentials |
| `TODOIST_CLIENT_ID` | Todoist OAuth | https://developer.todoist.com/appconsole.html |
| `TODOIST_CLIENT_SECRET` | Todoist OAuth | https://developer.todoist.com/appconsole.html |
| `REDIS_CONNECTION_STRING` | Caching/Hangfire | Local: `localhost:6379` |
| `HANGFIRE_DASHBOARD_PASSWORD` | Dashboard access | Choose strong password |

## Security Features

### Implemented Security Measures

1. **No Hardcoded Secrets:** All sensitive values removed from committed files
2. **User Secrets for Development:** Secrets stored outside project directory
3. **.gitignore Protection:** All secret files excluded from version control
4. **Environment Separation:** Different secrets for dev/staging/production
5. **Auto-generation of Encryption Keys:** Scripts can generate cryptographically secure keys
6. **Hidden Password Input:** Scripts use secure input methods
7. **Documentation:** Complete security best practices guide

### Security Best Practices (from CONFIGURATION.md)

- Never commit actual `.env` files
- Rotate secrets regularly (90-180 days)
- Use different secrets per environment
- Implement least privilege access
- Use cloud secret managers in production
- Enable audit logging for secret access
- Validate secrets on application startup

## Verification Checklist

After setup, verify:

- [ ] User Secrets initialized for both API and Scheduler projects
- [ ] All required secrets configured
- [ ] `.env` files not committed to git
- [ ] `appsettings.Development.json` not committed to git
- [ ] Applications start without configuration errors
- [ ] Database connection works
- [ ] OAuth redirects configured correctly
- [ ] Hangfire dashboard accessible with credentials

**Verification Commands:**
```bash
# Check User Secrets are set
dotnet user-secrets list --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# Check files are gitignored
git check-ignore -v .env
git check-ignore -v src/DailyLifeManager.Api/appsettings.Development.json

# Verify UserSecretsId exists
grep UserSecretsId src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

## Troubleshooting

### Common Issues

**Issue:** "Connection string not configured" error
```bash
# Solution: Check User Secrets are set
dotnet user-secrets list --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

**Issue:** User Secrets not loading
```bash
# Solution: Verify environment is Development
echo $ASPNETCORE_ENVIRONMENT
# Should output: Development
```

**Issue:** OAuth redirect URI mismatch
```
Solution: Ensure redirect URI in provider console matches configuration
Dev: https://localhost:5001/api/auth/google/callback
Prod: https://yourdomain.com/api/auth/google/callback
```

For more troubleshooting, see [CONFIGURATION.md#troubleshooting](CONFIGURATION.md#troubleshooting).

## Next Steps

1. **Review Documentation:**
   - Read [CONFIGURATION.md](CONFIGURATION.md) for complete details
   - Check [SECRETS_SETUP.md](docs/SECRETS_SETUP.md) for quick start
   - Bookmark [CONFIGURATION_REFERENCE.md](docs/CONFIGURATION_REFERENCE.md) for lookups

2. **Obtain API Keys:**
   - Anthropic: https://console.anthropic.com/
   - OpenAI: https://platform.openai.com/api-keys
   - Google OAuth: https://console.cloud.google.com/apis/credentials
   - Todoist OAuth: https://developer.todoist.com/appconsole.html

3. **Run Initialization:**
   ```bash
   ./scripts/init-secrets.sh
   ```

4. **Start Development:**
   ```bash
   dotnet run --project src/DailyLifeManager.Api
   dotnet run --project src/DailyLifeManager.Scheduler
   ```

## Production Deployment Preparation

Before deploying to production:

1. **Set up cloud secret management:**
   - Azure: Configure Azure Key Vault
   - AWS: Configure AWS Secrets Manager
   - K8s: Create Kubernetes Secrets

2. **Generate production secrets:**
   ```bash
   # Different from development!
   openssl rand -base64 32  # Encryption key
   openssl rand -base64 64  # JWT secret
   ```

3. **Configure production OAuth apps:**
   - Create separate OAuth apps for production
   - Update redirect URIs to production domain

4. **Set up monitoring:**
   - Application Insights (Azure)
   - CloudWatch (AWS)
   - DataDog, New Relic, etc.

5. **Review security checklist:**
   - See [CONFIGURATION.md#security-best-practices](CONFIGURATION.md#security-best-practices)

## Maintenance

### Regular Tasks

- **Weekly:** Review application logs for configuration errors
- **Monthly:** Verify all secrets are current and valid
- **Quarterly:** Rotate database passwords and encryption keys
- **Biannually:** Rotate API keys and OAuth secrets
- **Annually:** Full security audit of configuration

### Secret Rotation Process

1. Generate new secret
2. Update in cloud secret manager (or User Secrets for dev)
3. Restart applications
4. Verify functionality
5. Decommission old secret after grace period

See [CONFIGURATION.md](CONFIGURATION.md) for detailed rotation procedures.

## Support & Resources

- **Configuration Guide:** [CONFIGURATION.md](CONFIGURATION.md)
- **Quick Start:** [docs/SECRETS_SETUP.md](docs/SECRETS_SETUP.md)
- **Reference:** [docs/CONFIGURATION_REFERENCE.md](docs/CONFIGURATION_REFERENCE.md)
- **.NET User Secrets:** https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets
- **.NET Configuration:** https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/

---

**Configuration System Version:** 1.0  
**Last Updated:** 2025-10-21  
**Status:** ✅ Complete and Ready for Use
