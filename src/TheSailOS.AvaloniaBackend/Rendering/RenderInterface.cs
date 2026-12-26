using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Imaging;
using TheSailOS.AvaloniaBackend.Text;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Creates the drawing objects of this backend for Avalonia.</summary>
internal sealed class RenderInterface : IPlatformRenderInterface
{
    public bool SupportsIndividualRoundRects => true;

    public AlphaFormat DefaultAlphaFormat => AlphaFormat.Premul;

    public PixelFormat DefaultPixelFormat => PixelFormat.Bgra8888;

    public bool SupportsRegions => true;

    public IGeometryImpl CreateEllipseGeometry(Rect rect) => PathGeometryImpl.FromEllipse(rect);

    public IGeometryImpl CreateLineGeometry(Point p1, Point p2) => PathGeometryImpl.FromLine(p1, p2);

    public IGeometryImpl CreateRectangleGeometry(Rect rect) => PathGeometryImpl.FromRectangle(new RoundedRect(rect));

    public IStreamGeometryBuilder CreateStreamGeometryBuilder(IGeometryImpl? source = null) => new PathGeometryImpl.Builder();

    public IGeometryImpl CreateGeometryGroup(FillRule fillRule, IReadOnlyList<IGeometryImpl> children) =>
        new GeometryGroupImpl([.. children.Cast<GeometryImpl>()], fillRule);

    public IGeometryImpl CreateCombinedGeometry(GeometryCombineMode combineMode, IGeometryImpl g1, IGeometryImpl g2) =>
        GeometryImpl.Combine((GeometryImpl)g1, (GeometryImpl)g2, combineMode);

    public IGeometryImpl BuildGlyphRunGeometry(GlyphRun glyphRun) =>
        new GlyphRunImpl(glyphRun.GlyphTypeface, glyphRun.FontRenderingEmSize, glyphRun.GlyphInfos, glyphRun.BaselineOrigin).ToGeometry();

    public IGlyphRunImpl CreateGlyphRun(
        GlyphTypeface glyphTypeface, double fontRenderingEmSize, IReadOnlyList<GlyphInfo> glyphInfos, Point baselineOrigin) =>
        new GlyphRunImpl(glyphTypeface, fontRenderingEmSize, glyphInfos, baselineOrigin);

    public IRenderTargetBitmapImpl CreateRenderTargetBitmap(PixelSize size, Vector dpi) => new BitmapImpl(size, dpi);

    public IWriteableBitmapImpl CreateWriteableBitmap(PixelSize size, Vector dpi, PixelFormat format, AlphaFormat alphaFormat) =>
        new BitmapImpl(size, dpi);

    public IPlatformRenderInterfaceContext CreateBackendContext(IPlatformGraphicsContext? graphicsApiContext) => new RenderInterfaceContext();

    public bool IsSupportedBitmapPixelFormat(PixelFormat format) => format == PixelFormat.Bgra8888;

    public IPlatformRenderInterfaceRegion CreateRegion() => new RegionImpl();

    public IBitmapImpl LoadBitmap(string fileName) => Load(fileName);

    public IBitmapImpl LoadBitmap(Stream stream) => Load(stream);

    /// <summary>Copies pixels. Avalonia converts all formats but the two known here itself.</summary>
    public IBitmapImpl LoadBitmap(PixelFormat format, AlphaFormat alphaFormat, IntPtr data, PixelSize size, Vector dpi, int stride)
    {
        if (format != PixelFormat.Bgra8888 && format != PixelFormat.Rgba8888)
        {
            throw new NotSupportedException($"Pixels in the format {format} are not supported.");
        }

        var buffer = new PixelBuffer(size.Width, size.Height);
        for (int y = 0; y < size.Height; y++)
        {
            Marshal.Copy(data + (y * stride), buffer.Pixels, y * size.Width, size.Width);
        }

        foreach (ref int pixel in buffer.Pixels.AsSpan())
        {
            uint color = (uint)pixel;
            if (format == PixelFormat.Rgba8888)
            {
                color = (color & 0xFF00FF00) | ((color >> 16) & 0xFF) | ((color & 0xFF) << 16);
            }

            pixel = (int)(alphaFormat switch
            {
                AlphaFormat.Opaque => color | 0xFF000000,
                AlphaFormat.Unpremul => PixelMath.Scale(color | 0xFF000000, color >> 24),
                _ => color,
            });
        }

        return new BitmapImpl(buffer, dpi);
    }

    public IWriteableBitmapImpl LoadWriteableBitmapToWidth(Stream stream, int width, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        ToWidth(Load(stream), width, interpolationMode);

    public IWriteableBitmapImpl LoadWriteableBitmapToHeight(Stream stream, int height, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        ToHeight(Load(stream), height, interpolationMode);

    public IWriteableBitmapImpl LoadWriteableBitmap(string fileName) => Load(fileName);

    public IWriteableBitmapImpl LoadWriteableBitmap(Stream stream) => Load(stream);

    public IBitmapImpl LoadBitmapToWidth(Stream stream, int width, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        ToWidth(Load(stream), width, interpolationMode);

    public IBitmapImpl LoadBitmapToHeight(Stream stream, int height, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        ToHeight(Load(stream), height, interpolationMode);

    public IBitmapImpl ResizeBitmap(IBitmapImpl bitmapImpl, PixelSize destinationSize, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        ((BitmapImpl)bitmapImpl).Resize(destinationSize, interpolationMode);

    private static BitmapImpl Load(string fileName)
    {
        using FileStream stream = File.OpenRead(fileName);
        return Load(stream);
    }

    private static BitmapImpl Load(Stream stream)
    {
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        byte[] file = memory.ToArray();
        return file.AsSpan().StartsWith(PngDecoder.Signature)
            ? new BitmapImpl(PngDecoder.Decode(file), new Vector(96, 96))
            : file.AsSpan().StartsWith(JpegDecoder.Signature) ? new BitmapImpl(JpegDecoder.Decode(file), new Vector(96, 96))
            : throw new InvalidDataException("Only PNG and JPEG images can be loaded.");
    }

    private static BitmapImpl ToWidth(BitmapImpl image, int width, BitmapInterpolationMode interpolation) =>
        image.Resize(new PixelSize(width, Math.Max(1, (int)Math.Round((double)image.Buffer.Height * width / image.Buffer.Width))), interpolation);

    private static BitmapImpl ToHeight(BitmapImpl image, int height, BitmapInterpolationMode interpolation) =>
        image.Resize(new PixelSize(Math.Max(1, (int)Math.Round((double)image.Buffer.Width * height / image.Buffer.Height)), height), interpolation);
}
