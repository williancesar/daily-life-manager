# OAuth 2.0 Implementation Summary

## Quick Reference Guide

This document provides a quick reference for implementing OAuth 2.0 authentication in the Daily Life Manager project. For full details, see [OAUTH_ARCHITECTURE.md](./OAUTH_ARCHITECTURE.md).

---

## Architecture Overview

```
┌─────────────────────────────────────────────────────────────────────────┐
│                         OAuth 2.0 Flow Overview                          │
└─────────────────────────────────────────────────────────────────────────┘

User Browser                API Controller              OAuth Provider
     │                            │                            │
     │  1. GET /authorize         │                            │
     ├───────────────────────────>│                            │
     │                            │ 2. Generate PKCE           │
     │                            │    + State                 │
     │                            │ 3. Store in Redis          │
     │  4. Redirect to OAuth      │                            │
     │<───────────────────────────┤                            │
     │  5. User grants permission │                            │
     ├────────────────────────────┼───────────────────────────>│
     │  6. Redirect with code     │                            │
     ├───────────────────────────>│                            │
     │                            │ 7. Validate state          │
     │                            │ 8. Exchange code + verifier│
     │                            ├───────────────────────────>│
     │                            │ 9. Return tokens           │
     │                            │<───────────────────────────┤
     │                            │ 10. Encrypt & store        │
     │  11. Success response      │                            │
     │<───────────────────────────┤                            │
```

---

## Key Components

### 1. Core Services

| Service | Purpose | Location |
|---------|---------|----------|
| `IOAuthService` | Handles OAuth flows (authorization, token exchange, refresh) | Core/Interfaces/Services |
| `IOAuthTokenManager` | Manages token lifecycle (store, retrieve, refresh) | Core/Interfaces/Services |
| `IStateStore` | Stores state parameters with PKCE verifiers | Core/Interfaces/Services |
| `IAuthenticatedHttpClientFactory` | Creates HTTP clients with OAuth tokens | Infrastructure/Http |

### 2. Database Entity

**OAuthToken** (already exists):
- `TokenId` (PK), `UserId`, `Provider`
- `AccessTokenEncrypted`, `RefreshTokenEncrypted` (byte[])
- `TokenExpiry`, `IsValid`, `RefreshCount`
- `Scopes` (JSONB), `LastError`

### 3. API Endpoints

| Endpoint | Method | Purpose |
|----------|--------|---------|
| `/api/auth/google/authorize` | GET | Start Google OAuth flow |
| `/api/auth/google/callback` | GET | Handle Google callback |
| `/api/auth/todoist/authorize` | GET | Start Todoist OAuth flow |
| `/api/auth/todoist/callback` | GET | Handle Todoist callback |
| `/api/auth/status/{userId}` | GET | Check auth status |
| `/api/auth/revoke/{userId}/{provider}` | DELETE | Revoke access |
| `/api/auth/refresh/{userId}/{provider}` | POST | Manual refresh |

---

## Security Features

### PKCE (Proof Key for Code Exchange)

```csharp
// 1. Generate code verifier (32 random bytes)
var bytes = new byte[32];
RandomNumberGenerator.Fill(bytes);
var codeVerifier = Base64UrlEncode(bytes);

// 2. Generate code challenge (SHA-256 hash)
var hash = SHA256.HashData(Encoding.UTF8.GetBytes(codeVerifier));
var codeChallenge = Base64UrlEncode(hash);

// 3. Send challenge in authorization request
authUrl = $"{baseUrl}?code_challenge={codeChallenge}&code_challenge_method=S256";

// 4. Send verifier in token exchange
tokenRequest["code_verifier"] = codeVerifier;
```

### State Parameter Validation

1. Generate random state (32 bytes)
2. Store in Redis with 5-minute TTL
3. Include userId, provider, codeVerifier
4. Validate on callback (one-time use)
5. Delete after validation

### Token Encryption

- **Algorithm:** AES-256-CBC (upgrade to unique IV recommended)
- **Key Storage:** Configuration → Azure Key Vault (production)
- **Encrypted Fields:** `AccessTokenEncrypted`, `RefreshTokenEncrypted`

---

## Token Refresh Strategy

