namespace TheSailOS.Core.Shell.Syntax;

/// <param name="Kind">What is redirected.</param>
/// <param name="Target">The file; empty for <see cref="RedirectionKind.ErrorToOutput"/>.</param>
internal sealed record Redirection(RedirectionKind Kind, ShellWord Target);
