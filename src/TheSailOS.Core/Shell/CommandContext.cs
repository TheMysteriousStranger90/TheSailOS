namespace TheSailOS.Core.Shell;

/// <summary>What a command gets for one run. Commands write here, never to <see cref="Console"/>.</summary>
public sealed record CommandContext(IReadOnlyList<string> Arguments, ShellTerminal Terminal, ShellSession Session)
{
    public TextWriter Output => Terminal.Output;

    public TextWriter Error => Terminal.Error;
}
