using System.Globalization;
using TheSailOS.Core.History;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Time;

namespace TheSailOS.Core.Shell.Commands.TimeTravel;

public sealed class RestoreCommand(SailSystem system) : IShellCommand
{
    public string Name => "restore";

    public string Summary => "Brings back an earlier state of a file, a directory or the settings";

    public string Usage => "restore [-n version | -t \"2026-12-31 23:59\" | -b step] <path>, or -s instead of the path for the settings";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "s", "ntb", out CommandOptions? options)
            || options.Operands.Count != (options.Has('s') ? 0 : 1)
            || "ntb".Count(options.Has) > 1
            || !options.TryGetCount('n', 1, out int number)
            || !options.TryGetCount('b', 0, out int step))
        {
            return ExitCode.InvalidUsage;
        }

        int? moment = options.Has('b') ? step : null;
        if (options.Get('t') is { } text)
        {
            if (!TimeInput.TryParse(text, out DateTime local))
            {
                return ExitCode.InvalidUsage;
            }

            moment = system.TimeMachine.FindMoment(new DateTimeOffset(local, system.Clock.Offset));
        }

        return options.Has('s') ? RestoreSettings(context, moment) : RestoreFile(context, context.Session.Resolve(options.Operands[0]), moment, number);
    }

    private int RestoreFile(CommandContext context, SailPath path, int? moment, int number)
    {
        TimeMachine machine = system.TimeMachine;
        if (moment is null)
        {
            if (IsDirectory(context.Session.Identity, path))
            {
                context.Error.WriteLine($"{Name}: say to which time {path} should go back, with -t or -b");
                return ExitCode.InvalidUsage;
            }

            if (machine.GetVersions(context.Session.Identity, path).FirstOrDefault(version => version.Number == number) is not { } wanted)
            {
                context.Error.WriteLine($"{Name}: there is no such version of {path}");
                return ExitCode.Failure;
            }

            return Report(context, path, machine.Restore(context.Session.Identity, path, wanted) ? 1 : 0);
        }

        return Report(context, path, machine.Restore(context.Session.Identity, path, moment.Value));
    }

    /// <exception cref="UnauthorizedAccessException">The user may not even know whether it exists.</exception>
    private bool IsDirectory(Identity identity, SailPath path)
    {
        try
        {
            return system.Files.GetEntry(identity, path).IsDirectory;
        }
        catch (IOException)
        {
            // It is gone; the time machine may still have it.
            return false;
        }
    }

    private static int Report(CommandContext context, SailPath path, int count)
    {
        context.Output.WriteLine(count == 0 ? $"{path} is already as it was." : $"{count.ToString(CultureInfo.InvariantCulture)} restored. undo takes it back.");
        return ExitCode.Success;
    }

    private int RestoreSettings(CommandContext context, int? moment)
    {
        if (moment is null)
        {
            return ExitCode.InvalidUsage;
        }

        int count = system.TimeMachine.RestoreSettings(context.Session.Identity, moment.Value);
        if (count > 0)
        {
            system.Log.Write(EventLevel.Info, context.Session.UserName, $"{count} settings restored");
        }

        context.Output.WriteLine(count == 0 ? "The settings are already as they were." : $"{count} settings restored. undo takes it back.");
        return ExitCode.Success;
    }
}
