namespace TheSailOS.Core.Security;

/// <summary>What someone wants to do with a file or directory. The values are the Unix ones.</summary>
[Flags]
public enum Access
{
    None = 0,

    /// <summary>Go into a directory to reach what is inside.</summary>
    Enter = 1,

    /// <summary>Change a file; create, rename and delete in a directory.</summary>
    Write = 2,

    /// <summary>Read a file; list a directory.</summary>
    Read = 4,
}
