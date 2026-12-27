using TheSailOS.Core.Lua;
using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Packages;

/// <summary>A command that a package brings with it.</summary>
internal sealed class PackageRunner(SystemRuntime runtime, InstalledPackage package) : IShellCommand
{
    public string Name => package.Name;

    public string Summary => package.Manifest.Description;

    public string Usage => $"{package.Name} [arguments...]";

    public int Execute(CommandContext context) => LuaRunner.Run(
        runtime, context, new PackageAccess(context.Session, package), runtime.Packages.ReadMain(context.Session, package), package.Manifest.Main, context.Arguments, package.Name);
}
