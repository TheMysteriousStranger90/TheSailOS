namespace TheSailOS.Core.Shell;

/// <summary>What a command gets for one run. Commands write here, never to <see cref="Console"/>.</summary>
public sealed record CommandContext(IReadOnlyList<string> Arguments, TextWriter Output, TextWriter Error);
