using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Images;

/// <summary>Shows a picture and the others in its directory.</summary>
public sealed partial class ImagesViewModel(DesktopViewModel desktop) : ObservableObject, IFileApp, ITitled, IDisposable
{
    private static readonly double[] s_zooms = [0.1, 0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4, 8];

    private IReadOnlyList<SailPath> _pictures = [];
    private SailPath? _path;
    private bool _isDisposed;

    public Localizer L => desktop.L;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPicture))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(Width))]
    [NotifyPropertyChangedFor(nameof(Height))]
    public partial Bitmap? Picture { get; private set; }

    /// <summary>The size in relation to the picture, or <see langword="null"/> to fill the window.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFitting))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(Width))]
    [NotifyPropertyChangedFor(nameof(Height))]
    public partial double? Zoom { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    public bool HasPicture => Picture is not null;

    public bool IsFitting => Zoom is null;

    public double Width => (Picture?.Size.Width ?? 0) * (Zoom ?? 1);

    public double Height => (Picture?.Size.Height ?? 0) * (Zoom ?? 1);

    public bool HasOthers => _pictures.Count > 1;

    public string? WindowTitle => _path?.Name;

    public string StatusText => Picture is { } picture
        ? $"{picture.PixelSize.Width} × {picture.PixelSize.Height}   {(Zoom is { } zoom ? $"{(int)(zoom * 100)} %" : L.Current.Apps.Fit)}   {Position}"
        : "";

    private string Position => _path is null || _pictures.Count == 0 ? "" : $"{_pictures.Index().FirstOrDefault(pair => pair.Item == _path).Index + 1} / {_pictures.Count}";

    private FileService Files => desktop.Context.Runtime.System.Files;

    public void Open(SailPath path) => _ = LoadAsync(path);

    public void Dispose()
    {
        _isDisposed = true;
        Picture?.Dispose();
    }

    [RelayCommand]
    public void ZoomIn() => Zoom = s_zooms.FirstOrDefault(zoom => zoom > (Zoom ?? 1), s_zooms[^1]);

    [RelayCommand]
    public void ZoomOut() => Zoom = s_zooms.LastOrDefault(zoom => zoom < (Zoom ?? 1), s_zooms[0]);

    [RelayCommand]
    public void Fit() => Zoom = null;

    [RelayCommand]
    public void ShowRealSize() => Zoom = 1;

    [RelayCommand]
    public void ShowNext() => Move(1);

    [RelayCommand]
    public void ShowPrevious() => Move(-1);

    [RelayCommand]
    public void UseAsWallpaper()
    {
        if (_path is { } path)
        {
            desktop.Change(desktop.Preferences with { Wallpaper = WallpaperScene.Picture, WallpaperFile = path.Value });
        }
    }

    private void Move(int step)
    {
        if (_pictures.Count > 0)
        {
            int index = _pictures.Index().FirstOrDefault(pair => pair.Item == _path).Index;
            Open(_pictures[(index + step + _pictures.Count) % _pictures.Count]);
        }
    }

    private async Task LoadAsync(SailPath path)
    {
        _path = path;
        Message = null;
        OnPropertyChanged(nameof(WindowTitle));
        try
        {
            (Bitmap picture, IReadOnlyList<SailPath> others) = await desktop.Context.RunAsync("images", () => (
                PictureLoader.Load(desktop, path),
                (IReadOnlyList<SailPath>)[.. Files.List(desktop.Session.Identity, path.Parent)
                    .Where(entry => FileKinds.Get(entry) == FileKind.Picture).Select(entry => entry.Path)]));

            // Somebody may have gone on, or closed the window, before this one was ready.
            if (_isDisposed || path != _path)
            {
                picture.Dispose();
                return;
            }

            Bitmap? old = Picture;
            _pictures = others;
            Picture = picture;
            Zoom = null;
            old?.Dispose();
            OnPropertyChanged(nameof(HasOthers));
            OnPropertyChanged(nameof(StatusText));
            desktop.Context.Host.Log("images shows a picture");
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            Message = exception.Message;
        }
    }
}
