namespace TheSailOS.Core.Network.Web;

public enum DownloadState
{
    /// <summary>Others come first.</summary>
    Waiting,

    Running,

    /// <summary>The user has stopped it, or the system was turned off.</summary>
    Paused,

    Done,

    Failed,
}
