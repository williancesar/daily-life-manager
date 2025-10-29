# ============================================================================
# Daily Life Manager - Initialize User Secrets Script (PowerShell)
# ============================================================================
# This script initializes .NET User Secrets for local development
# Run this after cloning the repository
# Usage: .\scripts\init-secrets.ps1
# ============================================================================

param(
    [switch]$AutoGenerate = $false
)

$ErrorActionPreference = "Stop"

Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "Daily Life Manager - User Secrets Initialization" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host ""

# Project paths
$apiProject = "src/DailyLifeManager.Api/DailyLifeManager.Api.csproj"
$schedulerProject = "src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj"

# Function to read secret value
function Read-SecretValue {
    param(
        [string]$Prompt,
        [string]$Default = ""
    )
    
    if ($Default) {
        $value = Read-Host "$Prompt [$Default]"
        if ([string]::IsNullOrWhiteSpace($value)) {
            return $Default
        }
        return $value
    }
    else {
        return Read-Host $Prompt
    }
}

# Function to read password (hidden input)
function Read-SecretPassword {
    param(
        [string]$Prompt
    )
    
    $securePassword = Read-Host $Prompt -AsSecureString
    $BSTR = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    $password = [System.Runtime.InteropServices.Marshal]::PtrToStringAuto($BSTR)
    [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($BSTR)
    return $password
}

# Function to generate encryption key
function New-EncryptionKey {
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    return [Convert]::ToBase64String($bytes)
}

# Function to generate JWT secret
function New-JwtSecret {
    $bytes = New-Object byte[] 64
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    return [Convert]::ToBase64String($bytes)
}

Write-Host "This script will help you configure secrets for local development." -ForegroundColor Yellow
Write-Host "Press Enter to use default values (shown in brackets)." -ForegroundColor Yellow
Write-Host ""

# Ask if user wants to generate encryption keys
$generateKeys = Read-Host "Do you want to auto-generate encryption keys? (recommended) [y/n]"

if ($generateKeys -match "^[Yy]") {
    $encryptionKey = New-EncryptionKey
    $jwtSecret = New-JwtSecret
    Write-Host "Generated encryption keys automatically." -ForegroundColor Green
}
else {
    $encryptionKey = Read-SecretValue "Enter Encryption Key (Base64, 32 bytes)"
    $jwtSecret = Read-SecretValue "Enter JWT Secret (Base64)"
}

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "Database Configuration" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan
$dbHost = Read-SecretValue "PostgreSQL Host" "localhost"
$dbPort = Read-SecretValue "PostgreSQL Port" "5432"
$dbName = Read-SecretValue "Database Name" "dailylifemanager"
$dbUser = Read-SecretValue "Database Username" "dailylifemanager"
$dbPassword = Read-SecretPassword "Database Password"

$databaseConnectionString = "Host=$dbHost;Port=$dbPort;Database=$dbName;Username=$dbUser;Password=$dbPassword"

Write-Host ""
$redisConnectionString = Read-SecretValue "Redis Connection String" "localhost:6379"

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "AI Service API Keys" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan
$anthropicApiKey = Read-SecretValue "Anthropic API Key" ""
$openaiApiKey = Read-SecretValue "OpenAI API Key" ""

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "Google OAuth Configuration" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan
$googleClientId = Read-SecretValue "Google Client ID" ""
$googleClientSecret = Read-SecretPassword "Google Client Secret"

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "Todoist OAuth Configuration" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan
$todoistClientId = Read-SecretValue "Todoist Client ID" ""
$todoistClientSecret = Read-SecretPassword "Todoist Client Secret"

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "Hangfire Dashboard Authentication" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan
$hangfireUsername = Read-SecretValue "Hangfire Dashboard Username" "admin"
$hangfirePassword = Read-SecretPassword "Hangfire Dashboard Password"

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "Setting User Secrets for API Project" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan

dotnet user-secrets set "ConnectionStrings:DefaultConnection" $databaseConnectionString --project $apiProject
dotnet user-secrets set "Encryption:Key" $encryptionKey --project $apiProject
dotnet user-secrets set "OAuth:Google:ClientId" $googleClientId --project $apiProject
dotnet user-secrets set "OAuth:Google:ClientSecret" $googleClientSecret --project $apiProject
dotnet user-secrets set "OAuth:Todoist:ClientId" $todoistClientId --project $apiProject
dotnet user-secrets set "OAuth:Todoist:ClientSecret" $todoistClientSecret --project $apiProject

Write-Host "API secrets configured successfully!" -ForegroundColor Green

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "Setting User Secrets for Scheduler Project" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan

dotnet user-secrets set "ConnectionStrings:DefaultConnection" $databaseConnectionString --project $schedulerProject
dotnet user-secrets set "ConnectionStrings:Redis" $redisConnectionString --project $schedulerProject
dotnet user-secrets set "Encryption:Key" $encryptionKey --project $schedulerProject
dotnet user-secrets set "Anthropic:ApiKey" $anthropicApiKey --project $schedulerProject
dotnet user-secrets set "OpenAI:ApiKey" $openaiApiKey --project $schedulerProject
dotnet user-secrets set "OAuth:Google:ClientId" $googleClientId --project $schedulerProject
dotnet user-secrets set "OAuth:Google:ClientSecret" $googleClientSecret --project $schedulerProject
dotnet user-secrets set "OAuth:Todoist:ClientId" $todoistClientId --project $schedulerProject
dotnet user-secrets set "OAuth:Todoist:ClientSecret" $todoistClientSecret --project $schedulerProject
dotnet user-secrets set "Hangfire:Dashboard:Username" $hangfireUsername --project $schedulerProject
dotnet user-secrets set "Hangfire:Dashboard:Password" $hangfirePassword --project $schedulerProject

Write-Host "Scheduler secrets configured successfully!" -ForegroundColor Green

Write-Host ""
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host "User Secrets Initialization Complete!" -ForegroundColor Cyan
Write-Host "============================================================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "Your secrets have been stored securely in:" -ForegroundColor Yellow
Write-Host "  - %APPDATA%\Microsoft\UserSecrets\<user-secrets-id>\secrets.json" -ForegroundColor Yellow
Write-Host ""
Write-Host "To view configured secrets:" -ForegroundColor Yellow
Write-Host "  dotnet user-secrets list --project $apiProject" -ForegroundColor White
Write-Host "  dotnet user-secrets list --project $schedulerProject" -ForegroundColor White
Write-Host ""
Write-Host "To update a secret later:" -ForegroundColor Yellow
Write-Host "  dotnet user-secrets set `"<key>`" `"<value>`" --project <project-path>" -ForegroundColor White
Write-Host ""
Write-Host "You're all set for local development!" -ForegroundColor Green
Write-Host ""