### Automatic Background Refresh

**Hangfire Job (runs every 15 minutes):**

```csharp
RecurringJob.AddOrUpdate<TokenRefreshJob>(
    "refresh-expiring-tokens",
    job => job.RefreshExpiringTokensAsync(),
    "*/15 * * * *"); // Every 15 minutes

public async Task RefreshExpiringTokensAsync()
{
    // 1. Query tokens expiring in < 5 minutes
    var expiringTokens = await _tokenManager.GetTokensRequiringRefreshAsync();

    // 2. Refresh each token
    foreach (var token in expiringTokens)
    {
        await _tokenManager.RefreshTokenAsync(token.TokenId);
    }
}
```

### On-Demand Refresh

When plugin requests token:

```csharp
public async Task<string> GetValidAccessTokenAsync(Guid userId, OAuthProvider provider)
{
    var token = await _repository.GetByUserAndProviderAsync(userId, provider);

    // Check if requires refresh (< 5 minutes until expiry)
    if (token.RequiresRefresh)
    {
        await RefreshTokenAsync(token.TokenId);
        token = await _repository.GetByIdAsync(token.TokenId);
    }

    return _encryptionService.Decrypt(token.AccessTokenEncrypted);
}
```

---

## Plugin Integration

### Before (File-based OAuth)

```csharp
public class GmailPlugin
{
    private async Task EnsureInitializedAsync()
    {
        await using var stream = new FileStream(_options.CredentialsPath, FileMode.Open);
        var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
            GoogleClientSecrets.FromStream(stream).Secrets,
            scopes,
            "user",
            CancellationToken.None,
            new FileDataStore(_options.TokenPath, true));

        _gmailService = new GmailService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Daily Life Manager"
        });
    }
}
```

### After (Database OAuth)

```csharp
public class GmailPlugin
{
    private readonly IAuthenticatedHttpClientFactory _httpClientFactory;
    private readonly Guid _userId;

    public GmailPlugin(
        ILogger<GmailPlugin> logger,
        IAuthenticatedHttpClientFactory httpClientFactory,
        Guid userId)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _userId = userId;
    }

    private async Task EnsureInitializedAsync()
    {
        // HTTP client automatically includes OAuth token
        var httpClient = _httpClientFactory.CreateClient(_userId, OAuthProvider.Gmail);

        _gmailService = new GmailService(new BaseClientService.Initializer
        {
            HttpClientFactory = new HttpClientFactoryAdapter(httpClient),
            ApplicationName = "Daily Life Manager"
        });
    }
}
```

### Authenticated HTTP Client

```csharp
// DelegatingHandler automatically injects tokens
public class OAuthHttpMessageHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        // Get valid token (auto-refreshes if needed)
        var accessToken = await _tokenManager.GetValidAccessTokenAsync(_userId, _provider);

        // Add to request
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await base.SendAsync(request, cancellationToken);
    }
}
```

---

## Configuration Setup

### appsettings.json

```json
{
  "OAuth": {
    "BaseUrl": "https://your-app-domain.com",
    "Google": {
      "ClientId": "xxx.apps.googleusercontent.com",
      "ClientSecret": "GOCSPX-xxx",
      "AuthorizationEndpoint": "https://accounts.google.com/o/oauth2/v2/auth",
      "TokenEndpoint": "https://oauth2.googleapis.com/token",
      "RevocationEndpoint": "https://oauth2.googleapis.com/revoke",
      "Scopes": [
        "https://www.googleapis.com/auth/gmail.readonly",
        "https://www.googleapis.com/auth/calendar.readonly"
      ]
    },
    "Todoist": {
      "ClientId": "your-client-id",
      "ClientSecret": "your-client-secret",
      "AuthorizationEndpoint": "https://todoist.com/oauth/authorize",
      "TokenEndpoint": "https://todoist.com/oauth/access_token",
      "Scopes": ["data:read_write", "project:write"]
    }
  },
  "Encryption": {
    "Key": "your-32-char-key-change-in-prod"
  },
  "Redis": {
    "Configuration": "localhost:6379"
  }
}
```

### Service Registration

