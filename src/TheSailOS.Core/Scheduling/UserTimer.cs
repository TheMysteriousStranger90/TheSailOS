namespace TheSailOS.Core.Scheduling;

/// <summary>Reminds a user of something once. Timers are lost at shutdown.</summary>
public sealed record UserTimer(int Id, string Owner, DateTimeOffset Due, string Text);
