#!/bin/bash

# ============================================================================
# Daily Life Manager - Initialize User Secrets Script (Bash)
# ============================================================================
# This script initializes .NET User Secrets for local development
# Run this after cloning the repository
# ============================================================================

set -e

echo "============================================================================"
echo "Daily Life Manager - User Secrets Initialization"
echo "============================================================================"
echo ""

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
NC='\033[0m' # No Color

# Project paths
API_PROJECT="src/DailyLifeManager.Api/DailyLifeManager.Api.csproj"
SCHEDULER_PROJECT="src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj"

# Function to read secret value
read_secret() {
    local prompt=$1
    local default=$2
    local secret_value
    
    if [ -n "$default" ]; then
        read -p "$prompt [$default]: " secret_value
        echo "${secret_value:-$default}"
    else
        read -p "$prompt: " secret_value
        echo "$secret_value"
    fi
}

# Function to read password (hidden input)
read_password() {
    local prompt=$1
    local password
    
    read -s -p "$prompt: " password
    echo ""
    echo "$password"
}

# Function to generate encryption key
generate_encryption_key() {
    openssl rand -base64 32
}

# Function to generate JWT secret
generate_jwt_secret() {
    openssl rand -base64 64
}

echo "This script will help you configure secrets for local development."
echo "Press Enter to use default values (shown in brackets)."
echo ""

# Ask if user wants to generate encryption keys
echo -e "${YELLOW}Do you want to auto-generate encryption keys? (recommended) [y/n]${NC}"
read -p "> " generate_keys

if [[ "$generate_keys" =~ ^[Yy]$ ]]; then
    ENCRYPTION_KEY=$(generate_encryption_key)
    JWT_SECRET=$(generate_jwt_secret)
    echo -e "${GREEN}Generated encryption keys automatically.${NC}"
else
    ENCRYPTION_KEY=$(read_secret "Enter Encryption Key (Base64, 32 bytes)" "")
    JWT_SECRET=$(read_secret "Enter JWT Secret (Base64)" "")
fi

echo ""
echo "============================================================================"
echo "Database Configuration"
echo "============================================================================"
DB_HOST=$(read_secret "PostgreSQL Host" "localhost")
DB_PORT=$(read_secret "PostgreSQL Port" "5432")
DB_NAME=$(read_secret "Database Name" "dailylifemanager")
DB_USER=$(read_secret "Database Username" "dailylifemanager")
DB_PASSWORD=$(read_password "Database Password")

DATABASE_CONNECTION_STRING="Host=$DB_HOST;Port=$DB_PORT;Database=$DB_NAME;Username=$DB_USER;Password=$DB_PASSWORD"

echo ""
REDIS_CONNECTION_STRING=$(read_secret "Redis Connection String" "localhost:6379")

echo ""
echo "============================================================================"
echo "AI Service API Keys"
echo "============================================================================"
ANTHROPIC_API_KEY=$(read_secret "Anthropic API Key" "")
OPENAI_API_KEY=$(read_secret "OpenAI API Key" "")

echo ""
echo "============================================================================"
echo "Google OAuth Configuration"
echo "============================================================================"
GOOGLE_CLIENT_ID=$(read_secret "Google Client ID" "")
GOOGLE_CLIENT_SECRET=$(read_password "Google Client Secret")

echo ""
echo "============================================================================"
echo "Todoist OAuth Configuration"
echo "============================================================================"
TODOIST_CLIENT_ID=$(read_secret "Todoist Client ID" "")
TODOIST_CLIENT_SECRET=$(read_password "Todoist Client Secret")

echo ""
echo "============================================================================"
echo "Hangfire Dashboard Authentication"
echo "============================================================================"
HANGFIRE_USERNAME=$(read_secret "Hangfire Dashboard Username" "admin")
HANGFIRE_PASSWORD=$(read_password "Hangfire Dashboard Password")

echo ""
echo "============================================================================"
echo "Setting User Secrets for API Project"
echo "============================================================================"

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "$DATABASE_CONNECTION_STRING" --project "$API_PROJECT"
dotnet user-secrets set "Encryption:Key" "$ENCRYPTION_KEY" --project "$API_PROJECT"
dotnet user-secrets set "OAuth:Google:ClientId" "$GOOGLE_CLIENT_ID" --project "$API_PROJECT"
dotnet user-secrets set "OAuth:Google:ClientSecret" "$GOOGLE_CLIENT_SECRET" --project "$API_PROJECT"
dotnet user-secrets set "OAuth:Todoist:ClientId" "$TODOIST_CLIENT_ID" --project "$API_PROJECT"
dotnet user-secrets set "OAuth:Todoist:ClientSecret" "$TODOIST_CLIENT_SECRET" --project "$API_PROJECT"

echo -e "${GREEN}API secrets configured successfully!${NC}"

echo ""
echo "============================================================================"
echo "Setting User Secrets for Scheduler Project"
echo "============================================================================"

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "$DATABASE_CONNECTION_STRING" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "ConnectionStrings:Redis" "$REDIS_CONNECTION_STRING" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "Encryption:Key" "$ENCRYPTION_KEY" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "Anthropic:ApiKey" "$ANTHROPIC_API_KEY" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "OpenAI:ApiKey" "$OPENAI_API_KEY" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "OAuth:Google:ClientId" "$GOOGLE_CLIENT_ID" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "OAuth:Google:ClientSecret" "$GOOGLE_CLIENT_SECRET" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "OAuth:Todoist:ClientId" "$TODOIST_CLIENT_ID" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "OAuth:Todoist:ClientSecret" "$TODOIST_CLIENT_SECRET" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "Hangfire:Dashboard:Username" "$HANGFIRE_USERNAME" --project "$SCHEDULER_PROJECT"
dotnet user-secrets set "Hangfire:Dashboard:Password" "$HANGFIRE_PASSWORD" --project "$SCHEDULER_PROJECT"

echo -e "${GREEN}Scheduler secrets configured successfully!${NC}"

echo ""
echo "============================================================================"
echo "User Secrets Initialization Complete!"
echo "============================================================================"
echo ""
echo "Your secrets have been stored securely in:"
echo "  - ~/.microsoft/usersecrets/<user-secrets-id>/secrets.json"
echo ""
echo "To view configured secrets:"
echo "  dotnet user-secrets list --project $API_PROJECT"
echo "  dotnet user-secrets list --project $SCHEDULER_PROJECT"
echo ""
echo "To update a secret later:"
echo "  dotnet user-secrets set \"<key>\" \"<value>\" --project <project-path>"
echo ""
echo -e "${GREEN}You're all set for local development!${NC}"
echo ""
