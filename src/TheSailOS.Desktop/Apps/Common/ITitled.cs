using System.ComponentModel;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>An application whose window is named after what is in it.</summary>
public interface ITitled : INotifyPropertyChanged
{
    /// <summary>For example the name of a file, or <see langword="null"/> for the name of the application only.</summary>
    string? WindowTitle { get; }
}
