using System.Text;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// Understands what a Telnet client sends: keys as a VT100 has them, and orders of the protocol in between (RFC 854,
/// 1073).
/// </summary>
internal sealed class TelnetDecoder(Action<ConsoleKeyInfo> press, Action<int, int> resize)
{
    /// <summary>Begins an order of the protocol.</summary>
    private const byte Order = 255;
    private const byte Dont = 254;
    private const byte Will = 251;
    private const byte Details = 250;
    private const byte Interrupt = 244;
    private const byte EndOfDetails = 240;
    private const byte WindowSize = 31;
    private const char Escape = '\u001b';
    private const int MaximumDetails = 64;
    private const int MaximumSequence = 12;

    private static readonly Dictionary<string, ConsoleKey> s_keys = new()
    {
        ["A"] = ConsoleKey.UpArrow, ["B"] = ConsoleKey.DownArrow, ["C"] = ConsoleKey.RightArrow, ["D"] = ConsoleKey.LeftArrow,
        ["H"] = ConsoleKey.Home, ["F"] = ConsoleKey.End, ["1~"] = ConsoleKey.Home, ["2~"] = ConsoleKey.Insert, ["3~"] = ConsoleKey.Delete,
        ["4~"] = ConsoleKey.End, ["5~"] = ConsoleKey.PageUp, ["6~"] = ConsoleKey.PageDown, ["7~"] = ConsoleKey.Home, ["8~"] = ConsoleKey.End,
        ["P"] = ConsoleKey.F1, ["Q"] = ConsoleKey.F2, ["R"] = ConsoleKey.F3, ["S"] = ConsoleKey.F4,
        ["11~"] = ConsoleKey.F1, ["12~"] = ConsoleKey.F2, ["13~"] = ConsoleKey.F3, ["14~"] = ConsoleKey.F4,
        ["15~"] = ConsoleKey.F5, ["17~"] = ConsoleKey.F6, ["18~"] = ConsoleKey.F7, ["19~"] = ConsoleKey.F8,
        ["20~"] = ConsoleKey.F9, ["21~"] = ConsoleKey.F10, ["23~"] = ConsoleKey.F11, ["24~"] = ConsoleKey.F12,
    };

    private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
    private readonly List<byte> _details = [];
    private readonly StringBuilder _sequence = new();
    private State _state;
    private bool _wasReturn;

    private enum State
    {
        Text,
        Order,

        /// <summary>The option that somebody will or will not have.</summary>
        Option,
        Details,
        OrderInDetails,
    }

    /// <summary>Takes a piece of what has arrived. It may end anywhere.</summary>
    public void Decode(ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
        {
            Decode(value);
        }
    }

    /// <summary>Nothing has come for a while: an Escape at the end was the key itself, not the beginning of another one.</summary>
    public void Flush()
    {
        if (_sequence.Length == 0)
        {
            return;
        }

        string rest = _sequence.ToString(1, _sequence.Length - 1);
        _sequence.Clear();
        Press(Escape, ConsoleKey.Escape);
        foreach (char character in rest)
        {
            Type(character);
        }
    }

    private void Decode(byte value)
    {
        switch (_state)
        {
            case State.Text when value == Order:
                _state = State.Order;
                break;
            case State.Text:
                Read(value);
                break;
            case State.Order when value == Order:
                // Twice stands for the byte itself.
                Read(value);
                _state = State.Text;
                break;
            case State.Order when value is >= Will and <= Dont:
                _state = State.Option;
                break;
            case State.Order when value == Details:
                _details.Clear();
                _state = State.Details;
                break;
            case State.Order:
                _state = State.Text;
                if (value == Interrupt)
                {
                    Type('\u0003');
                }

                break;
            case State.Option:
                // Whatever the client offers, everything it needs was said at the beginning. An answer could go on forever.
                _state = State.Text;
                break;
            case State.Details when value == Order:
                _state = State.OrderInDetails;
                break;
            case State.Details:
                AddDetail(value);
                break;
            case State.OrderInDetails when value == Order:
                AddDetail(value);
                _state = State.Details;
                break;
            default:
                _state = State.Text;
                if (value == EndOfDetails && _details is [WindowSize, var widthHigh, var widthLow, var heightHigh, var heightLow])
                {
                    resize((widthHigh << 8) | widthLow, (heightHigh << 8) | heightLow);
                }

                break;
        }
    }

