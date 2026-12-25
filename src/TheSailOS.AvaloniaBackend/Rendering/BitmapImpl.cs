using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Imaging;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>A bitmap in memory; the same class serves as writeable bitmap and as render target.</summary>
internal class BitmapImpl(PixelBuffer buffer, Vector dpi) : IWriteableBitmapImpl, IRenderTargetBitmapImpl, IPixelSource
{
    private readonly List<PixelBuffer> _levels = [];
    private int _levelsVersion;

    public BitmapImpl(PixelSize size, Vector dpi)
        : this(new PixelBuffer(size.Width, size.Height), dpi)
    {
    }

    public PixelBuffer Buffer => buffer;

    public Vector Dpi => dpi;

    public PixelSize PixelSize => new(buffer.Width, buffer.Height);

    public int Version { get; private set; }

    public PixelFormat? Format => PixelFormat.Bgra8888;

    public AlphaFormat? AlphaFormat => Avalonia.Platform.AlphaFormat.Premul;

    public IDrawingContextImpl CreateDrawingContext() => new DrawingContextImpl(Buffer, _ => Version++);

    public ILockedFramebuffer Lock() => new LockedBuffer(this);

    public PixelBuffer GetLevel(int level)
    {
        if (_levelsVersion != Version)
        {
            _levels.Clear();
            _levelsVersion = Version;
        }

        PixelBuffer result = Buffer;
        for (int i = 0; i < level && (result.Width > 1 || result.Height > 1); i++)
        {
            if (i == _levels.Count)
            {
                _levels.Add(ImageReducer.Halve(result));
            }

            result = _levels[i];
        }

        return result;
    }

    /// <summary>Always writes a PNG file.</summary>
    public void Save(Stream stream, BitmapEncoderOptions? options = null) => PngEncoder.Encode(Buffer, stream);

    public BitmapImpl Resize(PixelSize newSize, BitmapInterpolationMode interpolation)
    {
        var result = new BitmapImpl(newSize, dpi);
        double stepX = (double)Buffer.Width / newSize.Width;
        double stepY = (double)Buffer.Height / newSize.Height;
        var sampler = new BitmapSampler(this, Math.Max(stepX, stepY), interpolation);
        for (int y = 0; y < newSize.Height; y++)
        {
            Span<int> row = result.Buffer.Row(y);
            for (int x = 0; x < row.Length; x++)
            {
                row[x] = (int)sampler.Sample((x + 0.5) * stepX, (y + 0.5) * stepY);
            }
        }

        return result;
    }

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