```csharp
// Program.cs or ServiceCollectionExtensions.cs

services.AddOAuthServices(configuration);

public static IServiceCollection AddOAuthServices(
    this IServiceCollection services,
    IConfiguration configuration)
{
    // Configuration
    services.Configure<OAuthConfiguration>(configuration.GetSection("OAuth"));

    // Redis for state storage
    services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = configuration["Redis:Configuration"];
    });

    // OAuth services
    services.AddScoped<IOAuthService, OAuthService>();
    services.AddScoped<IOAuthTokenManager, OAuthTokenManager>();
    services.AddSingleton<IStateStore, DistributedStateStore>();
    services.AddScoped<IOAuthTokenRepository, OAuthTokenRepository>();
    services.AddScoped<IAuthenticatedHttpClientFactory, AuthenticatedHttpClientFactory>();

    // Background job
    services.AddHangfire(config =>
        config.UsePostgreSqlStorage(configuration.GetConnectionString("DefaultConnection")));

    return services;
}
```

---

## Implementation Sequence

### Phase 1: Core Infrastructure (Days 1-2)
- [ ] Create Core models: `OAuthAuthorizationResult`, `OAuthTokenResponse`, `OAuthStateData`
- [ ] Create interfaces: `IOAuthService`, `IOAuthTokenManager`, `IStateStore`
- [ ] Create `OAuthConfiguration` classes
- [ ] Update `EncryptionService` with unique IV per encryption

### Phase 2: OAuth Service (Days 3-4)
- [ ] Implement `DistributedStateStore` (Redis)
- [ ] Implement `OAuthService` with PKCE
- [ ] Implement `OAuthTokenRepository`
- [ ] Write unit tests

### Phase 3: Token Management (Day 5)
- [ ] Implement `OAuthTokenManager`
- [ ] Create Hangfire background job for token refresh
- [ ] Test token refresh flow

### Phase 4: API Endpoints (Day 6)
- [ ] Create `OAuthController`
- [ ] Implement authorization endpoints
- [ ] Implement callback handlers
- [ ] Add error handling middleware

### Phase 5: Plugin Integration (Days 7-8)
- [ ] Create `OAuthHttpMessageHandler`
- [ ] Create `AuthenticatedHttpClientFactory`
- [ ] Refactor `GmailPlugin`
- [ ] Refactor `GoogleCalendarPlugin`
- [ ] Refactor `TodoistPlugin`
- [ ] Remove file-based credentials

### Phase 6: Testing (Days 9-10)
- [ ] Unit tests for all services
- [ ] Integration tests for OAuth flow
- [ ] Manual end-to-end testing
- [ ] Update documentation

### Phase 7: Deployment (Days 11-12)
- [ ] Configure Azure Key Vault
- [ ] Set up monitoring and metrics
- [ ] Deploy to staging
- [ ] Production deployment

---

## OAuth Provider Setup

### Google Cloud Console

1. Create project: "Daily Life Manager"
2. Enable APIs: Gmail API, Google Calendar API
3. Configure OAuth Consent Screen (External)
4. Create OAuth Client ID (Web application)
5. Add redirect URI: `https://your-domain.com/api/auth/google/callback`
6. Copy Client ID and Secret

**Scopes:**
```
https://www.googleapis.com/auth/gmail.readonly
https://www.googleapis.com/auth/calendar.readonly
```

### Todoist App Console

1. Create app: "Daily Life Manager"
2. Set OAuth Redirect URL: `https://your-domain.com/api/auth/todoist/callback`
3. Copy Client ID and Secret

**Scopes:**
```
data:read_write
project:write
```

---

## Testing Checklist

### Manual Testing

- [ ] Google authorization flow (browser redirect)
- [ ] Google callback handling
- [ ] Token storage in database (verify encryption)
- [ ] Todoist authorization flow
- [ ] Todoist callback handling
- [ ] Authentication status endpoint
- [ ] Token refresh (manual trigger)
- [ ] Token revocation
- [ ] Plugin execution with OAuth token
- [ ] Expired token auto-refresh
- [ ] Invalid token error handling

### Automated Testing

