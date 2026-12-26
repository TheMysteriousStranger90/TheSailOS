using System.Globalization;
using TheSailOS.Core.Applications;
using TheSailOS.Core.History;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.TimeTravel;

public sealed class VersionsCommand(SailSystem system) : IShellCommand
{
    private const int ContextLines = 3;

    public string Name => "versions";

    public string Summary => "Lists, shows, compares or deletes earlier versions of a file";

    public string Usage => "versions <file>, -p <number> to show one, -d <number> to compare it with now, -x to delete all for good";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "x", "pd", out CommandOptions? options) || options.Operands is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        SailPath path = context.Session.Resolve(name);
        if (options.Has('x'))
        {
            return Forget(context, path);
        }

        IReadOnlyList<FileVersion> versions = system.TimeMachine.GetVersions(context.Session.Identity, path);
        if (options.Get('p') is { } shown)
        {
            context.Output.Write(ReadText(context, Find(versions, shown)));
            return ExitCode.Success;
        }

        if (options.Get('d') is { } compared)
        {
            FileVersion version = Find(versions, compared);
            string current = system.Store.FileExists(path) ? TextFiles.Decode(system.Files.ReadAllBytes(context.Session.Identity, path)) : "";
            WriteDifferences(context, ReadText(context, version), current);
            return ExitCode.Success;
        }

        if (versions.Count == 0)
        {
            context.Error.WriteLine($"{Name}: {path} has no earlier versions");
            return ExitCode.Failure;
        }

        foreach (FileVersion version in versions)
        {
            string since = version.Since is { } time ? StepText.FormatTime(time, system.Clock) : "?";
            string note = version.IsLost ? "  (not kept)" : "";
            context.Output.WriteLine(
                $"{version.Number,4}  {since,-19} to {StepText.FormatTime(version.Until, system.Clock)}  {version.Size,9}  replaced by {version.User}{note}");
        }

        return ExitCode.Success;
    }

    private static FileVersion Find(IReadOnlyList<FileVersion> versions, string number) =>
        versions.FirstOrDefault(version => version.Number.ToString(CultureInfo.InvariantCulture) == number)
        ?? throw new ArgumentException($"There is no version {number}.");

    private static void WriteDifferences(CommandContext context, string old, string current)
    {
        foreach (ComparedLine line in TextComparison.Shorten(TextComparison.Compare(old, current), ContextLines))
        {
            context.Terminal.ThrowIfInterrupted();
            context.Output.WriteLine(line.State switch
            {
                LineState.Added => $"+ {line.Text}",
                LineState.Removed => $"- {line.Text}",
                LineState.Skipped => $"... {line.OldNumber} lines are the same",
                _ => $"  {line.Text}",
            });
        }
    }

    private string ReadText(CommandContext context, FileVersion version) =>
        TextFiles.Decode(system.TimeMachine.Read(context.Session.Identity, version));

    private int Forget(CommandContext context, SailPath path)
    {
        if (!context.Terminal.Confirm($"Delete all earlier versions of {path} for good? The file itself stays."))
        {
            return ExitCode.Failure;
        }

        system.TimeMachine.Forget(context.Session.Identity, path);
        system.Log.Write(EventLevel.Info, context.Session.UserName, "Earlier versions deleted for good");
        return ExitCode.Success;
    }
}
