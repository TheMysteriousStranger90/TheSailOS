using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.System;

/// <summary>Erases a USB stick. The desktop does the same in the application for disks.</summary>
public sealed class FormatStickCommand(VolumeManager volumes) : IShellCommand
{
    public string Name => "formatstick";

    public IReadOnlyList<string> OtherNames => ["mkfs"];

    public string Summary => "Erases a USB stick and makes it empty and readable";

    public string Usage => "formatstick [-t fat|ext2] [-n name] <stick>, for example formatstick -n MUSIC usb0; 'disks' lists them";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!CommandOptions.TryParse(context.Arguments, "", "tn", out CommandOptions? options) || options.Operands is not [var disk]
            || (options.Get('t') ?? "fat") is not ("fat" or "ext2"))
        {
            return ExitCode.InvalidUsage;
        }

        MediaFormat format = options.Get('t') == "ext2" ? MediaFormat.Ext2 : MediaFormat.Fat;
        if (volumes.FindFormatProblem(context.Session.Identity, disk) is { } problem)
        {
            context.Error.WriteLine($"{Name}: {disk} cannot be formatted, {problem}");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"This erases everything on {disk}. It cannot be undone.");
        if (context.Terminal.Prompt.ReadLine($"Type {disk} to continue: ").Trim() != disk)
        {
            context.Output.WriteLine("Nothing was changed.");
            return ExitCode.Failure;
        }

        volumes.Format(context.Session.Identity, disk, format, options.Get('n') ?? "");
        context.Output.WriteLine($"{disk} is empty now.");
        return ExitCode.Success;
    }
}
