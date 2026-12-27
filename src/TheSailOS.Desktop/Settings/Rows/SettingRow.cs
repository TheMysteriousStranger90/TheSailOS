using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>One line of the settings: a text on the left and something to change it on the right.</summary>
/// <param name="text">Its name and a hint in a language.</param>
public abstract partial class SettingRow(Func<TextSet, SettingText> text) : ObservableObject
{
    private SettingsSection? _section;

    public string Title => text(Section.Context.Texts).Title;

    public string Hint => text(Section.Context.Texts).Hint;

    /// <summary>It changes the system for everybody, so an administrator has to allow it.</summary>
    public bool IsSystem { get; init; }

    /// <summary>Whether the search finds it. Lines about one user or one disk come and go.</summary>
    public bool IsSearchable { get; set; } = true;

    public bool IsEnabled => !IsSystem || Section.Owner.IsUnlocked;

    /// <summary>The search has led here.</summary>
    [ObservableProperty]
    public partial bool IsFound { get; set; }

    internal SettingsSection Section
    {
        get => _section ?? throw new InvalidOperationException("The row does not belong to a section yet.");
        set => _section = value;
    }

    /// <summary>What the search looks at: the texts in all languages.</summary>
    internal IReadOnlyList<string> Keywords =>
        [.. Enum.GetValues<InterfaceLanguage>().Select(TextSet.For).Select(text).SelectMany(words => new[] { words.Title, words.Hint })];

    /// <summary>Reads everything again. Views ask only for what they show.</summary>
    public virtual void Refresh() => OnPropertyChanged(string.Empty);
}
