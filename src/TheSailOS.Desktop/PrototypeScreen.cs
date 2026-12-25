using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace TheSailOS.Desktop;

/// <summary>Creates the prototype view with its view model.</summary>
public static class PrototypeScreen
{
    public static Control Create(PrototypeViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        viewModel.ThemeChanged += (_, _) =>
            Application.Current!.RequestedThemeVariant = viewModel.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        return new PrototypeView { DataContext = viewModel };
    }
}
