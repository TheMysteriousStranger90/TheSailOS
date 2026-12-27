namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>A browser that shows the desktop. <see cref="RemoteScreen"/> has the lock for everything here.</summary>
internal sealed class ScreenViewer(RemoteScreen screen, string userName)
{
    private volatile ScreenEnd _end;

    public string UserName => userName;

    /// <summary>Why it is over, or <see cref="ScreenEnd.None"/>.</summary>
    public ScreenEnd EndReason => _end;

    /// <summary>What the mouse looks like now, until it was sent.</summary>
    public string? Cursor { get; set; }

    /// <summary>What was copied on the desktop, until it was sent.</summary>
    public string? Clipboard { get; set; }

    public void End(ScreenEnd reason) => screen.End(this, reason);

    /// <summary>Only for <see cref="RemoteScreen"/>.</summary>
    internal void SetEnd(ScreenEnd reason) => _end = reason;
}
