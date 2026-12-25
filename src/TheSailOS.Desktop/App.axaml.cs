using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace TheSailOS.Desktop;

public sealed class App : Application
{
    /// <summary>Changes the colours of everything on the screen. Call it on the UI thread.</summary>
    public static void UseColors(bool isNight) =>
        Current!.RequestedThemeVariant = isNight ? ThemeVariant.Dark : ThemeVariant.Light;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);
}
