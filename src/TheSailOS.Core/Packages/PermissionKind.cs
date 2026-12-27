namespace TheSailOS.Core.Packages;

/// <summary>What a package may ask for. Without a permission it reaches only its own files.</summary>
public enum PermissionKind
{
    /// <summary>Files in a directory.</summary>
    Read,

    /// <summary>Files in a directory, also to change and delete them.</summary>
    Write,

    /// <summary>A server.</summary>
    Network,

    /// <summary>A command, which then has all rights of the user.</summary>
    Run,

    /// <summary>Messages to the user.</summary>
    Notify,

    /// <summary>Sounds.</summary>
    Sound,
}
