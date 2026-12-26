namespace TheSailOS.Core.History;

/// <summary>What happened to one file, directory or setting. Each kind says how to go back.</summary>
public enum ChangeKind
{
    /// <summary>It did not exist before. For a copied directory there is one change for all of it.</summary>
    Create,

    /// <summary>A file got other contents.</summary>
    Write,

    /// <summary>Something was added to the end of a file: before, it was shorter.</summary>
    Append,

    Delete,
    DeleteDirectory,

    /// <summary>It was moved or renamed.</summary>
    Move,

    /// <summary>A setting of the system got another value.</summary>
    Setting,

    /// <summary>Nothing changed: the user has marked this moment.</summary>
    Snapshot,
}
