using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>A bitmap whose pixels are in managed memory.</summary>
internal interface IPixelSource
{
    PixelBuffer Buffer { get; }

    /// <summary>The image reduced to half its size <paramref name="level"/> times.</summary>
    PixelBuffer GetLevel(int level);
}
