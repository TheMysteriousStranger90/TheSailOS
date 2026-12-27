using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <param name="Bounds">The device pixels that may change.</param>
/// <param name="Mask">How much of each of them may change, or <see langword="null"/>; covers at least <paramref name="Bounds"/>.</param>
/// <param name="Region">Limits the change to several rectangles, or <see langword="null"/>.</param>
internal readonly record struct Clip(PixelRect Bounds, CoverageMask? Mask, Region? Region);
