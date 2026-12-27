namespace TheSailOS.Core.Shell.Commands.System;

/// <summary>Puts the system of the disc onto the disk. The one before stays in the menu of the boot loader.</summary>
public sealed class UpdateSystemCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "updatesystem";

    public string Summary => "Installs the TheSailOS of the disc in the drive over the one on the disk";

    public string Usage => "updatesystem";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        if (!runtime.Disks.HasBootMenu)
        {
            context.Error.WriteLine($"{Name}: this computer does not start from the disk of the system");
            return ExitCode.Failure;
        }

        try
        {
            context.Output.WriteLine(
                runtime.UpdateSystem(context.Session.UserName, ProgressLine.Create(context.Output))
                    ? "The next start uses the new system. The menu of the boot loader still has the one before."
                    : "The disk has this system already.");
            return ExitCode.Success;
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            context.Error.WriteLine($"{Name}: {exception.Message}");
            return ExitCode.Failure;
        }
    }
}
