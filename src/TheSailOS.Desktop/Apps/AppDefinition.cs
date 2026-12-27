using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps;

/// <summary>An application of the desktop.</summary>
/// <param name="Id">Its name in the preferences and the log.</param>
/// <param name="Icon">An outline from <c>Theme/Icons.axaml</c>.</param>
/// <param name="Title">Its name for people.</param>
/// <param name="Description">What it is for, in a few words.</param>
/// <param name="Create">Makes the view model of a new window. <c>App.axaml</c> has the view for it.</param>
/// <param name="Width">The width of a new window without its frame.</param>
/// <param name="Height">The height of a new window.</param>
/// <param name="IsPinned">Whether it is in the dock of a new user.</param>
public sealed record AppDefinition(
    string Id,
    string Icon,
    Func<TextSet, string> Title,
    Func<TextSet, string> Description,
    Func<DesktopViewModel, object> Create,
    int Width,
    int Height,
    bool IsPinned = true);
