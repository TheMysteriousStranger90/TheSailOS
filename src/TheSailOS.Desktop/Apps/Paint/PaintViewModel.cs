using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Drawing;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Paint;

/// <summary>Draws a picture.</summary>
public sealed partial class PaintViewModel : DocumentViewModel, IRefreshable
{
    private const int MaximumFileSize = 20 * 1024 * 1024;
    private const int NewWidth = 800;
    private const int NewHeight = 480;

    private static readonly uint[] s_colors =
    [
        0x202023, 0x6B7280, 0x9CA3AF, 0xFFFFFF, 0x68217A, 0xC084FC, 0x0D47A1, 0x1363D2, 0x7DB7FF,
        0x1B6B2F, 0x8FD694, 0xF5D76B, 0xF5B56B, 0xC2410C, 0xB3203A, 0xF08A9B, 0x7A4A2B, 0x0F766E,
    ];

    private static readonly int[] s_sizes = [1, 2, 4, 6, 10, 16, 24, 40];
    private static readonly int[] s_zooms = [1, 2, 4, 8];

    /// <summary>The text of the size does not follow the language by itself.</summary>
    private Core.Preferences.InterfaceLanguage _language;

    public PaintViewModel(DesktopViewModel desktop)
        : base(desktop, "paint", MaximumFileSize, ".png")
    {
        Tools =
        [
            new(this, DrawingTool.Pencil, "Pencil"), new(this, DrawingTool.Brush, "Brush"),
            new(this, DrawingTool.Eraser, "Eraser"), new(this, DrawingTool.Fill, "Bucket"),
            new(this, DrawingTool.Line, "Line"), new(this, DrawingTool.Rectangle, "Rectangle"),
            new(this, DrawingTool.Ellipse, "Ellipse"), new(this, DrawingTool.Picker, "Picker"),
        ];
        Swatches = [.. s_colors.Select(color => new SwatchViewModel(this, color))];
        _language = L.Language;
    }

    /// <summary>Raised with the part of the picture that has to be shown anew. The whole picture is another one if it is empty.</summary>
    public event Action<PixelArea>? Painted;

    public IReadOnlyList<ToolViewModel> Tools { get; }

    public IReadOnlyList<SwatchViewModel> Swatches { get; }

    public Picture Picture { get; private set; } = new(NewWidth, NewHeight);

    [ObservableProperty]
    public partial DrawingTool Tool { get; set; } = DrawingTool.Brush;

    /// <summary>0xFFRRGGBB.</summary>
    [ObservableProperty]
    public partial int Color { get; set; } = unchecked((int)0xFF68217A);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText))]
    public partial int Size { get; private set; } = 6;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomText))]
    public partial int Zoom { get; private set; } = 1;

    public string SizeText => $"{Size} px";

    public string ZoomText => $"{Zoom * 100} %";

    public string StatusText => TextSet.Format(Texts.PictureInfo, Picture.Width, Picture.Height);

    public bool CanUndo => Picture.CanUndo;

    public bool CanRedo => Picture.CanRedo;

    protected override bool IsChanged => Picture.IsChanged;

    public void Refresh()
    {
        if (_language != L.Language)
        {
            _language = L.Language;
            OnPropertyChanged(nameof(StatusText));
            foreach (ToolViewModel tool in Tools)
            {
                tool.Refresh();
            }
        }
    }

    /// <summary>The button of the mouse goes down on a pixel.</summary>
    public void Press(int x, int y)
    {
        if (Tool != DrawingTool.Picker)
        {
            Paint(Picture.Begin(Tool, x, y, Color, Size));
        }
        else if (x >= 0 && x < Picture.Width && y >= 0 && y < Picture.Height)
        {
            // Whoever takes a colour wants to paint with it next.
            Color = Picture[x, y];
            Tool = DrawingTool.Brush;
        }
    }

    public void Move(int x, int y) => Paint(Picture.Continue(x, y));

    public void Release()
    {
        Picture.End();
        NoteEdit();
    }

    [RelayCommand]
    public void Undo() => Exchange(Picture.Undo());

    [RelayCommand]
    public void Redo() => Exchange(Picture.Redo());

    [RelayCommand]
    public void Clear() => Exchange(Picture.Clear());

    [RelayCommand]
    public void ChangeSize(string step) => Size = Choose(s_sizes, Size, step);

    [RelayCommand]
    public void ChangeZoom(string step) => Zoom = Choose(s_zooms, Zoom, step);

    protected override bool IsWanted(FileEntry entry) => FileKinds.Get(entry) == FileKind.Picture;

    protected override void ShowNew() => Show(new Picture(NewWidth, NewHeight));

    protected override Action Read(SailPath path, byte[] contents)
    {
        Picture picture = PictureFile.Read(contents, L.Current.Settings.PictureTooLarge);
        return () => Show(picture);
    }

    protected override SailPath GetSavePath(SailPath path) => PictureFile.GetSavePath(path);

    protected override (Func<byte[]> Write, Action MarkSaved) PrepareSave()
    {
        Picture picture = Picture;
        picture.End();
        int[] pixels = picture.Pixels.ToArray();
        return (() => PictureFile.Write(picture.Width, picture.Height, pixels), () =>
        {
            // What was painted while the disk was busy is not in the file.
            if (picture.Pixels.SequenceEqual(pixels))
            {
                picture.MarkSaved();
            }
        });
    }

    partial void OnToolChanged(DrawingTool value)
    {
        foreach (ToolViewModel tool in Tools)
        {
            tool.Refresh();
        }
    }

    partial void OnColorChanged(int value)
    {
        foreach (SwatchViewModel swatch in Swatches)
        {
            swatch.Refresh();
        }
    }

    private static int Choose(int[] values, int current, string step) =>
        step == "+" ? values.FirstOrDefault(value => value > current, current) : values.LastOrDefault(value => value < current, current);

    private void Show(Picture picture)
    {
        Picture = picture;
        OnPropertyChanged(nameof(StatusText));
        Painted?.Invoke(default);
        NoteEdit();
    }

    private void Paint(PixelArea area)
    {
        if (!area.IsEmpty)
        {
            Painted?.Invoke(area);
        }
    }

    private void Exchange(PixelArea area)
    {
        Paint(area);
        NoteEdit();
    }

    private void NoteEdit()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        NoteChange();
    }
}
