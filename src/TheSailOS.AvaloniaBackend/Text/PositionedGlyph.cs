using Avalonia;

namespace TheSailOS.AvaloniaBackend.Text;

/// <param name="Index">The glyph in the font.</param>
/// <param name="Position">Its origin on the baseline, in the coordinates of the run.</param>
internal readonly record struct PositionedGlyph(ushort Index, Point Position);
