using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Text;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Creates the drawing objects of this backend for Avalonia. Loading image files is not supported yet.</summary>
internal sealed class RenderInterface : IPlatformRenderInterface
{
    public bool SupportsIndividualRoundRects => true;

    public AlphaFormat DefaultAlphaFormat => AlphaFormat.Premul;

    public PixelFormat DefaultPixelFormat => PixelFormat.Bgra8888;

    public bool SupportsRegions => false;

    public IGeometryImpl CreateEllipseGeometry(Rect rect) => PathGeometryImpl.FromEllipse(rect);

    public IGeometryImpl CreateLineGeometry(Point p1, Point p2) => PathGeometryImpl.FromLine(p1, p2);

    public IGeometryImpl CreateRectangleGeometry(Rect rect) => PathGeometryImpl.FromRectangle(new RoundedRect(rect));

    public IStreamGeometryBuilder CreateStreamGeometryBuilder(IGeometryImpl? source = null) => new PathGeometryImpl.Builder();

    public IGeometryImpl CreateGeometryGroup(FillRule fillRule, IReadOnlyList<IGeometryImpl> children) =>
        new GeometryGroupImpl([.. children.Cast<GeometryImpl>()], fillRule);

    /// <summary>Only the union is exact; the other modes fall back to simple approximations for now.</summary>
    public IGeometryImpl CreateCombinedGeometry(GeometryCombineMode combineMode, IGeometryImpl g1, IGeometryImpl g2) =>
        combineMode == GeometryCombineMode.Union
            ? CreateGeometryGroup(FillRule.NonZero, [g1, g2])
            : CreateGeometryGroup(FillRule.EvenOdd, [g1, g2]);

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

    public IPlatformRenderInterfaceRegion CreateRegion() => throw new NotSupportedException();

    public IBitmapImpl LoadBitmap(string fileName) => throw LoadingNotSupported();

    public IBitmapImpl LoadBitmap(Stream stream) => throw LoadingNotSupported();

    public IBitmapImpl LoadBitmap(PixelFormat format, AlphaFormat alphaFormat, IntPtr data, PixelSize size, Vector dpi, int stride) =>
        throw LoadingNotSupported();

    public IWriteableBitmapImpl LoadWriteableBitmapToWidth(Stream stream, int width, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        throw LoadingNotSupported();

    public IWriteableBitmapImpl LoadWriteableBitmapToHeight(Stream stream, int height, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        throw LoadingNotSupported();

    public IWriteableBitmapImpl LoadWriteableBitmap(string fileName) => throw LoadingNotSupported();

    public IWriteableBitmapImpl LoadWriteableBitmap(Stream stream) => throw LoadingNotSupported();

    public IBitmapImpl LoadBitmapToWidth(Stream stream, int width, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        throw LoadingNotSupported();

    public IBitmapImpl LoadBitmapToHeight(Stream stream, int height, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        throw LoadingNotSupported();

    public IBitmapImpl ResizeBitmap(IBitmapImpl bitmapImpl, PixelSize destinationSize, BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.HighQuality) =>
        throw LoadingNotSupported();

    private static NotSupportedException LoadingNotSupported() => new("Loading images is not supported yet.");
}
