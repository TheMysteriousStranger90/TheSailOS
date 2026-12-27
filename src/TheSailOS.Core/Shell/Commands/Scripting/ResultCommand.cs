namespace TheSailOS.Core.Shell.Commands.Scripting;

/// <summary><c>true</c> and <c>false</c>.</summary>
public sealed class ResultCommand(bool result) : IShellCommand
{
    public string Name => result ? "true" : "false";

    public string Summary => result ? "Does nothing and succeeds" : "Does nothing and fails";

    public string Usage => Name;

    public int Execute(CommandContext context) => result ? ExitCode.Success : ExitCode.Failure;
}
