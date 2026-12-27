using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Files;

public sealed partial class FolderView : UserControl
{
    private FolderViewModel? _folder;

    public FolderView()
    {
        InitializeComponent();
        List.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
        List.DoubleTapped += (_, args) =>
        {
            if (args.Source is Control { DataContext: FileItemViewModel item })
            {
                (DataContext as FolderViewModel)?.Open(item);
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_folder is not null)
        {
            _folder.PropertyChanged -= OnFolderChanged;
        }

        _folder = DataContext as FolderViewModel;
        if (_folder is not null)
        {
            _folder.PropertyChanged += OnFolderChanged;
        }
    }

    /// <summary>The line with the focus may be gone with the old list; the keys stay with the new one.</summary>
    private void OnFolderChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(FolderViewModel.Items) && !PathBox.IsFocused && !FindBox.IsFocused && IsKeyboardFocusWithin)
        {
            Dispatcher.UIThread.Post(() => List.Focus(), DispatcherPriority.Input);
        }
    }

    private void OnListKey(object? sender, KeyEventArgs args)
    {
        if (DataContext is not FolderViewModel folder)
        {
            return;
        }

        if (args.Key is Key.Down or Key.Up && folder.Selection.Count == 0 && folder.Items.Count > 0)
        {
            // The keys begin at the first file; from there the list goes on by itself.
            folder.Selection.Add(folder.Items[0]);
            List.ContainerFromIndex(0)?.Focus();
            args.Handled = true;
            return;
        }

        ICommand? command = (args.Key, args.KeyModifiers) switch
        {
            (Key.Enter, KeyModifiers.None) => folder.OpenSelectedCommand,
            (Key.Back, KeyModifiers.None) => folder.GoUpCommand,
            (Key.Delete, KeyModifiers.None) => folder.DeleteCommand,
            (Key.F2, KeyModifiers.None) => folder.RenameCommand,
            (Key.F5, KeyModifiers.None) => folder.ReloadCommand,
            (Key.C, KeyModifiers.Control) => folder.CopyCommand,
            (Key.X, KeyModifiers.Control) => folder.CutCommand,
            (Key.V, KeyModifiers.Control) => folder.PasteCommand,
            (Key.Z, KeyModifiers.Control) => folder.UndoCommand,
            (Key.Y, KeyModifiers.Control) => folder.RedoCommand,
            (Key.H, KeyModifiers.Control) => folder.ToggleHiddenCommand,
            _ => null,
        };
        if (command is not null)
        {
            command.Execute(null);
            args.Handled = true;
        }
    }
}
