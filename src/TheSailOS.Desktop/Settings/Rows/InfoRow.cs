using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>Something to read.</summary>
public sealed class InfoRow(Func<TextSet, SettingText> text, Func<string> value) : SettingRow(text)
{
    public string Value => value();
}
