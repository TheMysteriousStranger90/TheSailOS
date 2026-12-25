using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

/// <summary>A text a command works on: a file, or what comes through a pipe.</summary>
/// <param name="Name">The file as typed, or an empty string for a pipe.</param>
/// <param name="Text">The contents.</param>
internal sealed record TextSource(string Name, string Text)
{
    /// <summary>The lines without their ends.</summary>
    public IEnumerable<string> Lines
    {
        get
        {
            using var reader = new StringReader(Text);
            while (reader.ReadLine() is { } line)
            {
                yield return line;
            }
        }
    }

    /// <summary>Reads the files, or the pipe if none is named.</summary>
    /// <returns>Nothing if there is neither; the command then shows its usage instead of waiting for the keyboard.</returns>
    /// <exception cref="IOException">One of the files is not a text.</exception>
    public static IReadOnlyList<TextSource> Read(CommandContext context, FileService files, IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return context.Input is null ? [] : [new TextSource("", context.Input.ReadToEnd())];
        }

        var sources = new List<TextSource>();
        foreach (string name in names)
        {
            context.Terminal.ThrowIfInterrupted();
            byte[] contents = files.ReadAllBytes(context.Session.Identity, context.Session.Resolve(name));
            sources.Add(contents.Contains((byte)0)
                ? throw new IOException($"{name} is not a text file")
                : new TextSource(name, Encoding.UTF8.GetString(contents)));
        }

        return sources;
    }
}
