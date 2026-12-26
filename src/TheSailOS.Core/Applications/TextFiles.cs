using System.Text;

namespace TheSailOS.Core.Applications;

/// <summary>Turns the contents of a file into text.</summary>
public static class TextFiles
{
    /// <exception cref="InvalidDataException">The file has something else in it.</exception>
    public static string Decode(byte[] contents)
    {
        ArgumentNullException.ThrowIfNull(contents);

        // Texts have no zeros; pictures and programs always do.
        if (contents.Contains((byte)0))
        {
            throw new InvalidDataException("This is not a text file.");
        }

        ReadOnlySpan<byte> text = contents;
        return Encoding.UTF8.GetString(text.StartsWith(Encoding.UTF8.Preamble) ? text[Encoding.UTF8.Preamble.Length..] : text);
    }
}
