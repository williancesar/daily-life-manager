#!/bin/bash

# ============================================================================
# Daily Life Manager - Configuration Verification Script
# ============================================================================
# This script verifies that the configuration system is properly set up
# ============================================================================

set -e

echo "============================================================================"
echo "Daily Life Manager - Configuration Verification"
echo "============================================================================"
echo ""

# Colors
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
RED='\033[0;31m'
NC='\033[0m' # No Color

API_PROJECT="src/DailyLifeManager.Api/DailyLifeManager.Api.csproj"
SCHEDULER_PROJECT="src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj"

ERRORS=0
WARNINGS=0

# Function to check file exists
check_file() {
    if [ -f "$1" ]; then
        echo -e "${GREEN}✓${NC} $1 exists"
        return 0
    else
        echo -e "${RED}✗${NC} $1 NOT FOUND"
        ((ERRORS++))
        return 1
    fi
}

# Function to check file is gitignored
check_gitignored() {
    if git check-ignore -q "$1" 2>/dev/null; then
        echo -e "${GREEN}✓${NC} $1 is gitignored"
        return 0
    else
        echo -e "${YELLOW}⚠${NC} $1 is NOT gitignored"
        ((WARNINGS++))
        return 1
    fi
}

# Function to check UserSecretsId
check_usersecrets_id() {
    if grep -q "UserSecretsId" "$1"; then
        echo -e "${GREEN}✓${NC} UserSecretsId found in $1"
        return 0
    else
        echo -e "${RED}✗${NC} UserSecretsId NOT found in $1"
        ((ERRORS++))
        return 1
    fi
}

echo "Checking Configuration Files..."
echo "-----------------------------------"
check_file ".env.example"
check_file ".env.development.example"
check_file ".env.production.example"
check_file "CONFIGURATION.md"
check_file "docs/SECRETS_SETUP.md"
check_file "docs/CONFIGURATION_REFERENCE.md"
check_file "scripts/init-secrets.sh"
check_file "scripts/init-secrets.ps1"
echo ""

echo "Checking appsettings.json Files..."
echo "-----------------------------------"
check_file "src/DailyLifeManager.Api/appsettings.json"
check_file "src/DailyLifeManager.Scheduler/appsettings.json"
echo ""

echo "Checking .gitignore Protection..."
echo "-----------------------------------"
if [ -f ".env" ]; then
    check_gitignored ".env"
fi
check_gitignored "src/DailyLifeManager.Api/appsettings.Development.json"
check_gitignored "src/DailyLifeManager.Scheduler/appsettings.Development.json"
check_gitignored "credentials.json"
check_gitignored "token.json"
echo ""

echo "Checking User Secrets Configuration..."
echo "-----------------------------------"
check_usersecrets_id "$API_PROJECT"
check_usersecrets_id "$SCHEDULER_PROJECT"
echo ""

echo "Checking User Secrets Are Set..."
echo "-----------------------------------"

# Check API secrets
echo "API Project Secrets:"
API_SECRETS=$(dotnet user-secrets list --project "$API_PROJECT" 2>/dev/null | wc -l)
if [ "$API_SECRETS" -gt 0 ]; then
    echo -e "${GREEN}✓${NC} $API_SECRETS secrets configured for API project"
else
    echo -e "${YELLOW}⚠${NC} No secrets configured for API project (run ./scripts/init-secrets.sh)"
    ((WARNINGS++))
fi

# Check Scheduler secrets
echo "Scheduler Project Secrets:"
SCHEDULER_SECRETS=$(dotnet user-secrets list --project "$SCHEDULER_PROJECT" 2>/dev/null | wc -l)
if [ "$SCHEDULER_SECRETS" -gt 0 ]; then
    echo -e "${GREEN}✓${NC} $SCHEDULER_SECRETS secrets configured for Scheduler project"
else
    echo -e "${YELLOW}⚠${NC} No secrets configured for Scheduler project (run ./scripts/init-secrets.sh)"
    ((WARNINGS++))
fi
echo ""

echo "Checking Script Permissions..."
echo "-----------------------------------"
if [ -x "scripts/init-secrets.sh" ]; then
    echo -e "${GREEN}✓${NC} init-secrets.sh is executable"
else
    echo -e "${YELLOW}⚠${NC} init-secrets.sh is not executable (run: chmod +x scripts/init-secrets.sh)"
    ((WARNINGS++))
fi
echo ""

echo "============================================================================"
echo "Verification Summary"
echo "============================================================================"
if [ $ERRORS -eq 0 ] && [ $WARNINGS -eq 0 ]; then
    echo -e "${GREEN}✓ Configuration system is properly set up!${NC}"
    echo ""
    echo "Next steps:"
    echo "  1. If you haven't configured secrets yet, run: ./scripts/init-secrets.sh"
    echo "  2. Read CONFIGURATION.md for complete documentation"
    echo "  3. Start developing: dotnet run --project src/DailyLifeManager.Api"
elif [ $ERRORS -eq 0 ]; then
    echo -e "${YELLOW}⚠ Configuration system is set up with $WARNINGS warning(s)${NC}"
    echo ""
    echo "Please review the warnings above and take action if needed."
else
    echo -e "${RED}✗ Configuration system has $ERRORS error(s) and $WARNINGS warning(s)${NC}"
    echo ""
    echo "Please fix the errors above before proceeding."
    exit 1
fi
echo ""
