namespace TheSailOS.Desktop.Apps.TimeTravel;

/// <summary>A version of a file in the list beside the comparison.</summary>
/// <param name="Index">Its place on the timeline.</param>
/// <param name="Time">When it was written.</param>
/// <param name="Detail">Its size.</param>
public sealed record VersionRowViewModel(int Index, string Time, string Detail);
