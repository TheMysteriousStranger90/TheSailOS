using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps;

public sealed class ShortcutsViewModel : ObservableObject, IDisposable
{
    private readonly Localizer _localizer;

    public ShortcutsViewModel(DesktopContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _localizer = context.Localizer;
        _localizer.PropertyChanged += OnLanguageChanged;
    }

    public IReadOnlyList<Shortcut> Shortcuts
    {
        get
        {
            TextSet texts = _localizer.Current;
            return
            [
                new("Win", texts.ShortcutMenu),
                new("Alt + Tab", texts.ShortcutSwitch),
                new("Alt + A, D", texts.ShortcutSnap),
                new("Alt + W", texts.ShortcutUp),
                new("F11", texts.FullScreen),
                new("Alt + S", texts.ShortcutDown),
                new("Alt + Q", texts.ShortcutClose),
                new("Alt + 1 … 4", texts.ShortcutDesktops),
                new("Alt + N", texts.ShortcutNotifications),
                new("Alt + L", texts.ShortcutLock),
                new("Alt + P", texts.Apps.Screenshot),
                new("Alt + Shift", texts.ShortcutLayout),
                new("Alt + F1, F2 …", texts.ShortcutConsoles),
            ];
        }
    }

    public void Dispose() => _localizer.PropertyChanged -= OnLanguageChanged;

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs change) => OnPropertyChanged(nameof(Shortcuts));
}
