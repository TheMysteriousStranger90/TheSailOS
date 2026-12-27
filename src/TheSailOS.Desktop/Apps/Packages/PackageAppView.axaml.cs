using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TheSailOS.Core.Packages.Ui;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>Makes controls of what a package wants to have in its window. A part keeps its control, so that nothing somebody types gets lost.</summary>
public sealed partial class PackageAppView : UserControl
{
    private readonly Dictionary<int, Part> _parts = [];
    private PackageAppViewModel? _app;

    /// <summary>What the package changes itself is no news for it.</summary>
    private bool _isFollowing;

    public PackageAppView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch();
        AddHandler(KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void Watch()
    {
        if (_app is not null)
        {
            _app.PropertyChanged -= OnChanged;
            _app.FocusRequested -= OnFocusRequested;
        }

        _app = DataContext as PackageAppViewModel;
        if (_app is not null)
        {
            _app.PropertyChanged += OnChanged;
            _app.FocusRequested += OnFocusRequested;
            ShowRoot();
        }
    }

    private void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(PackageAppViewModel.Root))
        {
            ShowRoot();
        }
    }

    private void OnFocusRequested(int id) => Dispatcher.UIThread.Post(
        () =>
        {
            if (_parts.TryGetValue(id, out Part? part))
            {
                part.Inner.Focus();
            }
        },
        DispatcherPriority.Input);

    private void OnKey(object? sender, KeyEventArgs args)
    {
        if (_app?.Question is { } question && args.Key is Key.Enter or Key.Escape)
        {
            (args.Key == Key.Enter ? question.AcceptCommand : question.RefuseCommand).Execute(null);
            args.Handled = true;
        }
    }

    private void ShowRoot()
    {
        if (_app?.Root is not { } root)
        {
            return;
        }

        _isFollowing = true;
        var used = new HashSet<int>();
        Control shown = Update(root, used);
        foreach (int id in _parts.Keys.Where(id => !used.Contains(id)).ToArray())
        {
            _parts.Remove(id);
        }

        if (PackageContent.Content != shown)
        {
            PackageContent.Content = shown;
        }

        _isFollowing = false;
    }

    private Control Update(AppElement element, HashSet<int> used)
    {
        used.Add(element.Id);
        if (!_parts.TryGetValue(element.Id, out Part? part))
        {
            _parts[element.Id] = part = Create(element);
        }

        // What has not changed is the same object.
        if (!ReferenceEquals(part.Element, element) || part.IsNew)
        {
            Follow(part, element);
        }

        if (part.Inner is AppPanel panel)
        {
            Control[] children = [.. element.Children.Select(child => Update(child, used))];
            if (!panel.Children.SequenceEqual(children))
            {
                panel.Children.Clear();
                foreach (Control child in children)
                {
                    // It may have moved here from another one.
                    (child.Parent as Panel)?.Children.Remove(child);
                    panel.Children.Add(child);
                }
            }
        }

        return part.Outer;
    }

    private Part Create(AppElement element)
    {
        int id = element.Id;
        Control inner;
        switch (element.Kind)
        {
            case AppElementKind.Column or AppElementKind.Row:
                inner = new AppPanel { Orientation = element.Kind == AppElementKind.Row ? Orientation.Horizontal : Orientation.Vertical };
                return new Part(inner, element.CanScroll ? new ScrollViewer { Content = inner } : inner);
            case AppElementKind.Button:
                var button = new Button { Classes = { "sail", "text" }, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(14, 0) };
                button.Click += (_, _) => _app?.Post("click", id);
                inner = button;
                break;
            case AppElementKind.Input:
                var field = new TextBox { Classes = { "small" } };
                field.TextChanged += (_, _) => TellText(id, field);
                field.KeyDown += (_, args) =>
                {
                    if (args.Key == Key.Enter && !field.AcceptsReturn)
                    {
                        // The field reports its text a moment later, and then the last letter would come after Enter.
                        TellText(id, field);
                        _app?.Post("enter", id);
                        args.Handled = true;
                    }
                };
                inner = field;
                break;
            case AppElementKind.Check:
                var box = new CheckBox();
                box.IsCheckedChanged += (_, _) => Tell("change", id, box.IsChecked == true);
                inner = box;
                break;
            case AppElementKind.Choice:
                var list = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
                list.SelectionChanged += (_, _) => Tell("change", id, list.SelectedIndex);
                inner = list;
                break;
            case AppElementKind.Progress:
                inner = new ProgressBar { Maximum = 1, Height = 6, MinHeight = 0, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
                break;
            case AppElementKind.Canvas:
                inner = new AppCanvas(_app!, element);
                break;
            case AppElementKind.Line:
                inner = new Border { Height = 1, [!Border.BackgroundProperty] = this.GetResourceObservable("Sail.Raised").ToBinding() };
                break;
            case AppElementKind.Space:
                inner = new Border();
                break;
            default:
                inner = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                break;
        }

        AutomationProperties.SetAutomationId(inner, $"Part{id}");
        return new Part(inner, inner);
    }

    /// <summary>Tells what stands in a field, unless the package knows it: it may have come from there.</summary>
    private void TellText(int id, TextBox field)
    {
        string text = field.Text ?? "";
        if (_parts.TryGetValue(id, out Part? part) && part.Text != text)
        {
            part.Text = text;
            _app?.Post("change", id, text);
        }
    }

    private void Tell(string kind, int id, object value)
    {
        if (!_isFollowing)
        {
            _app?.Post(kind, id, value);
        }
    }

    private static void Follow(Part part, AppElement element)
    {
        Control outer = part.Outer;
        outer.IsVisible = element.IsVisible;
        outer.IsEnabled = element.IsEnabled;
        outer.Width = element.Width > 0 && element.Kind != AppElementKind.Canvas ? element.Width : double.NaN;
        outer.Height = element.Height > 0 && element.Kind != AppElementKind.Canvas ? element.Height : element.Kind == AppElementKind.Progress ? 6 : element.Kind == AppElementKind.Line ? 1 : double.NaN;
        outer.SetValue(AppPanel.IsGrowingProperty, element.IsGrowing || element.Kind == AppElementKind.Space);
        bool isStale = part.IsNew || part.Element.Stamp != element.Stamp;
        switch (part.Inner)
        {
            case AppPanel panel:
                panel.Gap = element.Gap;
                panel.Margin = new Thickness(element.Padding);
                panel.InvalidateMeasure();
                break;
            case TextBlock text:
                text.Text = element.Text;
                text.TextAlignment = element.Align switch { "center" => TextAlignment.Center, "right" => TextAlignment.Right, _ => TextAlignment.Left };
                SetLook(text, TextBlock.FontSizeProperty, TextBlock.FontWeightProperty, TextBlock.ForegroundProperty, element);
                break;
            case Button button and not CheckBox:
                button.Content = element.Text;
                button.MinWidth = element.Width > 0 ? 0 : 64;
                button.Height = element.Height > 0 ? element.Height : 34;
                button.Classes.Set("primary", element.Color == "accent");
                break;
            case CheckBox box:
                box.Content = element.Text;
                box.IsChecked = isStale ? element.IsChecked : box.IsChecked;
                break;
            case TextBox field:
                field.PlaceholderText = element.Hint;
                field.AcceptsReturn = element.Lines > 1;
                field.TextWrapping = element.Lines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap;
                field.VerticalContentAlignment = element.Lines > 1 ? VerticalAlignment.Top : VerticalAlignment.Center;
                field.Height = element.Height > 0 ? element.Height : element.IsGrowing && element.Lines > 1 ? double.NaN : 34 + ((element.Lines - 1) * 20);
                if (isStale)
                {
                    part.Text = element.Value;
                    field.Text = element.Value;
                }

                break;
            case ComboBox list:
                if (list.ItemsSource is not IReadOnlyList<string> options || !options.SequenceEqual(element.Options))
                {
                    list.ItemsSource = element.Options;
                    isStale = true;
                }

                if (isStale)
                {
                    list.SelectedIndex = element.Index;
                }

                break;
            case ProgressBar bar:
                bar.Value = double.TryParse(element.Value, System.Globalization.CultureInfo.InvariantCulture, out double value) ? value : 0;
                break;
            case AppCanvas canvas:
                canvas.Follow(element);
                break;
        }

        part.Element = element;
        part.IsNew = false;
    }

    private static void SetLook(TextBlock text, AvaloniaProperty<double> size, AvaloniaProperty<FontWeight> weight, AvaloniaProperty<IBrush?> color, AppElement element)
    {
        text.SetValue(size, element.Size > 0 ? element.Size : 15);
        text.SetValue(weight, element.IsBold ? FontWeight.SemiBold : FontWeight.Normal);
        string name = element.Color.Length > 0 ? element.Color : "text";
        if (AppColors.GetKey(name) is { } key)
        {
            text.Bind(color, text.GetResourceObservable(key));
        }
        else
        {
            text.SetValue(color, AppColors.Find(text, name));
        }
    }

    /// <summary>A part of the window and its control.</summary>
    /// <param name="inner">What the user works with.</param>
    /// <param name="outer">What stands in the window: around some there is a viewer that scrolls.</param>
    private sealed class Part(Control inner, Control outer)
    {
        public Control Inner => inner;

        public Control Outer => outer;

        public AppElement Element { get; set; } = new(0, AppElementKind.Space);

        /// <summary>What the package knows of the text in a field.</summary>
        public string Text { get; set; } = "";

        public bool IsNew { get; set; } = true;
    }
}
