using Avalonia;
using Avalonia.Markup.Xaml;

namespace TheSailOS.Desktop;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
}
