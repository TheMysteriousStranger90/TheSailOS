using System.Windows.Input;

namespace TheSailOS.Desktop.Windows;

public sealed record WorkspaceChoice(string Text, ICommand Command);