- [ ] Unit tests for `OAuthService`
- [ ] Unit tests for `OAuthTokenManager`
- [ ] Unit tests for `EncryptionService`
- [ ] Integration tests for full OAuth flow (with mocks)
- [ ] Integration tests for token refresh
- [ ] E2E tests with Playwright (optional)

---

## Error Handling

### Common Error Scenarios

| Scenario | HTTP Status | Error Code | Action |
|----------|-------------|------------|--------|
| User denies authorization | 400 | `AUTHORIZATION_DENIED` | Show retry option |
| Invalid state parameter | 400 | `INVALID_STATE` | Log potential CSRF attack |
| Expired authorization code | 400 | `INVALID_CODE` | Restart auth flow |
| Token refresh failed | 401 | `REFRESH_FAILED` | Mark invalid, notify user |
| No token found | 401 | `NO_TOKEN_FOUND` | Redirect to authorization |
| Token expired (no refresh token) | 401 | `AUTHENTICATION_REQUIRED` | Redirect to authorization |

### Plugin Error Response

```json
{
  "success": false,
  "error": "Authentication required. Please re-authenticate with Google.",
  "errorCode": "AUTHENTICATION_REQUIRED",
  "provider": "Gmail",
  "userId": "123e4567-e89b-12d3-a456-426614174000",
  "authorizeUrl": "/api/auth/google/authorize?userId=123e4567-e89b-12d3-a456-426614174000"
}
```

---

## Monitoring and Metrics

### Key Metrics to Track

1. **Authorization Success Rate:** `oauth.authorizations.completed / oauth.authorizations.started`
2. **Token Refresh Success Rate:** Percentage of successful refreshes
3. **Average Token Lifetime:** Time between creation and first refresh
4. **Invalid Tokens:** Count of tokens marked invalid (requires re-auth)
5. **API Call Success Rate:** Plugin API calls with OAuth tokens

### Health Checks

```csharp
services.AddHealthChecks()
    .AddCheck<OAuthHealthCheck>("oauth-providers")
    .AddDbContextCheck<DailyLifeManagerDbContext>()
    .AddRedis(configuration["Redis:Configuration"]);
```

---

## Production Checklist

- [ ] Move secrets to Azure Key Vault
- [ ] Configure HTTPS-only callbacks
- [ ] Enable rate limiting on OAuth endpoints
- [ ] Set up monitoring and alerts
- [ ] Configure CORS for frontend domain
- [ ] Test token refresh background job
- [ ] Set up logging aggregation
- [ ] Configure backup encryption keys
- [ ] Document OAuth app credentials location
- [ ] Create runbook for common issues

---

## Quick Commands

### Register OAuth Providers

**Google:**
```bash
# Store in user secrets (development)
dotnet user-secrets set "OAuth:Google:ClientId" "your-client-id"
dotnet user-secrets set "OAuth:Google:ClientSecret" "your-secret"
```

**Todoist:**
```bash
dotnet user-secrets set "OAuth:Todoist:ClientId" "your-client-id"
dotnet user-secrets set "OAuth:Todoist:ClientSecret" "your-secret"
```

### Test OAuth Flow

```bash
# Start authorization
curl -L "http://localhost:5000/api/auth/google/authorize?userId={guid}"

# Check status
curl "http://localhost:5000/api/auth/status/{userId}"

# Revoke access
curl -X DELETE "http://localhost:5000/api/auth/revoke/{userId}/google"
```

### Database Queries

```sql
-- Check stored tokens
SELECT user_id, provider, is_valid, token_expiry, refresh_count
FROM oauth_tokens;

-- Check tokens requiring refresh
SELECT * FROM oauth_tokens
WHERE is_valid = TRUE
  AND token_expiry < NOW() + INTERVAL '5 minutes';
```

---

## Resources

- **Full Architecture:** [OAUTH_ARCHITECTURE.md](./OAUTH_ARCHITECTURE.md)
- **OAuth 2.0 RFC:** https://tools.ietf.org/html/rfc6749
- **PKCE RFC:** https://tools.ietf.org/html/rfc7636
- **Google OAuth Docs:** https://developers.google.com/identity/protocols/oauth2
- **Todoist OAuth Docs:** https://developer.todoist.com/guides/#oauth

---

**Last Updated:** 2025-10-20
**Status:** Ready for Implementation
