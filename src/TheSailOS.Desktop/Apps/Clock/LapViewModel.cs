namespace TheSailOS.Desktop.Apps.Clock;

/// <param name="Title">Which one it is.</param>
/// <param name="Time">How long it took.</param>
/// <param name="Total">The time at its end.</param>
public sealed record LapViewModel(string Title, string Time, string Total);
