namespace TheSailOS.Core.Windowing;

/// <summary>Alt+Tab: goes through the windows of the current virtual desktop, the last used one first.</summary>
public sealed class WindowSwitcher(WindowManager manager)
{
    private int _selected;

    /// <summary>The windows to choose from; empty when nothing is being chosen.</summary>
    public IReadOnlyList<ManagedWindow> Choices { get; private set; } = [];

    public bool IsOpen => Choices.Count > 0;

    public ManagedWindow? Selected => IsOpen ? Choices[_selected] : null;

    /// <summary>Opens the choice, or goes on in it.</summary>
    /// <param name="step">1 for the next window, -1 for the one before.</param>
    public void Move(int step)
    {
        if (!IsOpen)
        {
            Choices = [.. manager.Windows.Where(window => window.Workspace == manager.CurrentWorkspace).Reverse()];

            // The first one is already active, unless all are minimized.
            _selected = manager.Active is null ? -Math.Max(step, 0) : 0;
        }

        if (IsOpen)
        {
            _selected = (_selected + step + Choices.Count) % Choices.Count;
        }
    }

    /// <summary>Alt was let go: shows the chosen window.</summary>
    public void Accept()
    {
        ManagedWindow? selected = Selected;
        Cancel();
        if (selected is not null && manager.Windows.Contains(selected))
        {
            manager.Activate(selected);
        }
    }

    public void Cancel() => Choices = [];
}
