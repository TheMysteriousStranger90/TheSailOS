using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Planning;

/// <param name="Path">Its file.</param>
/// <param name="Title">The first line with something in it. It may be empty.</param>
/// <param name="Text">The whole note.</param>
public sealed record Note(SailPath Path, string Title, string Text)
{
    /// <summary>What follows the title, on one line.</summary>
    public string Preview => string.Join(' ', Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1).Take(3));

    public static Note Create(SailPath path, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new Note(path, text.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0) ?? "", text);
    }
}
