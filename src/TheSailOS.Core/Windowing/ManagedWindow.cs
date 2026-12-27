namespace TheSailOS.Core.Windowing;

/// <summary>What the <see cref="WindowManager"/> knows about a window. Only the manager changes it.</summary>
public sealed class ManagedWindow
{
    internal ManagedWindow(int id, string appId, WindowBounds bounds, int minimumWidth, int minimumHeight, int workspace)
    {
        Id = id;
        AppId = appId;
        NormalBounds = bounds;
        MinimumWidth = minimumWidth;
        MinimumHeight = minimumHeight;
        Workspace = workspace;
    }

    public int Id { get; }

    /// <summary>The application it belongs to.</summary>
    public string AppId { get; }

    public int MinimumWidth { get; }

    public int MinimumHeight { get; }

    /// <summary>The place it returns to when it no longer fills a part of the desktop.</summary>
    public WindowBounds NormalBounds { get; internal set; }

    public WindowPlacement Placement { get; internal set; }

    /// <summary>What it returns to when it no longer fills the screen.</summary>
    internal WindowPlacement PlacementBefore { get; set; }

    public bool IsMinimized { get; internal set; }

    /// <summary>The virtual desktop it is on, from 0.</summary>
    public int Workspace { get; internal set; }
}
