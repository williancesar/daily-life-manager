using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using DailyLifeManager.Core.Models.Auth;

namespace DailyLifeManager.Core.Entities;

[Table("oauth_tokens")]
public class OAuthToken
{
    [Key]
    [Column("token_id")]
    public Guid TokenId { get; set; } = Guid.NewGuid();

    [Required]
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Required]
    [Column("provider")]
    public OAuthProvider Provider { get; set; }

    [MaxLength(255)]
    [Column("provider_user_id")]
    public string? ProviderUserId { get; set; }

    [Required]
    [Column("access_token_encrypted")]
    public byte[] AccessTokenEncrypted { get; set; } = Array.Empty<byte>();

    [Column("refresh_token_encrypted")]
    public byte[]? RefreshTokenEncrypted { get; set; }

    [Column("token_expiry")]
    public DateTimeOffset? TokenExpiry { get; set; }

    [Column("scopes", TypeName = "jsonb")]
    public JsonDocument Scopes { get; set; } = JsonDocument.Parse("[]");

    [Column("is_valid")]
    public bool IsValid { get; set; } = true;

    [Column("last_refreshed_at")]
    public DateTimeOffset? LastRefreshedAt { get; set; }

    [Column("refresh_count")]
    [Range(0, int.MaxValue)]
    public int RefreshCount { get; set; } = 0;

    [Column("last_error")]
    public string? LastError { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Navigation properties
    [ForeignKey("UserId")]
    public virtual UserPreference User { get; set; } = null!;

    // Helper properties and methods
    [NotMapped]
    public bool IsExpired => TokenExpiry.HasValue && TokenExpiry.Value < DateTimeOffset.UtcNow;

    [NotMapped]
    public bool RequiresRefresh => TokenExpiry.HasValue &&
                                   TokenExpiry.Value < DateTimeOffset.UtcNow.AddMinutes(5);

    public void MarkAsRefreshed()
    {
        RefreshCount++;
        LastRefreshedAt = DateTimeOffset.UtcNow;
        LastError = null;
    }

    public void MarkAsInvalid(string error)
    {
        IsValid = false;
        LastError = error;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
