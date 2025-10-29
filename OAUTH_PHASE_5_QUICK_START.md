# OAuth 2.0 Phase 5: Plugin Integration - Quick Start Guide

## What Changed?
Plugins now use centralized OAuth 2.0 authentication with automatic token injection instead of manual credential files.

## Before vs After

### Before (Phases 1-4)
```
User → OAuth Flow → Token stored in DB
Plugin → Manual credential files → Google APIs SDK
```

### After (Phase 5)
```
User → OAuth Flow → Token stored in DB
Plugin → AuthenticatedHttpClientFactory → OAuthTokenHandler → REST API
                                           ↑
                                    Auto token injection
```

## Quick Start

### 1. Prerequisites
- Phases 1-4 complete (OAuth endpoints, token management)
- User has authenticated via OAuth flow
- Valid OAuth tokens in database

### 2. Testing the Implementation

#### Test Gmail Plugin
```bash
# Ensure user has authenticated with Google (Gmail + Calendar scopes)
curl -X GET "http://localhost:5000/api/oauth/status/google" \
  -H "X-User-Id: {your-user-id}"

# Should return: {"isAuthenticated": true, "scopes": [...]}
```

#### Test Calendar Plugin
```bash
# Same authentication as Gmail (Google provider)
# Calendar scopes should be included in OAuth token
```

#### Test Todoist Plugin
```bash
# Ensure user has authenticated with Todoist
curl -X GET "http://localhost:5000/api/oauth/status/todoist" \
  -H "X-User-Id: {your-user-id}"
```

### 3. Trigger Daily Todo Generation
```bash
# This will use all three plugins with OAuth authentication
curl -X POST "http://localhost:5000/api/daily-todo/generate" \
  -H "X-User-Id: {your-user-id}" \
  -H "Content-Type: application/json"
```

### 4. Monitor Token Refresh
Check logs for token refresh activity:
```
[Information] Refreshing token for user {UserId}, provider {Provider}
[Information] Successfully refreshed token for user {UserId}, provider {Provider}
```

### 5. Verify Token Injection
Check logs for HTTP requests:
```
[Debug] Added OAuth token to request: GET https://www.googleapis.com/gmail/v1/users/me/messages
[Debug] Added OAuth token to request: GET https://www.googleapis.com/calendar/v3/calendars/primary/events
[Debug] Added OAuth token to request: POST https://api.todoist.com/rest/v2/tasks
```

## Configuration Updates

### Remove Old Configuration
Delete or comment out these sections in `appsettings.json`:

```json
{
  "Plugins": {
    "Gmail": {
      // REMOVE: "CredentialsPath": "./credentials/gmail-credentials.json",
      // REMOVE: "TokenPath": "./tokens/gmail-token.json",
      // REMOVE: "ApplicationName": "Daily Life Manager"
    },
    "GoogleCalendar": {
      // REMOVE: "CredentialsPath": "./credentials/calendar-credentials.json",
      // REMOVE: "TokenPath": "./tokens/calendar-token.json",
      // REMOVE: "ApplicationName": "Daily Life Manager"
    },
    "Todoist": {
      // REMOVE: "ApiToken": "your-todoist-token"
      // Keep these:
      "BaseUrl": "https://api.todoist.com/rest/v2/",
      "TimeoutSeconds": 30
    }
  }
}
```

### Required OAuth Configuration
Ensure these are configured in `appsettings.json`:

```json
{
  "OAuth": {
    "Google": {
      "ClientId": "your-google-client-id",
      "ClientSecret": "your-google-client-secret",
      "RedirectUri": "http://localhost:5000/oauth/callback",
      "Scopes": [
        "https://www.googleapis.com/auth/gmail.readonly",
        "https://www.googleapis.com/auth/calendar.readonly"
      ]
    },
    "Todoist": {
      "ClientId": "your-todoist-client-id",
      "ClientSecret": "your-todoist-client-secret",
      "RedirectUri": "http://localhost:5000/oauth/callback",
      "Scopes": ["data:read_write"]
    }
  },
  "Encryption": {
    "Key": "your-32-character-encryption-key-here-",
    "IV": "your-16-char-iv"
  }
}
```

## Common Issues & Solutions

### Issue 1: "No valid OAuth token available"
**Cause:** User hasn't authenticated or token expired without refresh token

**Solution:**
```bash
# Re-authenticate user
curl -X GET "http://localhost:5000/api/oauth/authorize/google?userId={userId}"
# Follow redirect and complete OAuth flow
```

### Issue 2: "401 Unauthorized" after token injection
**Cause:** Token scopes insufficient or token revoked

**Solution:**
```bash
# Check token status
curl -X GET "http://localhost:5000/api/oauth/status/google" \
  -H "X-User-Id: {userId}"

# If invalid, re-authenticate with correct scopes
```

