using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>Services Avalonia asks for that mean nothing here: window icons and cursor shapes.</summary>
internal sealed class PlatformStubs : IPlatformIconLoader, IWindowIconImpl, ICursorFactory, ICursorImpl
{
    public IWindowIconImpl LoadIcon(string fileName) => this;

    public IWindowIconImpl LoadIcon(Stream stream) => this;

    public IWindowIconImpl LoadIcon(IBitmapImpl bitmap) => this;

    public ICursorImpl GetCursor(StandardCursorType cursorType) => this;

    public ICursorImpl CreateCursor(Bitmap cursor, PixelPoint hotSpot) => this;

    public void Save(Stream outputStream)
    {
    }

    public void Dispose()
    {
    }
}
