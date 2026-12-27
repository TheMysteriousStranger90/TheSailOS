using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings;

public sealed partial class SettingsView : UserControl
{
    private SettingsViewModel? _settings;

    public SettingsView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => ShowSelected();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_settings is { } old)
        {
            old.RowFound -= OnRowFound;
            old.PropertyChanged -= OnSettingsChanged;
        }

        _settings = DataContext as SettingsViewModel;
        if (_settings is { } settings)
        {
            settings.RowFound += OnRowFound;
            settings.PropertyChanged += OnSettingsChanged;
        }
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(SettingsViewModel.Selected))
        {
            // Another page starts at its top, and its name can be seen in the list.
            Page.Offset = default;
            ShowSelected();
        }
    }

    private void ShowSelected() => Dispatcher.UIThread.Post(
        () =>
        {
            if (_settings is { Selected: { } selected })
            {
                (PersonalList.ContainerFromItem(selected) ?? ComputerList.ContainerFromItem(selected))?.BringIntoView();
            }
        },
        DispatcherPriority.Background);

    /// <summary>The line has its place only after the page was laid out.</summary>
    private void OnRowFound(SettingRow row) => Dispatcher.UIThread.Post(() => Lines.ContainerFromItem(row)?.BringIntoView(), DispatcherPriority.Background);
}
