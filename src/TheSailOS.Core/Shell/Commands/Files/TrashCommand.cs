using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class TrashCommand(TrashBin trash) : IShellCommand
{
    public string Name => "trash";

    public string Summary => "Deletes files so that they can be brought back";

    public string Usage => "trash <path...>, or trash -l to list, trash -r <number> to bring back, trash -e to empty";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ShellSession session = context.Session;
        switch (context.Arguments)
        {
            case ["-l"]:
                foreach (TrashItem item in trash.List(session))
                {
                    context.Output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{item.Id,4}  {item.Deleted:yyyy-MM-dd HH:mm}  {item.Origin}"));
                }

                return ExitCode.Success;

            case ["-r", var number]:
                TrashItem? wanted = trash.List(session).FirstOrDefault(item => item.Id.ToString(CultureInfo.InvariantCulture) == number);
                if (wanted is null)
                {
                    context.Error.WriteLine($"{Name}: there is no {number} in the trash");
                    return ExitCode.Failure;
                }

                context.Output.WriteLine(trash.Restore(session, wanted));
                return ExitCode.Success;

            case ["-e"]:
                if (!context.Terminal.Confirm("Delete everything in the trash for good?"))
                {
                    return ExitCode.Failure;
                }

                trash.Empty(session);
                return ExitCode.Success;

            case [] or [['-', ..], ..]:
                return ExitCode.InvalidUsage;

            default:
                foreach (string path in context.Arguments)
                {
                    trash.Add(session, session.Resolve(path));
                }

                return ExitCode.Success;
        }
    }
}
