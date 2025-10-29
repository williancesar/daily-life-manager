# OAuth 2.0 Phase 5: Plugin Integration - Implementation Summary

## Overview
Phase 5 successfully migrated all Daily Life Manager plugins from manual OAuth initialization to a centralized authenticated HTTP client pattern with automatic token injection and refresh.

## Completed: 2025-10-20

## Key Changes

### 1. OAuth Token Handler (DelegatingHandler)
**File:** `/src/DailyLifeManager.Infrastructure/Auth/OAuthTokenHandler.cs`

**Purpose:** HTTP message handler that automatically injects OAuth access tokens into requests and handles token refresh.

**Features:**
- Automatic OAuth token injection via Authorization header
- Token refresh on 401 Unauthorized responses
- Request cloning for retry scenarios
- Comprehensive error handling (401, 403, 429)
- Logging for debugging and monitoring

**Usage:**
```csharp
var handler = new OAuthTokenHandler(tokenManager, logger);
handler.Configure(userId, OAuthProvider.Google);
var httpClient = new HttpClient(handler);
```

### 2. Authenticated HTTP Client Factory
**File:** `/src/DailyLifeManager.Agent/Http/AuthenticatedHttpClientFactory.cs`

**Purpose:** Factory for creating pre-configured HTTP clients with OAuth token injection for different providers.

**Methods:**
- `CreateGoogleClient(Guid userId)` - For Gmail and Calendar APIs
- `CreateTodoistClient(Guid userId)` - For Todoist API
- `CreateOutlookClient(Guid userId)` - For Microsoft Graph API
- `CreateSlackClient(Guid userId)` - For Slack API
- `CreateClient(Guid userId, OAuthProvider provider)` - Generic method

**Configuration:**
- Base URLs configured per provider
- Default timeout: 30 seconds
- Automatic Bearer token injection
- Scoped service creation for ITokenManager

### 3. GmailPlugin Migration
**File:** `/src/DailyLifeManager.Agent/Plugins/GmailPlugin.cs`

**Changes:**
- Removed Google.Apis.Gmail dependency
- Migrated to Gmail REST API v1
- Uses AuthenticatedHttpClientFactory
- Implements IDisposable for HttpClient cleanup

**Before:**
```csharp
var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(...);
_gmailService = new GmailService(new BaseClientService.Initializer {
    HttpClientInitializer = credential
});
```

**After:**
```csharp
public GmailPlugin(ILogger<GmailPlugin> logger,
                   AuthenticatedHttpClientFactory clientFactory,
                   Guid userId)
{
    _httpClient = clientFactory.CreateGoogleClient(userId);
}
```

**REST API Endpoints:**
- List messages: `GET gmail/v1/users/me/messages?q={query}&maxResults={max}`
- Get message: `GET gmail/v1/users/me/messages/{id}?format=full`

### 4. GoogleCalendarPlugin Migration
**File:** `/src/DailyLifeManager.Agent/Plugins/GoogleCalendarPlugin.cs`

**Changes:**
- Removed Google.Apis.Calendar dependency
- Migrated to Google Calendar REST API v3
- Uses AuthenticatedHttpClientFactory
- Implements IDisposable for HttpClient cleanup

**REST API Endpoints:**
- List events: `GET calendar/v3/calendars/primary/events?timeMin={min}&timeMax={max}&singleEvents=true&orderBy=startTime`

**Features:**
- Handles all-day events vs timed events
- Parses attendees and organizer information
- Supports event recurrence with singleEvents=true

### 5. TodoistPlugin Update
**File:** `/src/DailyLifeManager.Agent/Plugins/TodoistPlugin.cs`

**Changes:**
- Removed manual API token configuration
- Uses AuthenticatedHttpClientFactory instead
- OAuth token now managed centrally
- Implements IDisposable for HttpClient cleanup

**Before:**
```csharp
_httpClient.DefaultRequestHeaders.Authorization =
    new AuthenticationHeaderValue("Bearer", _options.ApiToken);
```

**After:**
```csharp
public TodoistPlugin(ILogger<TodoistPlugin> logger,
                     AuthenticatedHttpClientFactory clientFactory,
                     Guid userId)
{
    _httpClient = clientFactory.CreateTodoistClient(userId);
}
```

