using System.Globalization;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Lua;

/// <summary>Installs programs for one user, shows what they may do, and helps to write new ones.</summary>
public sealed class PackageCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "package";

    public IReadOnlyList<string> OtherNames => ["pkg"];

    public string Summary => "Installs and removes programs from packages, and makes new ones";

    public string Usage => "package [list] | install [-y] <file or directory> | remove [-d] <name> | info <name or file> | allow <name> <number> | deny <name> <number> | new [-t command|app|game] <name> | pack <directory>";

    private PackageManager Packages => runtime.Packages;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string[] arguments = [.. context.Arguments];
        return arguments switch
        {
            [] or ["list"] => List(context),
            ["install", .. var rest] => Install(context, rest),
            ["remove", .. var rest] => Remove(context, rest),
            ["info", var name] => ShowInfo(context, name),
            ["allow", var name, var number] => Allow(context, name, number, isAllowed: true),
            ["deny", var name, var number] => Allow(context, name, number, isAllowed: false),
            ["new", .. var rest] => Create(context, rest),
            ["pack", var directory] => Pack(context, directory),
            _ => ExitCode.InvalidUsage,
        };
    }

    /// <summary>What a permission means for the user.</summary>
    private static string Explain(PackageRight permission) => permission.Kind switch
    {
        PermissionKind.Read => $"read files in {permission.Target}",
        PermissionKind.Write => $"read, change and delete files in {permission.Target}",
        PermissionKind.Network => permission.Target == "*" ? "talk to every server on the internet" : $"talk to {permission.Target}",
        PermissionKind.Run => $"run the command '{permission.Target}' with all your rights",
        PermissionKind.Notify => "send you messages",
        _ => "make sounds",
    };

    private int List(CommandContext context)
    {
        IReadOnlyList<InstalledPackage> all = Packages.List(context.Session);
        foreach (InstalledPackage package in all)
        {
            PackageManifest manifest = package.Manifest;
            context.Output.WriteLine($"{manifest.Name,-20} {manifest.Version,-8} {(manifest.Kind == PackageKind.App ? "app" : "command"),-8} {manifest.Description}");
        }

        if (all.Count == 0)
        {
            context.Output.WriteLine("You have no packages. 'package new' begins one, 'package install' adds one.");
        }

        return ExitCode.Success;
    }

    private int Install(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (!CommandOptions.TryParse(arguments, "y", "", out CommandOptions? options) || options.Operands is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        PackageDraft draft = Packages.Read(context.Session, context.Session.Resolve(name));
        PackageManifest manifest = draft.Manifest;
        InstalledPackage? old = Packages.Find(context.Session, manifest.Name);
        context.Output.WriteLine($"{manifest.Title} {manifest.Version}{(manifest.Author.Length > 0 ? $" by {manifest.Author}" : "")}{(old is null ? "" : $", replaces {old.Manifest.Version}")}");
        if (manifest.Description.Length > 0)
        {
            context.Output.WriteLine(manifest.Description);
        }

        // Of a newer version the user only has to look at what is new.
        PackageRight[] asked = [.. manifest.Permissions.Where(permission => old?.Manifest.Permissions.Contains(permission) != true)];
        if (asked.Length > 0)
        {
            context.Output.WriteLine(old is null ? "It wants to:" : "It now also wants to:");
            foreach (PackageRight permission in asked)
            {
                context.Output.WriteLine($"  {Explain(permission)}");
            }

            if (!options.Has('y') && !context.Terminal.Confirm("Allow this?"))
            {
                context.Error.WriteLine("Nothing was installed.");
                return ExitCode.Failure;
            }
        }

        Packages.Install(context.Session, draft, [.. asked, .. old?.Granted ?? []]);
        context.Output.WriteLine(manifest.Kind == PackageKind.App ? $"{manifest.Title} is in the menu of the desktop now." : $"Type '{manifest.Name}' to run it.");
        return ExitCode.Success;
    }

    private int Remove(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (!CommandOptions.TryParse(arguments, "d", "", out CommandOptions? options) || options.Operands is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        if (Find(context, name) is not { } package)
        {
            return ExitCode.Failure;
        }

        Packages.Remove(context.Session, package, options.Has('d'));
        context.Output.WriteLine(options.Has('d') ? $"{name} and its data are gone. 'undo' brings them back." : $"{name} is gone. What it has written is kept; -d deletes that too.");
        return ExitCode.Success;
    }

    private int ShowInfo(CommandContext context, string name)
    {
        InstalledPackage? package = Packages.Find(context.Session, name);
        PackageManifest manifest = package?.Manifest ?? Packages.Read(context.Session, context.Session.Resolve(name)).Manifest;
        context.Output.WriteLine($"{manifest.Title} ({manifest.Name} {manifest.Version}){(package is null ? ", not installed" : "")}");
        foreach (string line in new[] { manifest.Description, manifest.Author.Length > 0 ? $"By {manifest.Author}" : "" }.Where(static line => line.Length > 0))
        {
            context.Output.WriteLine(line);
        }

        for (int i = 0; i < manifest.Permissions.Count; i++)
        {
            PackageRight permission = manifest.Permissions[i];
            string state = package is null ? "" : package.Granted.Contains(permission) ? "allowed    " : "not allowed";
            context.Output.WriteLine($"  {i + 1}. {state} {Explain(permission)}");
        }

        return ExitCode.Success;
    }

    private int Allow(CommandContext context, string name, string text, bool isAllowed)
    {
        if (Find(context, name) is not { } package)
        {
            return ExitCode.Failure;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1 || number > package.Manifest.Permissions.Count)
        {
            context.Error.WriteLine($"{Name}: 'package info {name}' shows the numbers");
            return ExitCode.Failure;
        }

        PackageRight permission = package.Manifest.Permissions[number - 1];
        Packages.SetGranted(context.Session, package, isAllowed ? [.. package.Granted, permission] : [.. package.Granted.Where(granted => granted != permission)]);
        return ExitCode.Success;
    }

    private int Create(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (!CommandOptions.TryParse(arguments, "", "t", out CommandOptions? options) || options.Operands is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        SailPath directory = Packages.Create(context.Session, context.Session.CurrentDirectory, name, options.Get('t') ?? "command");
        context.Output.WriteLine($"{directory} has a package that works. Change {PackageManifest.FileName} and main.lua, then 'package install {name}'.");
        return ExitCode.Success;
    }

    private int Pack(CommandContext context, string directory)
    {
        context.Output.WriteLine(Packages.Pack(context.Session, context.Session.Resolve(directory)));
        return ExitCode.Success;
    }

    private InstalledPackage? Find(CommandContext context, string name)
    {
        InstalledPackage? package = Packages.Find(context.Session, name);
        if (package is null)
        {
            context.Error.WriteLine($"{Name}: you have no package '{name}'");
        }

        return package;
    }
}