### Issue 3: "Failed to decrypt access token"
**Cause:** Encryption key changed or corrupted token data

**Solution:**
```bash
# Delete tokens and re-authenticate
curl -X DELETE "http://localhost:5000/api/oauth/revoke/google" \
  -H "X-User-Id: {userId}"

# Then re-authenticate
curl -X GET "http://localhost:5000/api/oauth/authorize/google?userId={userId}"
```

### Issue 4: Plugins not registered for user
**Cause:** DailyTodoOrchestrator not passing userId correctly

**Solution:**
- Check orchestrator logs for "Registering user-specific plugins for user {UserId}"
- Verify userId is passed to `GenerateDailyTodoListAsync`

## Debugging Tips

### 1. Enable Detailed Logging
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "DailyLifeManager.Infrastructure.Auth": "Debug",
      "DailyLifeManager.Agent.Http": "Debug",
      "DailyLifeManager.Agent.Plugins": "Debug"
    }
  }
}
```

### 2. Check Database Tokens
```sql
SELECT
    user_id,
    provider,
    token_expiry,
    is_valid,
    last_refreshed_at,
    refresh_count,
    last_error
FROM oauth_tokens
WHERE user_id = '{your-user-id}';
```

### 3. Monitor HTTP Requests
Use a proxy like Fiddler or Wireshark to inspect:
- Authorization headers being sent
- API response codes
- Token refresh requests

### 4. Verify Token Manager
```bash
# Check if token manager is working
curl -X POST "http://localhost:5000/api/oauth/test-token-manager" \
  -H "X-User-Id: {userId}" \
  -H "Content-Type: application/json" \
  -d '{"provider": "Google"}'
```

## Testing Checklist

- [ ] User can authenticate with Google
- [ ] User can authenticate with Todoist
- [ ] Gmail plugin fetches emails with OAuth token
- [ ] Calendar plugin fetches events with OAuth token
- [ ] Todoist plugin creates tasks with OAuth token
- [ ] Token auto-refreshes when expired
- [ ] 401 responses trigger token refresh
- [ ] Multiple users can use plugins simultaneously
- [ ] Token revocation works correctly
- [ ] Logs show token injection and refresh

## Performance Monitoring

### Key Metrics to Track
1. **Token refresh rate**: How often tokens are refreshed
2. **401 retry rate**: How often requests need retry after token refresh
3. **API latency**: Time for plugin API calls
4. **Token expiration rate**: How often tokens expire

### Recommended Monitoring
```csharp
// Add metrics to OAuthTokenHandler
private static readonly Counter TokenRefreshCounter =
    Metrics.CreateCounter("oauth_token_refreshes_total", "Total token refreshes");

private static readonly Histogram ApiLatency =
    Metrics.CreateHistogram("oauth_api_latency_seconds", "API call latency");
```

## Migration Path for Existing Users

### Step 1: Backup Existing Tokens
```bash
# If using old credential files, back them up
cp credentials/* /backup/credentials/
cp tokens/* /backup/tokens/
```

### Step 2: Migrate to OAuth
```bash
# For each user, authenticate via OAuth
curl -X GET "http://localhost:5000/api/oauth/authorize/google?userId={userId}"
curl -X GET "http://localhost:5000/api/oauth/authorize/todoist?userId={userId}"
```

### Step 3: Verify Migration
```bash
# Check OAuth status for each provider
curl -X GET "http://localhost:5000/api/oauth/status/google" -H "X-User-Id: {userId}"
curl -X GET "http://localhost:5000/api/oauth/status/todoist" -H "X-User-Id: {userId}"
```

### Step 4: Test Plugins
```bash
# Generate daily todo list to test all plugins
curl -X POST "http://localhost:5000/api/daily-todo/generate" \
  -H "X-User-Id: {userId}"
```

### Step 5: Clean Up
```bash
# Remove old credential files (after verifying OAuth works)
rm -rf credentials/
rm -rf tokens/
```

## Next Steps

1. **Add Unit Tests**: See test examples in `/tests/` directory
2. **Add Monitoring**: Implement metrics for token refresh and API calls
3. **Add Caching**: Cache API responses to reduce token usage
4. **Add Rate Limiting**: Implement rate limiting to avoid API quota issues
5. **Add Circuit Breaker**: Protect against cascading failures

## Support

For issues or questions:
1. Check logs for detailed error messages
2. Verify OAuth configuration
3. Test token status via API endpoints
4. Review this guide and main documentation

## Related Documentation
- Full Implementation Summary: `/OAUTH_PHASE_5_IMPLEMENTATION_SUMMARY.md`
- OAuth Architecture: `/docs/architecture/OAUTH_ARCHITECTURE.md`
- OAuth API Endpoints: See Phase 3 documentation
