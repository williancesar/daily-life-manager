using System.Security.Cryptography;
using System.Text;

namespace DailyLifeManager.Infrastructure.Auth;

/// <summary>
/// Helper class for PKCE (Proof Key for Code Exchange) implementation.
/// PKCE is a security extension to OAuth 2.0 that prevents authorization code interception attacks.
/// </summary>
public static class PkceHelper
{
    private const int CodeVerifierMinLength = 43;
    private const int CodeVerifierMaxLength = 128;
    private const int DefaultCodeVerifierLength = 128;

    /// <summary>
    /// Generates a cryptographically random code verifier for PKCE.
    /// The code verifier is a high-entropy cryptographic random string using the
    /// unreserved characters [A-Z], [a-z], [0-9], "-", ".", "_", "~" (base64url).
    /// </summary>
    /// <param name="length">The length of the code verifier (43-128 characters). Default is 128.</param>
    /// <returns>A base64url-encoded random string.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when length is not between 43 and 128 characters.
    /// </exception>
    public static string GenerateCodeVerifier(int length = DefaultCodeVerifierLength)
    {
        if (length < CodeVerifierMinLength || length > CodeVerifierMaxLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                $"Code verifier length must be between {CodeVerifierMinLength} and {CodeVerifierMaxLength} characters.");
        }

        // Generate random bytes (length * 3/4 bytes will encode to approximately 'length' base64 characters)
        // We use length directly to ensure we have enough bytes
        var randomBytes = new byte[length];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);

        // Convert to base64url encoding (RFC 4648 Section 5)
        var base64 = Convert.ToBase64String(randomBytes);
        var base64Url = Base64UrlEncode(base64);

        // Trim to exact length if needed
        return base64Url.Length > length ? base64Url[..length] : base64Url;
    }

    /// <summary>
    /// Generates a code challenge from a code verifier using SHA256.
    /// The code challenge is sent with the authorization request, and the verifier
    /// is sent with the token request, allowing the authorization server to verify
    /// that the same client initiated both requests.
    /// </summary>
    /// <param name="codeVerifier">The code verifier to hash.</param>
    /// <returns>A base64url-encoded SHA256 hash of the code verifier.</returns>
    /// <exception cref="ArgumentNullException">Thrown when codeVerifier is null or empty.</exception>
    public static string GenerateCodeChallenge(string codeVerifier)
    {
        if (string.IsNullOrWhiteSpace(codeVerifier))
        {
            throw new ArgumentNullException(nameof(codeVerifier), "Code verifier cannot be null or empty.");
        }

        // Hash the code verifier using SHA256
        var bytes = Encoding.UTF8.GetBytes(codeVerifier);
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(bytes);

        // Convert to base64url encoding
        var base64 = Convert.ToBase64String(hash);
        return Base64UrlEncode(base64);
    }

    /// <summary>
    /// Validates that a code verifier matches a code challenge.
    /// </summary>
    /// <param name="codeVerifier">The code verifier to validate.</param>
    /// <param name="codeChallenge">The code challenge to validate against.</param>
    /// <returns>True if the code verifier produces the given code challenge; otherwise, false.</returns>
    public static bool ValidateCodeChallenge(string codeVerifier, string codeChallenge)
    {
        if (string.IsNullOrWhiteSpace(codeVerifier) || string.IsNullOrWhiteSpace(codeChallenge))
        {
            return false;
        }

        var computedChallenge = GenerateCodeChallenge(codeVerifier);
        return computedChallenge.Equals(codeChallenge, StringComparison.Ordinal);
    }

    /// <summary>
    /// Converts a standard base64 string to base64url encoding.
    /// Base64url encoding is a URL-safe variant of base64 that:
    /// - Replaces '+' with '-'
    /// - Replaces '/' with '_'
    /// - Removes padding '=' characters
    /// </summary>
    /// <param name="base64">The standard base64 string.</param>
    /// <returns>The base64url-encoded string.</returns>
    private static string Base64UrlEncode(string base64)
    {
        return base64
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    /// <summary>
    /// Converts a base64url string to standard base64 encoding.
    /// </summary>
    /// <param name="base64Url">The base64url string.</param>
    /// <returns>The standard base64-encoded string.</returns>
    public static string Base64UrlDecode(string base64Url)
    {
        if (string.IsNullOrWhiteSpace(base64Url))
        {
            throw new ArgumentNullException(nameof(base64Url), "Base64url string cannot be null or empty.");
        }

        var base64 = base64Url
            .Replace('-', '+')
            .Replace('_', '/');

        // Add padding if needed
        switch (base64.Length % 4)
        {
            case 2:
                base64 += "==";
                break;
            case 3:
                base64 += "=";
                break;
        }

        return base64;
    }
}
