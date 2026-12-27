using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using TheSailOS.Core.Windowing;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Windows;

/// <summary>Shows the windows where the <see cref="WindowManager"/> wants them.</summary>
public sealed class WindowLayer : Canvas
{
    public static readonly StyledProperty<DesktopViewModel?> DesktopProperty = AvaloniaProperty.Register<WindowLayer, DesktopViewModel?>(nameof(Desktop));

    /// <summary>The room for the clock above and for the dock below.</summary>
    private const int TopMargin = 72;
    private const int BottomMargin = 104;

    private readonly Dictionary<WindowViewModel, WindowFrame> _frames = [];
    private readonly Border _preview = new() { IsVisible = false, Opacity = 0.35, CornerRadius = new CornerRadius(4) };
    private WindowViewModel? _active;

    public WindowLayer()
    {
        _preview.Bind(Border.BackgroundProperty, _preview.GetResourceObservable("Sail.Highlight"));
        Children.Add(_preview);
    }

    public DesktopViewModel? Desktop
    {
        get => GetValue(DesktopProperty);
        set => SetValue(DesktopProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DesktopProperty)
        {
            (DesktopViewModel? old, DesktopViewModel? current) = change.GetOldAndNewValue<DesktopViewModel?>();
            if (old is not null)
            {
                old.WindowsChanged -= OnWindowsChanged;
                old.FocusRequested -= FocusActive;
            }

            if (current is not null)
            {
                current.WindowsChanged += OnWindowsChanged;
                current.FocusRequested += FocusActive;
                Update();
            }
        }
    }

    /// <summary>The windows get their places before they are laid out, so a new scale takes one frame and not two.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Desktop is { } desktop && availableSize is { Width: > 0 and < int.MaxValue, Height: > TopMargin + BottomMargin and < int.MaxValue })
        {
            desktop.Manager.Screen = new WindowBounds(0, 0, (int)availableSize.Width, (int)availableSize.Height);
            desktop.Manager.WorkArea = new WindowBounds(
                0, TopMargin, (int)availableSize.Width, (int)availableSize.Height - TopMargin - BottomMargin);
        }

        return base.MeasureOverride(availableSize);
    }

    private void OnWindowsChanged(object? sender, EventArgs args) => Update();

    private void Update()
    {
        if (Desktop is not { } desktop)
        {
            return;
        }

        foreach (WindowViewModel closed in _frames.Keys.Except(desktop.Windows).ToArray())
        {
            Children.Remove(_frames[closed]);
            _frames.Remove(closed);
        }

        WindowManager manager = desktop.Manager;
        foreach (WindowViewModel window in desktop.Windows)
        {
            if (!_frames.TryGetValue(window, out WindowFrame? frame))
            {
                frame = new WindowFrame { DataContext = window };
                _frames.Add(window, frame);
                Children.Add(frame);
            }

            frame.ZIndex = manager.Windows.Index().FirstOrDefault(pair => pair.Item == window.Window).Index + 1;
            frame.IsVisible = manager.IsVisible(window.Window);
            Place(frame, manager.GetBounds(window.Window));
        }

        _preview.IsVisible = manager.SnapPreview is not null;
        if (manager.SnapPreview is { } preview)
        {
            Place(_preview, preview);
        }

        WindowViewModel? active = desktop.Windows.FirstOrDefault(window => window.Window == manager.Active);
        if (active != _active)
        {
            _active = active;
            FocusActive();
        }
    }

    /// <summary>The content of a new window exists only after the next layout.</summary>
    private void FocusActive()
    {
        if (_active is { } active)
        {
            Dispatcher.UIThread.Post(() => FocusFrame(active), DispatcherPriority.Input);
        }
    }

    private void FocusFrame(WindowViewModel window)
    {
        if (window == _active && IsEffectivelyEnabled && IsEffectivelyVisible && Desktop is { IsSomethingOpen: false } && _frames.TryGetValue(window, out WindowFrame? frame))
        {
            frame.FocusContent();
        }
    }

    private static void Place(Control control, WindowBounds bounds)
    {
        SetLeft(control, bounds.X);
        SetTop(control, bounds.Y);
        control.Width = bounds.Width;
        control.Height = bounds.Height;
    }
}
