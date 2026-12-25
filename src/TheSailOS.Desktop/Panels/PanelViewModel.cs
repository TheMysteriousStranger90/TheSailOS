using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Panels;

/// <summary>What opens under one of the buttons in the corner.</summary>
public abstract class PanelViewModel(DesktopContext context) : ObservableObject
{
    /// <summary>For the log.</summary>
    public abstract string Id { get; }

    public Localizer L => Context.Localizer;

    protected DesktopContext Context { get; } = context;

    /// <summary>Called twice a second while it is open.</summary>
    public virtual void Refresh()
    {
    }

    public virtual void OnClosed()
    {
    }
}
