using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>A bitmap in memory; the same class serves as writeable bitmap and as render target.</summary>
internal class BitmapImpl(PixelSize size, Vector dpi) : IWriteableBitmapImpl, IRenderTargetBitmapImpl, IPixelSource
{
    public PixelBuffer Buffer { get; } = new(size.Width, size.Height);

    public Vector Dpi => dpi;

    public PixelSize PixelSize => size;

    public int Version { get; private set; }

    public PixelFormat? Format => PixelFormat.Bgra8888;

    public AlphaFormat? AlphaFormat => Avalonia.Platform.AlphaFormat.Premul;

    public IDrawingContextImpl CreateDrawingContext() => new DrawingContextImpl(Buffer, () => Version++);

    public ILockedFramebuffer Lock() => new LockedBuffer(this);

    public void Save(Stream stream, BitmapEncoderOptions? options = null) =>
        throw new NotSupportedException("Saving bitmaps is not supported yet.");

    public void Dispose() => GC.SuppressFinalize(this);

    private sealed class LockedBuffer(BitmapImpl owner) : ILockedFramebuffer
    {
        private GCHandle _handle = GCHandle.Alloc(owner.Buffer.Pixels, GCHandleType.Pinned);

        public IntPtr Address => _handle.AddrOfPinnedObject();

        public PixelSize Size => owner.PixelSize;

        public int RowBytes => owner.PixelSize.Width * sizeof(int);

        public Vector Dpi => owner.Dpi;

        public PixelFormat Format => PixelFormat.Bgra8888;

        public AlphaFormat AlphaFormat => AlphaFormat.Premul;

        public void Dispose()
        {
            if (_handle.IsAllocated)
            {
                _handle.Free();
                owner.Version++;
            }
        }
    }
}
