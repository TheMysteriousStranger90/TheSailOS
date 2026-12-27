namespace TheSailOS.Core.Shell.Commands.Network;

/// <summary>Who may offer a service on which port.</summary>
internal static class ServerPort
{
    private const int FirstUserPort = 1024;

    /// <exception cref="UnauthorizedAccessException">The port is reserved for administrators, as in Unix.</exception>
    public static void RequireAllowed(int port, ShellSession session)
    {
        if (port < FirstUserPort && !session.Identity.IsAdministrator)
        {
            throw new UnauthorizedAccessException($"only an administrator can listen on ports below {FirstUserPort}");
        }
    }
}
