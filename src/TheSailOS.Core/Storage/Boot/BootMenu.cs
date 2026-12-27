using System.Globalization;
using System.Text;

namespace TheSailOS.Core.Storage.Boot;

/// <summary>What the menu of the boot loader Limine offers when the computer starts from the disk.</summary>
/// <param name="Kernel">The file of the system.</param>
/// <param name="Previous">The file of the version before, or <see langword="null"/>.</param>
/// <param name="Width">The width of the screen, or 0 for what the computer prefers.</param>
/// <param name="Height">The height of the screen, or 0.</param>
public sealed record BootMenu(string Kernel, string? Previous = null, int Width = 0, int Height = 0)
{
    /// <summary>
    /// Every menu is as long as this. So a new one is written over the old one without changing the size of the file, and a
    /// power failure cannot leave a computer that does not start.
    /// </summary>
    public const int Length = 4096;

    private const string Mark = "# TheSailOS starts";
    private const string None = "-";

    /// <summary>The sizes in the menu, for a screen on which the chosen one does not work.</summary>
    public static IReadOnlyList<(int Width, int Height)> Sizes { get; } = [(1920, 1080), (1600, 900), (1280, 720), (1024, 768)];

    private bool HasSize => Width > 0 && Height > 0;

    /// <summary>Reads what <see cref="ToBytes"/> has written.</summary>
    /// <returns><see langword="null"/> if somebody else has written it.</returns>
    public static BootMenu? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string line = text.Split('\n', 2)[0].TrimEnd('\r');
        return line.StartsWith(Mark, StringComparison.Ordinal)
            && line[Mark.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var kernel, var previous, var width, var height]
            && IsFileName(kernel) && (previous == None || IsFileName(previous))
            && int.TryParse(width, NumberStyles.None, CultureInfo.InvariantCulture, out int x)
            && int.TryParse(height, NumberStyles.None, CultureInfo.InvariantCulture, out int y)
                ? new BootMenu(kernel, previous == None ? null : previous, x, y)
                : null;
    }

    /// <summary>The file for the boot loader.</summary>
    public byte[] ToBytes()
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{Mark} {Kernel} {Previous ?? None} {Width} {Height}\n");
        text.Append("# Written by the system. Change the size of the screen in Settings, Display.\ntimeout: 3\n");
        Add(text, "TheSailOS", Kernel, HasSize ? (Width, Height) : null);
        if (HasSize)
        {
            Add(text, "TheSailOS, automatic screen", Kernel, null);
        }

        foreach ((int width, int height) in Sizes)
        {
            Add(text, $"TheSailOS, {width} x {height}", Kernel, (width, height));
        }

        if (Previous is not null)
        {
            Add(text, "TheSailOS, previous version", Previous, null);
        }

        byte[] file = new byte[Length];
        file.AsSpan().Fill((byte)'\n');
        Encoding.ASCII.GetBytes(text.ToString(), file);
        return file;
    }

    private static bool IsFileName(string name) => name.All(static letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-' or '_');

    private static void Add(StringBuilder text, string title, string kernel, (int Width, int Height)? size)
    {
        text.Append(CultureInfo.InvariantCulture, $"\n/{title}\n    protocol: limine\n    path: boot():/boot/{kernel}\n");
        if (size is var (width, height))
        {
            text.Append(CultureInfo.InvariantCulture, $"    resolution: {width}x{height}x32\n");
        }
    }
}
