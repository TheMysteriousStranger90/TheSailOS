namespace TheSailOS.Core.Scheduling;

/// <summary>Reminds a user of something once. Timers are lost at shutdown.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Owner">The user.</param>
/// <param name="Due">When it runs out, compared with <see cref="TimerTable.Now"/>.</param>
/// <param name="Text">What to say.</param>
public sealed record UserTimer(int Id, string Owner, TimeSpan Due, string Text);
