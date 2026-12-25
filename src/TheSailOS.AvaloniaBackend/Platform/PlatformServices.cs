using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>Mouse pointers, and window icons, which nobody shows: the only window fills the screen.</summary>
internal sealed class PlatformServices : IPlatformIconLoader, IWindowIconImpl, ICursorFactory
{
    public IWindowIconImpl LoadIcon(string fileName) => this;

    public IWindowIconImpl LoadIcon(Stream stream) => this;

    public IWindowIconImpl LoadIcon(IBitmapImpl bitmap) => this;

    public ICursorImpl GetCursor(StandardCursorType cursorType) => new CursorImpl(cursorType);

    public ICursorImpl CreateCursor(Bitmap cursor, PixelPoint hotSpot)
    {
        // Drawing it gives the pixels without a look into the internals of Avalonia.
        var image = new RenderTargetBitmap(cursor.PixelSize);
        using (Avalonia.Media.DrawingContext context = image.CreateDrawingContext())
        {
            context.DrawImage(cursor, new Rect(cursor.PixelSize.ToSize(1)));
        }

        var pixels = new PixelBuffer(cursor.PixelSize.Width, cursor.PixelSize.Height);
        unsafe
        {
            fixed (int* target = pixels.Pixels)
            {
                image.CopyPixels(new PixelRect(cursor.PixelSize), (IntPtr)target, pixels.Pixels.Length * sizeof(int), pixels.Width * sizeof(int));
            }
        }

        return new CursorImpl(null, pixels, hotSpot);
    }

    public void Save(Stream outputStream)
    {
    }
}