### 6. DailyTodoOrchestrator Update
**File:** `/src/DailyLifeManager.Agent/Services/DailyTodoOrchestrator.cs`

**Changes:**
- Added AuthenticatedHttpClientFactory dependency
- Added `RegisterPluginsWithKernelAsync` method
- Creates user-specific plugin instances before workflow execution
- Clears and re-registers plugins for each user

**Plugin Registration Flow:**
```csharp
private async Task RegisterPluginsWithKernelAsync(Guid userId, ...)
{
    // Clear existing plugins
    _claudeAgent.ClearPlugins();

    // Create user-specific plugins
    var gmailPlugin = new GmailPlugin(logger, _httpClientFactory, userId);
    _claudeAgent.RegisterPlugin(gmailPlugin, "Gmail");

    var calendarPlugin = new GoogleCalendarPlugin(logger, _httpClientFactory, userId);
    _claudeAgent.RegisterPlugin(calendarPlugin, "GoogleCalendar");

    var todoistPlugin = new TodoistPlugin(logger, _httpClientFactory, userId);
    _claudeAgent.RegisterPlugin(todoistPlugin, "Todoist");
}
```

### 7. ClaudeAgent API Enhancement
**File:** `/src/DailyLifeManager.Agent/Agents/ClaudeAgent.cs`

**New Methods:**
- `ClearPlugins()` - Removes all registered plugins from kernel
- `RegisterPlugin(object plugin, string pluginName)` - Registers a plugin dynamically

**Purpose:** Enables dynamic, per-user plugin registration at runtime instead of static singleton registration.

### 8. Dependency Injection Updates
**File:** `/src/DailyLifeManager.Agent/Configuration/AgentServiceExtensions.cs`

**Changes:**
- Removed `AddDailyLifeManagerPlugins()` call (no longer needed)
- Added `AuthenticatedHttpClientFactory` as singleton
- Removed plugin singleton registrations
- Updated kernel creation (plugins registered dynamically)
- Removed validation for Gmail/Calendar credential files

**Before:**
```csharp
services.AddDailyLifeManagerPlugins();
services.AddSingleton<Kernel>(sp => {
    var kernel = builder.Build();
    kernel.ImportDailyLifeManagerPlugins(sp);
    return kernel;
});
```

**After:**
```csharp
services.AddSingleton<AuthenticatedHttpClientFactory>();
services.AddSingleton<Kernel>(sp => {
    var kernel = builder.Build();
    // Plugins registered dynamically per-user at runtime
    return kernel;
});
```

### 9. NuGet Package Updates
**File:** `/src/DailyLifeManager.Agent/DailyLifeManager.Agent.csproj`

**Removed:**
- `Google.Apis.Gmail.v1` (Version 1.70.0.3833)
- `Google.Apis.Calendar.v3` (Version 1.69.0.3746)

**Rationale:** Plugins now use native REST APIs with HttpClient instead of Google's SDK libraries.

## Architecture Benefits

### 1. Centralized OAuth Management
- Single source of truth for token storage and refresh
- Consistent token handling across all providers
- Automatic token refresh without plugin awareness

### 2. Security Improvements
- Tokens encrypted at rest in database
- No local credential files
- Scoped token access per user
- Token revocation support

### 3. Scalability
- Multi-user support built-in
- Per-user plugin instances
- No shared state between users
- Thread-safe token management

### 4. Maintainability
- Removed SDK dependencies
- Cleaner plugin code
- Consistent error handling
- Better logging and debugging

### 5. Flexibility
- Easy to add new OAuth providers
- Provider-specific configuration
- Customizable timeouts and retry logic
- Support for rate limiting

## Technical Implementation Details

### Token Injection Flow
1. Plugin makes HTTP request
2. OAuthTokenHandler intercepts request
3. Handler retrieves token from ITokenManager
4. If token expired, auto-refresh via RefreshTokenIfNeededAsync
5. Decrypt token and add Authorization header
6. Forward request to API
7. If 401 response, attempt token refresh and retry

### Request Retry Logic
- Clone original request (cannot reuse HttpRequestMessage)
- Refresh token (force refresh on 401)
- Retry request with new token
- Log all retry attempts
- Return response or throw exception

