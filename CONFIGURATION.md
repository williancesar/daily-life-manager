# Configuration Guide - Daily Life Manager

Complete guide for configuring the Daily Life Manager application for development, staging, and production environments.

## Table of Contents

- [Overview](#overview)
- [Configuration Hierarchy](#configuration-hierarchy)
- [Quick Start - Local Development](#quick-start---local-development)
- [Environment Variables](#environment-variables)
- [User Secrets (.NET)](#user-secrets-net)
- [Docker Configuration](#docker-configuration)
- [Production Deployment](#production-deployment)
- [Security Best Practices](#security-best-practices)
- [Troubleshooting](#troubleshooting)

---

## Overview

Daily Life Manager uses a layered configuration approach that supports multiple environments while keeping sensitive data secure.

### Configuration Sources (in priority order)

1. **appsettings.json** - Base configuration with structure and defaults
2. **appsettings.{Environment}.json** - Environment-specific overrides
3. **.NET User Secrets** - Local development secrets (not committed to git)
4. **Environment Variables** - Docker, CI/CD, and production deployments
5. **Cloud Secret Managers** - Azure Key Vault / AWS Secrets Manager (production)

Later sources override earlier ones.

---

## Configuration Hierarchy

```
appsettings.json                    # Base configuration, structure only
├── appsettings.Development.json    # Development-specific settings
├── appsettings.Staging.json        # Staging-specific settings (create if needed)
└── appsettings.Production.json     # Production-specific settings (create if needed)

Overridden by:

User Secrets                        # Local development only
├── ~/.microsoft/usersecrets/<id>/secrets.json (Linux/Mac)
└── %APPDATA%\Microsoft\UserSecrets\<id>\secrets.json (Windows)

Overridden by:

Environment Variables               # Docker, CI/CD, Production
├── .env (Docker Compose)
├── .env.development (local dev)
├── .env.production (production)
└── System environment variables

Overridden by:

Cloud Secret Managers               # Production (recommended)
├── Azure Key Vault
└── AWS Secrets Manager
```

---

## Quick Start - Local Development

### Prerequisites

- .NET 9.0 SDK installed
- PostgreSQL running locally (or Docker)
- Redis running locally (or Docker)
- Git repository cloned

### Step 1: Initialize User Secrets

Run the initialization script based on your operating system:

#### Linux/Mac:

```bash
cd /path/to/daily-life-manager
./scripts/init-secrets.sh
```

#### Windows (PowerShell):

```powershell
cd C:\path\to\daily-life-manager
.\scripts\init-secrets.ps1
```

The script will prompt you for:
- Database connection details
- AI API keys (Anthropic, OpenAI)
- OAuth credentials (Google, Todoist)
- Encryption keys (can auto-generate)
- Hangfire dashboard credentials

### Step 2: Verify Configuration

Check that secrets were set correctly:

```bash
# API project
dotnet user-secrets list --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# Scheduler project
dotnet user-secrets list --project src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj
```

### Step 3: Run the Application

```bash
# Start API
dotnet run --project src/DailyLifeManager.Api

# Start Scheduler (in separate terminal)
dotnet run --project src/DailyLifeManager.Scheduler
```

---

## Environment Variables

### Required Environment Variables

#### Database Configuration

| Variable | Description | Example |
|----------|-------------|---------|
| `DATABASE_CONNECTION_STRING` | PostgreSQL connection string | `Host=localhost;Port=5432;Database=dailylifemanager;Username=user;Password=pass` |
| `REDIS_CONNECTION_STRING` | Redis connection string | `localhost:6379` |

#### AI Service API Keys

| Variable | Description | Where to Get |
|----------|-------------|--------------|
| `ANTHROPIC_API_KEY` | Anthropic Claude API key | https://console.anthropic.com/ |
| `OPENAI_API_KEY` | OpenAI API key (for embeddings) | https://platform.openai.com/api-keys |

#### OAuth Configuration

**Google OAuth:**

| Variable | Description | Where to Get |
|----------|-------------|--------------|
| `GOOGLE_CLIENT_ID` | Google OAuth client ID | https://console.cloud.google.com/apis/credentials |
| `GOOGLE_CLIENT_SECRET` | Google OAuth client secret | https://console.cloud.google.com/apis/credentials |
| `GOOGLE_REDIRECT_URI` | OAuth redirect URI | `https://your-domain.com/api/auth/google/callback` |

**Todoist OAuth:**

| Variable | Description | Where to Get |
|----------|-------------|--------------|
| `TODOIST_CLIENT_ID` | Todoist OAuth client ID | https://developer.todoist.com/appconsole.html |
| `TODOIST_CLIENT_SECRET` | Todoist OAuth client secret | https://developer.todoist.com/appconsole.html |
| `TODOIST_REDIRECT_URI` | OAuth redirect URI | `https://your-domain.com/api/auth/todoist/callback` |

#### Security & Encryption

| Variable | Description | How to Generate |
|----------|-------------|-----------------|
| `ENCRYPTION_KEY` | AES-256 encryption key (Base64) | `openssl rand -base64 32` |
| `JWT_SECRET` | JWT signing secret (Base64) | `openssl rand -base64 64` |
| `HANGFIRE_DASHBOARD_USERNAME` | Hangfire dashboard username | Choose a secure username |
| `HANGFIRE_DASHBOARD_PASSWORD` | Hangfire dashboard password | Choose a strong password |

### Setting Environment Variables

#### Method 1: .env File (Docker Compose)

Create a `.env` file in the project root:

```bash
cp .env.example .env
# Edit .env with your actual values
```

#### Method 2: System Environment Variables

**Linux/Mac:**

```bash
export DATABASE_CONNECTION_STRING="Host=localhost;..."
export ANTHROPIC_API_KEY="sk-ant-..."
```

**Windows (PowerShell):**

```powershell
$env:DATABASE_CONNECTION_STRING="Host=localhost;..."
$env:ANTHROPIC_API_KEY="sk-ant-..."
```

**Windows (Command Prompt):**

```cmd
set DATABASE_CONNECTION_STRING=Host=localhost;...
set ANTHROPIC_API_KEY=sk-ant-...
```

---

## User Secrets (.NET)

User Secrets are the recommended approach for local development in .NET applications.

### What Are User Secrets?

- Stores secrets outside the project directory
- Never committed to source control
- Automatically loaded in Development environment
- Stored in user profile directory

### Manual User Secrets Management

#### Set a Secret

```bash
dotnet user-secrets set "OAuth:Google:ClientId" "your-client-id" \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

#### List All Secrets

```bash
dotnet user-secrets list \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

#### Remove a Secret

```bash
dotnet user-secrets remove "OAuth:Google:ClientId" \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

#### Clear All Secrets

```bash
dotnet user-secrets clear \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

### User Secrets Configuration Syntax

Use colon (`:`) to represent nested configuration:

```bash
# For this structure in appsettings.json:
# {
#   "OAuth": {
#     "Google": {
#       "ClientId": ""
#     }
#   }
# }

# Set the secret like this:
dotnet user-secrets set "OAuth:Google:ClientId" "value"
```

---

## Docker Configuration

### Docker Compose Setup

The project includes Docker Compose configuration for local development with PostgreSQL and Redis.

#### 1. Create .env File

```bash
cp .env.example .env
# Edit .env with your values
```

#### 2. Start Services

```bash
docker-compose up -d postgres redis
```

#### 3. Run Applications

Applications can read from the `.env` file when running locally:

```bash
# The .env file is automatically loaded by Docker Compose
dotnet run --project src/DailyLifeManager.Api
```

### Environment Variables in Docker

Docker Compose automatically loads `.env` files in the project root. Variables are available to containers defined in `docker-compose.yml`.

Example `docker-compose.yml` snippet:

```yaml
services:
  api:
    environment:
      - ConnectionStrings__DefaultConnection=${DATABASE_CONNECTION_STRING}
      - OAuth__Google__ClientId=${GOOGLE_CLIENT_ID}
      - OAuth__Google__ClientSecret=${GOOGLE_CLIENT_SECRET}
```

Note: .NET uses double underscore (`__`) in environment variables to represent colons (`:`) in configuration keys.

---

## Production Deployment

### Azure Deployment

#### Using Azure Key Vault (Recommended)

1. **Create Azure Key Vault:**

```bash
az keyvault create \
  --name dailylifemanager-kv \
  --resource-group dailylifemanager-rg \
  --location eastus
```

2. **Add Secrets to Key Vault:**

```bash
az keyvault secret set \
  --vault-name dailylifemanager-kv \
  --name "DatabaseConnectionString" \
  --value "Host=..."

az keyvault secret set \
  --vault-name dailylifemanager-kv \
  --name "AnthropicApiKey" \
  --value "sk-ant-..."
```

3. **Configure Managed Identity:**

```bash
# Enable managed identity for App Service
az webapp identity assign \
  --name dailylifemanager-api \
  --resource-group dailylifemanager-rg

# Grant access to Key Vault
az keyvault set-policy \
  --name dailylifemanager-kv \
  --object-id <managed-identity-id> \
  --secret-permissions get list
```

4. **Update Program.cs to Load from Key Vault:**

```csharp
builder.Configuration.AddAzureKeyVault(
    new Uri($"https://{builder.Configuration["KeyVaultName"]}.vault.azure.net/"),
    new DefaultAzureCredential());
```

#### Using App Service Configuration

Set environment variables directly in Azure App Service:

```bash
az webapp config appsettings set \
  --name dailylifemanager-api \
  --resource-group dailylifemanager-rg \
  --settings \
    ConnectionStrings__DefaultConnection="Host=..." \
    OAuth__Google__ClientId="..." \
    ANTHROPIC_API_KEY="sk-ant-..."
```

### AWS Deployment

#### Using AWS Secrets Manager (Recommended)

1. **Create Secrets:**

```bash
aws secretsmanager create-secret \
  --name dailylifemanager/production/database \
  --secret-string "Host=..."

aws secretsmanager create-secret \
  --name dailylifemanager/production/anthropic-api-key \
  --secret-string "sk-ant-..."
```

2. **Grant IAM Permissions:**

Create IAM policy to allow reading secrets:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": [
        "secretsmanager:GetSecretValue"
      ],
      "Resource": "arn:aws:secretsmanager:region:account:secret:dailylifemanager/*"
    }
  ]
}
```

3. **Load Secrets in Application:**

Install NuGet package:

```bash
dotnet add package Amazon.Extensions.Configuration.SystemsManager
```

Update Program.cs:

```csharp
builder.Configuration.AddSecretsManager(
    configurator: options =>
    {
        options.SecretFilter = entry => entry.Name.StartsWith("dailylifemanager/");
    });
```

### Kubernetes Deployment

Use Kubernetes Secrets for sensitive data:

```yaml
apiVersion: v1
kind: Secret
metadata:
  name: dailylifemanager-secrets
type: Opaque
stringData:
  database-connection-string: "Host=..."
  anthropic-api-key: "sk-ant-..."
```

Reference in deployment:

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: dailylifemanager-api
spec:
  template:
    spec:
      containers:
      - name: api
        env:
        - name: ConnectionStrings__DefaultConnection
          valueFrom:
            secretKeyRef:
              name: dailylifemanager-secrets
              key: database-connection-string
```

---

## Security Best Practices

### 1. Never Commit Secrets

- Never commit `.env`, `appsettings.Development.json`, or `secrets.json`
- Always use `.env.example` as a template (with fake values)
- Review `.gitignore` to ensure secrets are excluded

### 2. Use Different Secrets Per Environment

- Development secrets should differ from production
- Rotate secrets when team members leave
- Use separate OAuth apps for dev/staging/prod

### 3. Rotate Secrets Regularly

**Recommended Rotation Schedule:**

| Secret Type | Rotation Frequency |
|-------------|-------------------|
| Database passwords | Every 90 days |
| API keys | Every 180 days |
| Encryption keys | Annually |
| OAuth secrets | Annually or on breach |

### 4. Least Privilege Access

- Grant minimum necessary permissions
- Use separate database users for different services
- Restrict API key scopes

### 5. Encrypt Secrets at Rest

- Use Azure Key Vault / AWS Secrets Manager in production
- Enable encryption for secret storage
- Use managed identities instead of access keys when possible

### 6. Audit Secret Access

- Enable audit logging for secret access
- Monitor for unusual access patterns
- Review access logs regularly

### 7. Secret Validation

Add validation in your application startup:

```csharp
var requiredSecrets = new[]
{
    "ConnectionStrings:DefaultConnection",
    "OAuth:Google:ClientId",
    "Encryption:Key"
};

foreach (var secret in requiredSecrets)
{
    if (string.IsNullOrEmpty(builder.Configuration[secret]))
    {
        throw new InvalidOperationException($"Required configuration '{secret}' is missing");
    }
}
```

---

## Troubleshooting

### Common Issues

#### 1. "Connection string not configured" Error

**Symptoms:** Application crashes on startup with database connection error.

**Solutions:**

```bash
# Verify User Secrets are set
dotnet user-secrets list --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# Check environment variables
echo $DATABASE_CONNECTION_STRING  # Linux/Mac
echo %DATABASE_CONNECTION_STRING%  # Windows CMD
$env:DATABASE_CONNECTION_STRING    # Windows PowerShell

# Ensure appsettings.json has the correct structure
# ConnectionStrings:DefaultConnection should exist (even if empty)
```

#### 2. User Secrets Not Loading

**Symptoms:** Secrets set via `dotnet user-secrets` are not being read.

**Solutions:**

```bash
# Verify UserSecretsId exists in .csproj
grep UserSecretsId src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# If missing, initialize:
dotnet user-secrets init --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj

# Verify environment is Development
echo $ASPNETCORE_ENVIRONMENT  # Should be "Development"
```

#### 3. OAuth Redirect URI Mismatch

**Symptoms:** OAuth authentication fails with redirect URI error.

**Solutions:**

- Ensure redirect URI in Google/Todoist console matches your configuration
- For local dev: `https://localhost:5001/api/auth/google/callback`
- For production: `https://yourdomain.com/api/auth/google/callback`
- Check that configuration value matches exactly (including trailing slash)

#### 4. Environment Variables Not Loading from .env

**Symptoms:** Docker Compose or application not reading `.env` file.

**Solutions:**

```bash
# Ensure .env file is in project root (same directory as docker-compose.yml)
ls -la .env

# Check file format (no spaces around =)
# Correct:   KEY=value
# Incorrect: KEY = value

# Verify Docker Compose can read it
docker-compose config
```

#### 5. Invalid Encryption Key

**Symptoms:** Application crashes with encryption-related errors.

**Solutions:**

```bash
# Generate a proper 256-bit key
openssl rand -base64 32

# Set it in User Secrets
dotnet user-secrets set "Encryption:Key" "$(openssl rand -base64 32)" \
  --project src/DailyLifeManager.Api/DailyLifeManager.Api.csproj
```

### Configuration Debugging

Enable detailed configuration logging:

```csharp
// In Program.cs (Development only)
if (app.Environment.IsDevelopment())
{
    var config = app.Configuration.AsEnumerable();
    foreach (var item in config)
    {
        // WARNING: This will log secrets - remove after debugging
        Log.Debug("Config: {Key} = {Value}", item.Key, item.Value);
    }
}
```

---

## Additional Resources

### Official Documentation

- [.NET User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets)
- [.NET Configuration](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/)
- [Azure Key Vault](https://learn.microsoft.com/en-us/azure/key-vault/)
- [AWS Secrets Manager](https://docs.aws.amazon.com/secretsmanager/)

### OAuth Provider Setup Guides

- [Google OAuth Setup](https://developers.google.com/identity/protocols/oauth2)
- [Todoist OAuth Setup](https://developer.todoist.com/guides/#oauth)

### API Key Acquisition

- [Anthropic Console](https://console.anthropic.com/)
- [OpenAI API Keys](https://platform.openai.com/api-keys)

---

## Support

For issues or questions:

1. Check this configuration guide
2. Review [Troubleshooting](#troubleshooting) section
3. Check application logs in `logs/` directory
4. Open an issue on GitHub

---

**Last Updated:** 2025-10-21
