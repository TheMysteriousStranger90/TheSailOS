namespace TheSailOS.Core.Storage;

/// <summary>How the files are kept on a stick or a disc.</summary>
public enum MediaFormat
{
    /// <summary>Another one, for example exFAT, NTFS or ext4. It cannot be opened.</summary>
    Unknown,
    Fat,
    Iso9660,

    /// <summary>The simple file system of Linux.</summary>
    Ext2,

    /// <summary>
    /// Something newer that can be read as ext2. Cosmos does not know what is new and would damage it by writing: the journal
    /// of ext3, for example, or the index of large directories.
    /// </summary>
    Ext2ReadOnly,
}
