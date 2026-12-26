namespace TheSailOS.Core.Storage;

/// <summary>How the files are kept on a stick or a disc.</summary>
public enum MediaFormat
{
    /// <summary>Another one, for example exFAT or NTFS. It cannot be opened.</summary>
    Unknown,
    Fat,
    Iso9660,
}
