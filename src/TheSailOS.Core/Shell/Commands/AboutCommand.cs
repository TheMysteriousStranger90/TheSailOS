namespace TheSailOS.Core.Shell.Commands;

public sealed class AboutCommand : IShellCommand
{
    public string Name => "about";

    public string Summary => "Shows the version of the system and who made it";

    public string Usage => "about";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Output.WriteLine($"{ProductInfo.Name} {ProductInfo.Version}");
        context.Output.WriteLine("An operating system in C# on Cosmos gen3 and .NET 10");
        context.Output.WriteLine($"Developed by {ProductInfo.Developer}, {ProductInfo.Years}");
        context.Output.WriteLine($"  {ProductInfo.DeveloperSite}");
        context.Output.WriteLine($"  {ProductInfo.DeveloperCode}");
        context.Output.WriteLine($"  {ProductInfo.DeveloperMail}");
        return ExitCode.Success;
    }
}
