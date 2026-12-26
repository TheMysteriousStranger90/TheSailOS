namespace TheSailOS.Desktop.Apps.Common;

public enum FileKind
{
    Folder,
    Text,
    Script,
    Picture,
    Sound,
    Other,

    /// <summary>Files packed into one. It can be unpacked.</summary>
    Archive,
}
