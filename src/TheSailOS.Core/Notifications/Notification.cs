namespace TheSailOS.Core.Notifications;

/// <param name="Id">Its number within the session.</param>
/// <param name="Time">When it came.</param>
/// <param name="Text">What happened.</param>
/// <param name="IsImportant">Shown at once even when the user wants quiet.</param>
public sealed record Notification(int Id, DateTimeOffset Time, string Text, bool IsImportant);
