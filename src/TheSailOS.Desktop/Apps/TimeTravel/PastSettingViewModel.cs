namespace TheSailOS.Desktop.Apps.TimeTravel;

/// <summary>A setting that had another value at the chosen moment.</summary>
/// <param name="Name">Its name in the file or in the command <c>settings</c>.</param>
/// <param name="Then">The value of then.</param>
/// <param name="Now">The value of today.</param>
/// <param name="IsSystem">Whether it concerns everybody.</param>
public sealed record PastSettingViewModel(string Name, string Then, string Now, bool IsSystem);
