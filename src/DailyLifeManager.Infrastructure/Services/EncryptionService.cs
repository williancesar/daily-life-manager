using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace DailyLifeManager.Infrastructure.Services;

/// <summary>
/// Service for encrypting and decrypting OAuth tokens and other sensitive data
/// </summary>
public interface IEncryptionService
{
    byte[] Encrypt(string plainText);
    string Decrypt(byte[] cipherText);
    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);
}

public class EncryptionService : IEncryptionService
{
    private readonly byte[] _key;
    private readonly byte[] _iv;

    public EncryptionService(IConfiguration configuration)
    {
        // Get encryption key from configuration (should be stored securely, e.g., Azure Key Vault)
        var keyString = configuration["Encryption:Key"] ??
            throw new InvalidOperationException("Encryption key not configured");

        // Derive key and IV from the configured string
        using (var sha256 = SHA256.Create())
        {
            var keyBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(keyString));
            _key = keyBytes[..32]; // Use first 32 bytes for key
            _iv = keyBytes[..16];  // Use first 16 bytes for IV
        }
    }

    /// <summary>
    /// Encrypt a plain text string using AES encryption
    /// </summary>
    public byte[] Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            throw new ArgumentNullException(nameof(plainText));

        using (var aes = Aes.Create())
        {
            aes.Key = _key;
            aes.IV = _iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using (var encryptor = aes.CreateEncryptor())
            {
                var plainBytes = Encoding.UTF8.GetBytes(plainText);
                return encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
            }
        }
    }

    /// <summary>
    /// Decrypt cipher text back to plain text string
    /// </summary>
    public string Decrypt(byte[] cipherText)
    {
        if (cipherText == null || cipherText.Length == 0)
            throw new ArgumentNullException(nameof(cipherText));

        using (var aes = Aes.Create())
        {
            aes.Key = _key;
            aes.IV = _iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using (var decryptor = aes.CreateDecryptor())
            {
                var plainBytes = decryptor.TransformFinalBlock(cipherText, 0, cipherText.Length);
                return Encoding.UTF8.GetString(plainBytes);
            }
        }
    }

    /// <summary>
    /// Hash a password using BCrypt
    /// </summary>
    public string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentNullException(nameof(password));

        // Using BCrypt for password hashing (install BCrypt.Net-Next package)
        return BCrypt.Net.BCrypt.HashPassword(password, 12);
    }

    /// <summary>
    /// Verify a password against a hash
    /// </summary>
    public bool VerifyPassword(string password, string hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
            return false;

        return BCrypt.Net.BCrypt.Verify(password, hash);
    }
}

/// <summary>
/// Extension methods for easier token encryption/decryption
/// </summary>
public static class TokenEncryptionExtensions
{
    public static byte[] EncryptToken(this IEncryptionService service, string accessToken, string? refreshToken = null)
    {
        var tokenData = new
        {
            access = accessToken,
            refresh = refreshToken,
            encrypted_at = DateTimeOffset.UtcNow
        };

        var json = JsonSerializer.Serialize(tokenData);
        return service.Encrypt(json);
    }

    public static (string AccessToken, string? RefreshToken) DecryptTokens(this IEncryptionService service, byte[] encryptedData)
    {
        var json = service.Decrypt(encryptedData);
        using var doc = JsonDocument.Parse(json);

        var accessToken = doc.RootElement.GetProperty("access").GetString() ??
            throw new InvalidOperationException("Access token not found in encrypted data");

        string? refreshToken = null;
        if (doc.RootElement.TryGetProperty("refresh", out var refreshElement) &&
            refreshElement.ValueKind != JsonValueKind.Null)
        {
            refreshToken = refreshElement.GetString();
        }

        return (accessToken, refreshToken);
    }
}
