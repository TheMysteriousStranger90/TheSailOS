using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core.Preferences;

namespace TheSailOS.Desktop.Localization;

/// <summary>The texts in the chosen language. Views bind to <see cref="Current"/> and follow a change at once.</summary>
public sealed partial class Localizer : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Current))]
    public partial InterfaceLanguage Language { get; set; }

    public TextSet Current => TextSet.For(Language);
}
