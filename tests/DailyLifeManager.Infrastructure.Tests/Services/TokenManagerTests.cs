using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Interfaces.Services;
using DailyLifeManager.Core.Models.Auth;
using DailyLifeManager.Infrastructure.Data;
using DailyLifeManager.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using System.Text.Json;
using Xunit;

namespace DailyLifeManager.Infrastructure.Tests.Services;

/// <summary>
/// Comprehensive tests for TokenManager service.
/// Tests token storage, retrieval, encryption, refresh logic, and expiration checking.
/// </summary>
public sealed class TokenManagerTests : IDisposable
{
    private readonly Mock<ILogger<TokenManager>> _loggerMock;
    private readonly Mock<IEncryptionService> _encryptionServiceMock;
    private readonly Mock<IOAuthServiceFactory> _oauthServiceFactoryMock;
    private readonly DailyLifeManagerDbContext _context;
    private readonly TokenManager _sut;
    private readonly Guid _testUserId;

    public TokenManagerTests()
    {
        _loggerMock = new Mock<ILogger<TokenManager>>();
        _encryptionServiceMock = new Mock<IEncryptionService>();
        _oauthServiceFactoryMock = new Mock<IOAuthServiceFactory>();
        _testUserId = Guid.NewGuid();

        // Setup in-memory database
        var options = new DbContextOptionsBuilder<DailyLifeManagerDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new DailyLifeManagerDbContext(options);

        _sut = new TokenManager(
            _context,
            _encryptionServiceMock.Object,
            _oauthServiceFactoryMock.Object,
            _loggerMock.Object);

        SetupDefaultMocks();
    }

    public void Dispose()
    {
        _context?.Dispose();
        GC.SuppressFinalize(this);
    }

    #region StoreTokensAsync Tests

    [Fact]
    public async Task StoreTokensAsync_WithValidTokenResponse_StoresEncryptedToken()
    {
        // Arrange
        var tokenResponse = CreateValidTokenResponse();

        // Act
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, tokenResponse);

        // Assert
        var storedToken = await _context.OAuthTokens
            .FirstOrDefaultAsync(t => t.UserId == _testUserId && t.Provider == OAuthProvider.Google);

