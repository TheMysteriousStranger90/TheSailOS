using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>Begins a group of lines, some of which may come and go.</summary>
public sealed class HeadingRow : SettingRow
{
    public HeadingRow(Func<TextSet, SettingText> text)
        : base(text) => IsSearchable = false;

    /// <summary>What the lines below were made from; they are made anew when it changes.</summary>
    internal string? Signature { get; set; }

    /// <summary>How many lines below belong to it.</summary>
    internal int Count { get; set; }
}
