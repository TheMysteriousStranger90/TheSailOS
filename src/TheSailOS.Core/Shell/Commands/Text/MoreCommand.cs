using TheSailOS.Core.Shell.Editing;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class MoreCommand(FileService files) : IShellCommand
{
    private const string Hint = "-- Space: next page, Enter: next line, Q: stop --";

    public string Name => "more";

    public IReadOnlyList<string> OtherNames => ["less"];

    public string Summary => "Shows a long text page by page, for example: help all | more";

    public string Usage => "more [file...]";

    public bool RequiresScreen => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (TextSource.Read(context, files, context.Arguments) is not { Count: > 0 } sources)
        {
            return ExitCode.InvalidUsage;
        }

        ILineScreen screen = context.Screen;
        int freeRows = screen.Height - 1;
        foreach (string line in sources.SelectMany(source => source.Lines))
        {
            int rows = 1 + (Math.Max(0, line.Length - 1) / screen.Width);
            if (rows > freeRows)
            {
                int? more = AskForRows(screen);
                if (more is null)
                {
                    return ExitCode.Success;
                }

                freeRows = more.Value;
            }

            context.Output.WriteLine(line);
            freeRows -= rows;
        }

        return ExitCode.Success;
    }

    /// <returns>How many rows to go on, or <see langword="null"/> to stop.</returns>
    private static int? AskForRows(ILineScreen screen)
    {
        screen.Write(Hint);
        while (true)
        {
            ConsoleKeyInfo key = screen.ReadKey();
            int? rows = key.Key switch
            {
                ConsoleKey.Spacebar or ConsoleKey.PageDown => screen.Height - 1,
                ConsoleKey.Enter or ConsoleKey.DownArrow => 1,
                ConsoleKey.Q or ConsoleKey.C or ConsoleKey.Escape => 0,
                _ => null,
            };
            if (rows is null)
            {
                continue;
            }

            screen.SetCursor(0, screen.CursorTop);
            screen.Write(new string(' ', Hint.Length));
            screen.SetCursor(0, screen.CursorTop);
            return rows == 0 ? null : rows;
        }
    }
}