    private void AddDetail(byte value)
    {
        if (_details.Count < MaximumDetails)
        {
            _details.Add(value);
        }
    }

    private void Read(byte value)
    {
        Span<char> characters = stackalloc char[2];
        int count = _decoder.GetChars([value], characters, flush: false);
        for (int i = 0; i < count; i++)
        {
            Read(characters[i]);
        }
    }

    private void Read(char character)
    {
        if (_sequence.Length > 0)
        {
            ReadSequence(character);
        }
        else if (character == Escape)
        {
            _sequence.Append(character);
        }
        else
        {
            Type(character);
        }
    }

    private void ReadSequence(char character)
    {
        _sequence.Append(character);
        if (_sequence.Length == 2)
        {
            if (character is '[' or 'O')
            {
                return;
            }

            // Alt and a key.
            _sequence.Clear();
            if (character == Escape)
            {
                Press(Escape, ConsoleKey.Escape);
                _sequence.Append(Escape);
            }
            else if (char.IsAsciiLetterOrDigit(character))
            {
                press(new ConsoleKeyInfo(character, GetKey(character), char.IsAsciiLetterUpper(character), alt: true, control: false));
            }

            return;
        }

        bool isOver = char.IsAsciiLetter(character) || character == '~';
        if (!isOver && _sequence.Length < MaximumSequence)
        {
            return;
        }

        // Such as "1;5C" for Ctrl and the right arrow.
        string text = _sequence.ToString(2, _sequence.Length - 2);
        _sequence.Clear();
        int modifiers = 0;
        int semicolon = text.IndexOf(';', StringComparison.Ordinal);
        if (semicolon >= 0 && semicolon + 2 < text.Length + 1 && semicolon + 1 < text.Length && char.IsAsciiDigit(text[semicolon + 1]))
        {
            modifiers = text[semicolon + 1] - '1';
            text = (text[^1] == '~' ? text[..semicolon] : "") + text[^1];
        }

        if (isOver && text == "Z")
        {
            press(new ConsoleKeyInfo('\t', ConsoleKey.Tab, shift: true, alt: false, control: false));
        }
        else if (isOver && s_keys.TryGetValue(text, out ConsoleKey key))
        {
            press(new ConsoleKeyInfo('\0', key, (modifiers & 1) != 0, (modifiers & 2) != 0, (modifiers & 4) != 0));
        }
    }

    private void Type(char character)
    {
        bool wasReturn = _wasReturn;
        _wasReturn = character == '\r';
        switch (character)
        {
            case '\0' or '\n' when wasReturn:
                // The second half of a line end.
                break;
            case '\0':
                break;
            case '\r' or '\n':
                Press('\r', ConsoleKey.Enter);
                break;
            case '\t':
                Press('\t', ConsoleKey.Tab);
                break;
            case '\b' or '\u007f':
                Press('\b', ConsoleKey.Backspace);
                break;
            case < ' ':
                char letter = (char)(character + '@');
                press(new ConsoleKeyInfo(character, GetKey(letter), shift: false, alt: false, control: true));
                break;
            default:
                press(new ConsoleKeyInfo(character, GetKey(character), char.IsAsciiLetterUpper(character), alt: false, control: false));
                break;
        }
    }

    private void Press(char character, ConsoleKey key) => press(new ConsoleKeyInfo(character, key, shift: false, alt: false, control: false));

    private static ConsoleKey GetKey(char character) => character switch
    {
        >= 'a' and <= 'z' => ConsoleKey.A + (character - 'a'),
        >= 'A' and <= 'Z' => ConsoleKey.A + (character - 'A'),
        >= '0' and <= '9' => ConsoleKey.D0 + (character - '0'),
        ' ' => ConsoleKey.Spacebar,
        _ => ConsoleKey.None,
    };
}
