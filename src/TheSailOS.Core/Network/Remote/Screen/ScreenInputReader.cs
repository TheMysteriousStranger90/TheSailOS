using System.Buffers.Binary;
using System.Text;

namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>Reads what the page reports. It comes from another machine, so nothing in it is believed.</summary>
internal static class ScreenInputReader
{
    private const byte Mouse = 1;
    private const byte Wheel = 2;
    private const byte Key = 3;
    private const byte Clipboard = 4;
    private const byte Drawn = 5;
    private const int MaximumCode = 24;
    private const int MaximumText = 16;
    private const int MaximumLines = 100;

    /// <summary>Whether the page only says that it has drawn a frame.</summary>
    public static bool IsDrawn(ReadOnlySpan<byte> message) => message is [Drawn];

    /// <returns><see langword="null"/> if it makes no sense.</returns>
    public static ScreenInput? Read(ReadOnlySpan<byte> message) => message switch
    {
        [Mouse, _, _, _, _, var buttons, var modifiers] => new ScreenInput(
            ScreenInputKind.Mouse,
            X: BinaryPrimitives.ReadUInt16LittleEndian(message[1..]),
            Y: BinaryPrimitives.ReadUInt16LittleEndian(message[3..]),
            Buttons: buttons & 7,
            Modifiers: modifiers & 7),
        [Wheel, var lines, var modifiers] => new ScreenInput(ScreenInputKind.Wheel, Lines: Math.Clamp((int)(sbyte)lines, -MaximumLines, MaximumLines), Modifiers: modifiers & 7),
        [Key, var modifiers, var length, ..] when length is > 0 and <= MaximumCode && message.Length >= 3 + length && message.Length <= 3 + length + MaximumText => new ScreenInput(
            ScreenInputKind.Key,
            Modifiers: modifiers & 7,
            Code: Encoding.ASCII.GetString(message.Slice(3, length)),
            Text: Encoding.UTF8.GetString(message[(3 + length)..])),
        [Clipboard, ..] => new ScreenInput(ScreenInputKind.Clipboard, Text: Encoding.UTF8.GetString(message[1..]).Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\0", "", StringComparison.Ordinal)),
        _ => null,
    };
}
