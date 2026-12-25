namespace TheSailOS.Core.Shell.Commands;

public sealed class AboutCommand : IShellCommand
{
    public string Name => "about";

    public string Summary => "Shows the system name and version";

    public string Usage => "about";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Output.WriteLine($"{ProductInfo.Name} {ProductInfo.Version}");
        context.Output.WriteLine("An operating system in C# on Cosmos gen3 and .NET 10");
        return ExitCode.Success;
    }
}
