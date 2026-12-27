using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

internal sealed class StubCommand(string name, Func<CommandContext, int>? body = null) : IShellCommand
{
    public string Name => name;

    public string Summary => $"Summary of {name}";

    public string Usage => $"{name} <value>";

    public bool RequiresAdministrator { get; init; }

    public bool RequiresPresence { get; init; }

    public int Execute(CommandContext context) => body?.Invoke(context) ?? ExitCode.Success;
}
