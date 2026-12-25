namespace TheSailOS.Core.Shell;

/// <summary>Exit codes shared by all commands; the values follow the Unix convention.</summary>
public static class ExitCode
{
    public const int Success = 0;

    public const int Failure = 1;

    /// <summary>The arguments are wrong. The interpreter then prints the usage of the command.</summary>
    public const int InvalidUsage = 2;

    public const int CommandNotFound = 127;
}
