using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>The colours packages may name. Those of the theme follow it.</summary>
internal static class AppColors
{
    private static readonly IBrush s_wrong = new ImmutableSolidColorBrush(Colors.Magenta);

    /// <summary>The name of a colour of the theme, or <see langword="null"/>.</summary>
    public static string? GetKey(string name) => name switch
    {
        "text" => "Sail.Text",
        "muted" => "Sail.Muted",
        "accent" => "Sail.Accent",
        "highlight" => "Sail.Highlight",
        "danger" => "Sail.Danger",
        "surface" => "Sail.Surface",
        "panel" => "Sail.Panel",
        "raised" => "Sail.Raised",
        _ => null,
    };

    public static IBrush Find(Control control, string name) =>
        GetKey(name) is { } key ? control.TryFindResource(key, control.ActualThemeVariant, out object? found) && found is IBrush brush ? brush : s_wrong
        : Color.TryParse(name, out Color color) ? new ImmutableSolidColorBrush(color)
        : s_wrong;
}
