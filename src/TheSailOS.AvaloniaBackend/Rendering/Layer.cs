using Avalonia.Media;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>A temporary surface that is laid over the one below it when it is finished.</summary>
/// <param name="Parent">The surface below.</param>
/// <param name="ParentClip">The clip to restore.</param>
/// <param name="IsSeparate">False if nothing had to be separated and drawing went on below.</param>
/// <param name="Opacity">From 0 to 255.</param>
/// <param name="Mask">Its alpha is multiplied into the layer, or <see langword="null"/>.</param>
/// <param name="Effect">A blur or a shadow, or <see langword="null"/>.</param>
/// <param name="EffectScale">How large the units of the effect are in device pixels.</param>
internal sealed record Layer(
    Surface Parent, Clip ParentClip, bool IsSeparate, uint Opacity = 255, Paint? Mask = null, IEffect? Effect = null, double EffectScale = 1);
