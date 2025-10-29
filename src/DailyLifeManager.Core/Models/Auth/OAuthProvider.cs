namespace DailyLifeManager.Core.Models.Auth;

/// <summary>
/// OAuth provider types supported by the Daily Life Manager.
/// </summary>
public enum OAuthProvider
{
    /// <summary>
    /// Google OAuth provider (consolidates Gmail and Google Calendar).
    /// </summary>
    Google = 1,

    /// <summary>
    /// Todoist OAuth provider for task management integration.
    /// </summary>
    Todoist = 2,

    /// <summary>
    /// Microsoft Outlook OAuth provider.
    /// </summary>
    Outlook = 3,

    /// <summary>
    /// Slack OAuth provider.
    /// </summary>
    Slack = 4
}
