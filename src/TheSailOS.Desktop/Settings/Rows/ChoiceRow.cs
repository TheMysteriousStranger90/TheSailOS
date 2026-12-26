using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>Several things of which one is chosen.</summary>
public sealed class ChoiceRow(Func<TextSet, SettingText> text, IReadOnlyList<OptionViewModel> options) : SettingRow(text)
{
    public IReadOnlyList<OptionViewModel> Options => options;

    public override void Refresh()
    {
        base.Refresh();
        foreach (OptionViewModel option in options)
        {
            option.Refresh();
        }
    }
}
