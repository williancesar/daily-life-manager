using System.ComponentModel.DataAnnotations;
using DailyLifeManager.Core.Models.Auth;

namespace DailyLifeManager.Api.Models;

/// <summary>
/// Request model for revoking OAuth access.
/// </summary>
public sealed record RevokeAccessRequest
{
    /// <summary>
    /// Gets the OAuth provider to revoke access for.
    /// </summary>
    [Required]
    public required OAuthProvider Provider { get; init; }
}
