namespace TheSailOS.Desktop.Apps.Common;

/// <summary>An application that may have something to lose when its window closes.</summary>
public interface ICloseGuard
{
    /// <summary>Asks the user if necessary.</summary>
    /// <returns>Whether the window may close.</returns>
    Task<bool> CanCloseAsync();
}
