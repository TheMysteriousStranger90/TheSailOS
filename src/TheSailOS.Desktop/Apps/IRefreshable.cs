namespace TheSailOS.Desktop.Apps;

/// <summary>An application that shows something that changes by itself.</summary>
public interface IRefreshable
{
    /// <summary>Called twice a second while its window can be seen.</summary>
    void Refresh();
}