### Error Handling
- **401 Unauthorized**: Token expired → refresh and retry once
- **403 Forbidden**: Missing scopes → log warning
- **429 Too Many Requests**: Rate limited → log warning
- **Network errors**: Log and propagate to caller
- **Token refresh failures**: Mark token as invalid

## Database Integration

### Token Storage
- Tokens stored in `oauth_tokens` table
- Encrypted using AES-256
- User-provider composite unique constraint
- Automatic refresh tracking

### Token Refresh Metadata
- `LastRefreshedAt`: Timestamp of last refresh
- `RefreshCount`: Number of times refreshed
- `LastError`: Most recent error message
- `IsValid`: Token validity flag

## Testing Considerations

### Unit Tests Needed
1. OAuthTokenHandler tests
   - Token injection
   - Token refresh on 401
   - Request cloning
   - Error scenarios

2. AuthenticatedHttpClientFactory tests
   - Client creation per provider
   - Configuration validation
   - Service provider scoping

3. Plugin tests
   - REST API calls with mocked HttpClient
   - JSON deserialization
   - Error handling

### Integration Tests Needed
1. End-to-end OAuth flow
2. Token refresh during API calls
3. Multi-user plugin isolation
4. Token expiration scenarios

## Migration Notes

### For Existing Deployments
1. Remove old Google credential files (no longer needed)
2. Ensure ITokenManager is registered in DI
3. Ensure IEncryptionService is registered in DI
4. Update appsettings.json (remove plugin credentials paths)
5. Restart services to pick up new plugin registration

### Configuration Changes
```json
{
  "Plugins": {
    "Gmail": {
      // CredentialsPath - REMOVED
      // TokenPath - REMOVED
      // ApplicationName - REMOVED (no longer needed)
    },
    "GoogleCalendar": {
      // CredentialsPath - REMOVED
      // TokenPath - REMOVED
      // ApplicationName - REMOVED (no longer needed)
    },
    "Todoist": {
      // ApiToken - REMOVED (now uses OAuth)
      "BaseUrl": "https://api.todoist.com/rest/v2/",
      "TimeoutSeconds": 30
    }
  }
}
```

## Build Status
**Status:** Success ✓
**Warnings:** 11 (non-critical, related to EF Core version conflicts and obsolete APIs)
**Errors:** 0

## Files Modified
1. `/src/DailyLifeManager.Infrastructure/Auth/OAuthTokenHandler.cs` (NEW)
2. `/src/DailyLifeManager.Agent/Http/AuthenticatedHttpClientFactory.cs` (NEW)
3. `/src/DailyLifeManager.Agent/Plugins/GmailPlugin.cs` (UPDATED)
4. `/src/DailyLifeManager.Agent/Plugins/GoogleCalendarPlugin.cs` (UPDATED)
5. `/src/DailyLifeManager.Agent/Plugins/TodoistPlugin.cs` (UPDATED)
6. `/src/DailyLifeManager.Agent/Services/DailyTodoOrchestrator.cs` (UPDATED)
7. `/src/DailyLifeManager.Agent/Agents/ClaudeAgent.cs` (UPDATED)
8. `/src/DailyLifeManager.Agent/Configuration/AgentServiceExtensions.cs` (UPDATED)
9. `/src/DailyLifeManager.Agent/DailyLifeManager.Agent.csproj` (UPDATED)

## Next Steps

### Immediate
1. Add comprehensive unit tests for new components
2. Test with real OAuth tokens
3. Verify token refresh functionality
4. Test multi-user scenarios

### Future Enhancements
1. Add metrics for token refresh rates
2. Implement token refresh background job
3. Add circuit breaker for API calls
4. Implement request caching
5. Add request/response logging middleware

## Related Documentation
- OAuth Architecture: `/docs/architecture/OAUTH_ARCHITECTURE.md`
- OAuth Implementation Summary: `/OAUTH_IMPLEMENTATION_SUMMARY.md`
- Phase 1-4 Implementation: See git history

## Known Limitations
1. Logger type casting in orchestrator (should use ILoggerFactory)
2. No request caching implemented
3. No circuit breaker for API failures
4. Token refresh errors not surfaced to user

## Conclusion
Phase 5 successfully migrated all plugins to use centralized OAuth 2.0 authentication with automatic token injection and refresh. The implementation provides a solid foundation for multi-user support, improved security, and easier maintenance of API integrations.
