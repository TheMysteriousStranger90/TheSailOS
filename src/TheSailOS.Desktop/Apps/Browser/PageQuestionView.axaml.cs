using Avalonia.Controls;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Browser;

public sealed partial class PageQuestionView : UserControl
{
    public PageQuestionView()
    {
        InitializeComponent();

        // The keys belong to the question now, and not to what is below.
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(
            () =>
            {
                if (PageQuestionBox.IsVisible)
                {
                    PageQuestionBox.Focus();
                    PageQuestionBox.SelectAll();
                }
            },
            DispatcherPriority.Input);
    }
}