        storedToken.Should().NotBeNull();
        storedToken!.AccessTokenEncrypted.Should().NotBeEmpty();
        storedToken.IsValid.Should().BeTrue();
        storedToken.ProviderUserId.Should().Be("google-user-123");
    }

    [Fact]
    public async Task StoreTokensAsync_WithRefreshToken_StoresEncryptedRefreshToken()
    {
        // Arrange
        var tokenResponse = CreateValidTokenResponse();

        // Act
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, tokenResponse);

        // Assert
        var storedToken = await _context.OAuthTokens
            .FirstOrDefaultAsync(t => t.UserId == _testUserId);

        storedToken!.RefreshTokenEncrypted.Should().NotBeNull();
        storedToken.RefreshTokenEncrypted.Should().NotBeEmpty();
    }

    [Fact]
    public async Task StoreTokensAsync_WithExistingToken_UpdatesExistingRecord()
    {
        // Arrange
        var initialToken = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, initialToken);

        var updatedToken = CreateValidTokenResponse() with
        {
            AccessToken = "new-access-token",
            ProviderUserId = "google-user-updated"
        };

        // Act
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, updatedToken);

        // Assert
        var allTokens = await _context.OAuthTokens
            .Where(t => t.UserId == _testUserId && t.Provider == OAuthProvider.Google)
            .ToListAsync();

        allTokens.Should().HaveCount(1, "should update existing token, not create new one");
        allTokens[0].ProviderUserId.Should().Be("google-user-updated");
    }

    [Fact]
    public async Task StoreTokensAsync_WithEmptyUserId_ThrowsArgumentException()
    {
        // Arrange
        var tokenResponse = CreateValidTokenResponse();

        // Act
        Func<Task> act = async () => await _sut.StoreTokensAsync(
            Guid.Empty, OAuthProvider.Google, tokenResponse);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*User ID cannot be empty*");
    }

    [Fact]
    public async Task StoreTokensAsync_WithNullTokenResponse_ThrowsArgumentNullException()
    {
        // Act
        Func<Task> act = async () => await _sut.StoreTokensAsync(
            _testUserId, OAuthProvider.Google, null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task StoreTokensAsync_CalculatesCorrectExpiration()
    {
        // Arrange
        var issuedAt = DateTimeOffset.UtcNow;
        var tokenResponse = CreateValidTokenResponse() with
        {
            IssuedAt = issuedAt,
            ExpiresIn = 3600 // 1 hour
        };

        // Act
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, tokenResponse);

        // Assert
        var storedToken = await _context.OAuthTokens.FirstAsync();
        var expectedExpiry = issuedAt.AddSeconds(3600);

        storedToken.TokenExpiry.Should().BeCloseTo(expectedExpiry, TimeSpan.FromSeconds(1));
    }

    #endregion

    #region GetValidTokenAsync Tests

    [Fact]
    public async Task GetValidTokenAsync_WithValidToken_ReturnsToken()
    {
        // Arrange
        var tokenResponse = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, tokenResponse);

        // Act
        var result = await _sut.GetValidTokenAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().NotBeNull();
        result!.UserId.Should().Be(_testUserId);
        result.Provider.Should().Be(OAuthProvider.Google);
    }

    [Fact]
    public async Task GetValidTokenAsync_WithExpiredToken_ReturnsNull()
    {
        // Arrange
        var expiredToken = CreateValidTokenResponse() with
        {
            IssuedAt = DateTimeOffset.UtcNow.AddHours(-2),
            ExpiresIn = 3600 // Expired 1 hour ago
        };

        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, expiredToken);

        // Act
        var result = await _sut.GetValidTokenAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().BeNull("expired tokens should not be returned");
    }

    [Fact]
    public async Task GetValidTokenAsync_WithNonExistentToken_ReturnsNull()
    {
        // Act
        var result = await _sut.GetValidTokenAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetValidTokenAsync_WithInvalidToken_ReturnsNull()
    {
        // Arrange
        var token = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);

        // Manually invalidate the token
        var storedToken = await _context.OAuthTokens.FirstAsync();
        storedToken.IsValid = false;
        await _context.SaveChangesAsync();

        // Act
        var result = await _sut.GetValidTokenAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().BeNull("invalid tokens should not be returned");
    }

    [Fact]
    public async Task GetValidTokenAsync_WithEmptyUserId_ThrowsArgumentException()
    {
        // Act
        Func<Task> act = async () => await _sut.GetValidTokenAsync(Guid.Empty, OAuthProvider.Google);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*User ID cannot be empty*");
    }

    #endregion

    #region RefreshTokenIfNeededAsync Tests

    [Fact]
    public async Task RefreshTokenIfNeededAsync_WithValidToken_ReturnsTokenWithoutRefresh()
    {
        // Arrange - Token valid for 30 minutes (outside refresh window)
        var token = CreateValidTokenResponse() with
        {
            IssuedAt = DateTimeOffset.UtcNow,
            ExpiresIn = 1800 // 30 minutes
        };
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);

        // Act
        var result = await _sut.RefreshTokenIfNeededAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().NotBeNull();
        result!.RefreshCount.Should().Be(0, "token should not be refreshed");
    }

    [Fact]
    public async Task RefreshTokenIfNeededAsync_WithinRefreshWindow_RefreshesToken()
    {
        // Arrange - Token expiring in 3 minutes (within 5-minute window)
        var token = CreateValidTokenResponse() with
        {
            IssuedAt = DateTimeOffset.UtcNow,
            ExpiresIn = 180 // 3 minutes
        };
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);

        var refreshedToken = CreateValidTokenResponse() with
        {
            AccessToken = "new-access-token"
        };

        var oauthServiceMock = new Mock<IOAuthService>();
        oauthServiceMock
            .Setup(s => s.RefreshTokenAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(refreshedToken);

        _oauthServiceFactoryMock
            .Setup(f => f.GetService(OAuthProvider.Google))
            .Returns(oauthServiceMock.Object);

        // Act
        var result = await _sut.RefreshTokenIfNeededAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().NotBeNull();
        result!.RefreshCount.Should().Be(1, "token should be refreshed once");
        result.LastRefreshedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task RefreshTokenIfNeededAsync_WithExpiredToken_RefreshesToken()
    {
        // Arrange
        var expiredToken = CreateValidTokenResponse() with
        {
            IssuedAt = DateTimeOffset.UtcNow.AddHours(-2),
            ExpiresIn = 3600
        };
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, expiredToken);

        var refreshedToken = CreateValidTokenResponse();
        var oauthServiceMock = SetupOAuthServiceMock(refreshedToken);

        // Act
        var result = await _sut.RefreshTokenIfNeededAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().NotBeNull();
        result!.RefreshCount.Should().Be(1);
    }

    [Fact]
    public async Task RefreshTokenIfNeededAsync_WithoutRefreshToken_ReturnsNull()
    {
        // Arrange - Token without refresh token
        var tokenWithoutRefresh = CreateValidTokenResponse() with
        {
            RefreshToken = null,
            IssuedAt = DateTimeOffset.UtcNow,
            ExpiresIn = 60 // Expiring soon
        };
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, tokenWithoutRefresh);

        // Manually remove refresh token encryption
        var storedToken = await _context.OAuthTokens.FirstAsync();
        storedToken.RefreshTokenEncrypted = null;
        await _context.SaveChangesAsync();

        // Act
        var result = await _sut.RefreshTokenIfNeededAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().BeNull("cannot refresh without refresh token");
    }

    [Fact]
    public async Task RefreshTokenIfNeededAsync_WhenRefreshFails_MarksTokenInvalid()
    {
        // Arrange
        var expiringToken = CreateValidTokenResponse() with
        {
            IssuedAt = DateTimeOffset.UtcNow,
            ExpiresIn = 60
        };
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, expiringToken);

        var oauthServiceMock = new Mock<IOAuthService>();
        oauthServiceMock
            .Setup(s => s.RefreshTokenAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Refresh failed"));

        _oauthServiceFactoryMock
            .Setup(f => f.GetService(OAuthProvider.Google))
            .Returns(oauthServiceMock.Object);

        // Act
        var result = await _sut.RefreshTokenIfNeededAsync(_testUserId, OAuthProvider.Google);

        // Assert
        result.Should().BeNull();
        var storedToken = await _context.OAuthTokens.FirstAsync();
        storedToken.IsValid.Should().BeFalse();
        storedToken.LastError.Should().Contain("Refresh failed");
    }

    #endregion

    #region DecryptAccessTokenAsync Tests

    [Fact]
    public async Task DecryptAccessTokenAsync_WithValidToken_ReturnsDecryptedToken()
    {
        // Arrange
        var token = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);
        var storedToken = await _context.OAuthTokens.FirstAsync();

        _encryptionServiceMock
            .Setup(e => e.Decrypt(It.IsAny<byte[]>()))
            .Returns("decrypted-access-token");

        // Act
        var result = await _sut.DecryptAccessTokenAsync(storedToken);

        // Assert
        result.Should().Be("decrypted-access-token");
        _encryptionServiceMock.Verify(
            e => e.Decrypt(It.IsAny<byte[]>()),
            Times.Once);
    }

    [Fact]
    public async Task DecryptAccessTokenAsync_WithNullToken_ThrowsArgumentNullException()
    {
        // Act
        Func<Task> act = async () => await _sut.DecryptAccessTokenAsync(null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task DecryptAccessTokenAsync_WhenDecryptionFails_ThrowsInvalidOperationException()
    {
        // Arrange
        var token = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);
        var storedToken = await _context.OAuthTokens.FirstAsync();

        _encryptionServiceMock
            .Setup(e => e.Decrypt(It.IsAny<byte[]>()))
            .Throws(new InvalidOperationException("Decryption failed"));

        // Act
        Func<Task> act = async () => await _sut.DecryptAccessTokenAsync(storedToken);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Failed to decrypt access token*");
    }

    #endregion

    #region DecryptRefreshTokenAsync Tests

    [Fact]
    public async Task DecryptRefreshTokenAsync_WithValidRefreshToken_ReturnsDecryptedToken()
    {
        // Arrange
        var token = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);
        var storedToken = await _context.OAuthTokens.FirstAsync();

        _encryptionServiceMock
            .Setup(e => e.Decrypt(It.IsAny<byte[]>()))
            .Returns("decrypted-refresh-token");

        // Act
        var result = await _sut.DecryptRefreshTokenAsync(storedToken);

        // Assert
        result.Should().Be("decrypted-refresh-token");
    }

    [Fact]
    public async Task DecryptRefreshTokenAsync_WithoutRefreshToken_ReturnsNull()
    {
        // Arrange
        var token = CreateValidTokenResponse() with { RefreshToken = null };
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);
        var storedToken = await _context.OAuthTokens.FirstAsync();

        storedToken.RefreshTokenEncrypted = null;
        await _context.SaveChangesAsync();

        // Act
        var result = await _sut.DecryptRefreshTokenAsync(storedToken);

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region DeleteTokensAsync Tests

    [Fact]
    public async Task DeleteTokensAsync_WithExistingToken_MarksTokenAsInvalid()
    {
        // Arrange
        var token = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);

        // Act
        await _sut.DeleteTokensAsync(_testUserId, OAuthProvider.Google);

        // Assert
        var deletedToken = await _context.OAuthTokens.FirstAsync();
        deletedToken.IsValid.Should().BeFalse();
        deletedToken.LastError.Should().Be("Token deleted by user");
    }

    [Fact]
    public async Task DeleteTokensAsync_WithNonExistentToken_DoesNotThrow()
    {
        // Act
        Func<Task> act = async () => await _sut.DeleteTokensAsync(_testUserId, OAuthProvider.Google);

        // Assert
        await act.Should().NotThrowAsync();
    }

    #endregion

    #region GetAuthStatusAsync Tests

    [Fact]
    public async Task GetAuthStatusAsync_WithValidToken_ReturnsAuthenticatedStatus()
    {
        // Arrange
        var token = CreateValidTokenResponse();
        await _sut.StoreTokensAsync(_testUserId, OAuthProvider.Google, token);

        // Act
        var status = await _sut.GetAuthStatusAsync(_testUserId, OAuthProvider.Google);

        // Assert
        status.Should().NotBeNull();
        status.IsAuthenticated.Should().BeTrue();
        status.Provider.Should().Be(OAuthProvider.Google);
        status.Scopes.Should().Contain(new[] { "email", "profile" });
    }

    [Fact]
    public async Task GetAuthStatusAsync_WithoutToken_ReturnsUnauthenticatedStatus()
    {
        // Act
        var status = await _sut.GetAuthStatusAsync(_testUserId, OAuthProvider.Google);

        // Assert
        status.IsAuthenticated.Should().BeFalse();
        status.ExpiresAt.Should().BeNull();
        status.Scopes.Should().BeEmpty();
    }

    #endregion

    #region Helper Methods

    private void SetupDefaultMocks()
    {
        _encryptionServiceMock
            .Setup(e => e.Encrypt(It.IsAny<string>()))
            .Returns((string input) => System.Text.Encoding.UTF8.GetBytes(input));

        _encryptionServiceMock
            .Setup(e => e.Decrypt(It.IsAny<byte[]>()))
            .Returns((byte[] input) => System.Text.Encoding.UTF8.GetString(input));
    }

    private static TokenResponse CreateValidTokenResponse()
    {
        return new TokenResponse
        {
            AccessToken = "test-access-token",
            RefreshToken = "test-refresh-token",
            ExpiresIn = 3600,
            Scopes = new[] { "email", "profile" },
            IssuedAt = DateTimeOffset.UtcNow,
            TokenType = "Bearer",
            ProviderUserId = "google-user-123"
        };
    }

    private Mock<IOAuthService> SetupOAuthServiceMock(TokenResponse refreshedToken)
    {
        var oauthServiceMock = new Mock<IOAuthService>();
        oauthServiceMock
            .Setup(s => s.RefreshTokenAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(refreshedToken);

        _oauthServiceFactoryMock
            .Setup(f => f.GetService(It.IsAny<OAuthProvider>()))
            .Returns(oauthServiceMock.Object);

        return oauthServiceMock;
    }

    #endregion
}
