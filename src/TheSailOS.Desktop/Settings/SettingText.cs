namespace TheSailOS.Desktop.Settings;

/// <summary>What a line of the settings says.</summary>
/// <param name="Title">A few words.</param>
/// <param name="Hint">What it does, if the title does not say it.</param>
public sealed record SettingText(string Title, string Hint = "");
