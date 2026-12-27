using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TheSailOS.Desktop.Apps.Common;

namespace TheSailOS.Desktop.Apps.Browser;

public sealed partial class BrowserView : TabbedView
{
    public BrowserView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        PageScroller.PropertyChanged += (_, change) =>
        {
            if (change.Property == ScrollViewer.ViewportProperty)
            {
                Tell();
            }
        };
        DataContextChanged += (_, _) => Watch();
    }

    private BrowserTabViewModel? Tab => (DataContext as BrowserViewModel)?.Tab;

    private void Watch()
    {
        if (DataContext is BrowserViewModel browser)
        {
            browser.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(BrowserViewModel.Tab))
                {
                    Tell();
                }
            };
            Tell();
        }
    }

    /// <summary>The page is as wide as the window.</summary>
    private void Tell()
    {
        // A short page is a sheet of paper too, not a strip with darkness below.
        Page.MinHeight = Math.Floor(PageArea.Bounds.Height);
        Tab?.SetWidth(PageArea.Bounds.Width);
    }

    /// <summary>The keys belong to the question now, and not to the page below.</summary>
    private void OnQuestionShown(object? sender, VisualTreeAttachmentEventArgs args) => Dispatcher.UIThread.Post(
        () =>
        {
            if (sender is TextBox { IsVisible: true } box)
            {
                box.Focus();
                box.SelectAll();
            }
        },
        DispatcherPriority.Input);

    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = base.ArrangeOverride(finalSize);
        Tell();
        return size;
    }

    private void OnKey(object? sender, KeyEventArgs args)
    {
        if (Tab is not { } tab)
        {
            return;
        }

        if (tab.Question is { } question && (args.Key is Key.Enter or Key.Escape))
        {
            (args.Key == Key.Enter ? question.AcceptCommand : question.RefuseCommand).Execute(null);
            args.Handled = true;
            return;
        }

        switch (args.Key)
        {
            case Key.L when args.KeyModifiers == KeyModifiers.Control:
                AddressBox.Focus();
                AddressBox.SelectAll();
                break;
            case Key.F when args.KeyModifiers == KeyModifiers.Control:
                tab.ToggleFindingCommand.Execute(null);
                if (tab.IsFinding)
                {
                    FindBox.Focus();
                    FindBox.SelectAll();
                }
                else
                {
                    Page.TakeKeys();
                }

                break;
            case Key.D when args.KeyModifiers == KeyModifiers.Control:
                tab.ToggleBookmarkCommand.Execute(null);
                break;
            case Key.R when args.KeyModifiers == KeyModifiers.Control:
            case Key.F5:
                tab.ReloadCommand.Execute(null);
                break;
            case Key.OemOpenBrackets when args.KeyModifiers == KeyModifiers.Control:
            case Key.Back when args.KeyModifiers == KeyModifiers.None && Page.IsFocused:
                tab.GoBackCommand.Execute(null);
                break;
            case Key.OemCloseBrackets when args.KeyModifiers == KeyModifiers.Control:
                tab.GoForwardCommand.Execute(null);
                break;
            case Key.Enter when AddressBox.IsFocused:
                tab.SubmitCommand.Execute(null);
                Page.TakeKeys();
                break;
            case Key.Enter when FindBox.IsFocused:
                (args.KeyModifiers == KeyModifiers.Shift ? tab.FindPreviousCommand : tab.FindNextCommand).Execute(null);
                break;
            case Key.Escape when tab.IsFinding:
                tab.ToggleFindingCommand.Execute(null);
                Page.TakeKeys();
                break;
            default:
                return;
        }

        args.Handled = true;
    }
}
