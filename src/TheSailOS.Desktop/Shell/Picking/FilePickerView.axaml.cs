using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Shell.Picking;

public sealed partial class FilePickerView : UserControl
{
    public FilePickerView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => ItemList.Focus(), DispatcherPriority.Input);
        ItemList.DoubleTapped += (_, args) =>
        {
            // Not the empty space below the last file.
            if (args.Source is Control { DataContext: PickerItem })
            {
                (DataContext as FilePickerViewModel)?.AcceptCommand.Execute(null);
            }
        };

        // Backspace goes up, as in Files.
        ItemList.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Back && DataContext is FilePickerViewModel picker && picker.GoUpCommand.CanExecute(null))
            {
                picker.GoUpCommand.Execute(null);
                args.Handled = true;
            }
        };
    }
}
