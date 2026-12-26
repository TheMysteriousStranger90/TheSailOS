using Avalonia.Media.Imaging;
using TheSailOS.Core.Preferences;

namespace TheSailOS.Desktop.Controls;

/// <summary>What the wallpaper shows.</summary>
/// <param name="Scene">The motif.</param>
/// <param name="Theme">The colours belong to the picture: it is drawn anew when they change.</param>
/// <param name="Accent">The colour of the sails.</param>
/// <param name="Picture">The own picture, or <see langword="null"/> while there is none.</param>
public sealed record Backdrop(WallpaperScene Scene, DesktopTheme Theme, AccentColor Accent, Bitmap? Picture = null);
