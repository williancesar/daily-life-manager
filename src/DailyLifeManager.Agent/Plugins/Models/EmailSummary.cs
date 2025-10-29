namespace DailyLifeManager.Agent.Plugins.Models;

/// <summary>
/// Represents a summary of an email message from Gmail.
/// </summary>
public sealed class EmailSummary
{
    /// <summary>
    /// The email subject line.
    /// </summary>
    public required string Subject { get; init; }

    /// <summary>
    /// The sender's email address and name.
    /// </summary>
    public required string From { get; init; }

    /// <summary>
    /// The date and time when the email was received.
    /// </summary>
    public required DateTime ReceivedDate { get; init; }

    /// <summary>
    /// A preview snippet of the email content.
    /// </summary>
    public required string Snippet { get; init; }

    /// <summary>
    /// List of labels applied to the email (e.g., IMPORTANT, STARRED).
    /// </summary>
    public required IReadOnlyList<string> Labels { get; init; }

    /// <summary>
    /// The Gmail message ID.
    /// </summary>
    public required string MessageId { get; init; }

    /// <summary>
    /// URL to view the email in Gmail web interface.
    /// </summary>
    public string EmailUrl => $"https://mail.google.com/mail/u/0/#inbox/{MessageId}";
}
