using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using TheSailOS.Core.Applications.Web;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>A field of a form as a control over the page. Boxes and buttons need none: the page draws them itself.</summary>
internal sealed class PageField
{
    private readonly Action<PageField> _changed;
    private int _stamp;

    /// <summary>What the page knows of the text.</summary>
    private string _known = "";
    private bool _isFollowing;

    public PageField(PageControl control, Action<PageField> changed)
    {
        _changed = changed;
        Node = control.Node;
        _stamp = control.Stamp;
        _known = control.Value;
        if (control.Kind == PageControlKind.List)
        {
            var box = new ComboBox { ItemsSource = control.Options, SelectedIndex = control.Index };
            box.SelectionChanged += (_, _) => Note();
            View = box;
        }
        else
        {
            var box = new TextBox { Text = control.Value, AcceptsReturn = control.Kind == PageControlKind.Text, PasswordChar = control.Kind == PageControlKind.Password ? '•' : '\0' };
            if (control.Kind == PageControlKind.Text)
            {
                box.TextWrapping = TextWrapping.Wrap;
                box.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top;
            }

            box.TextChanged += (_, _) => TellText();
            View = box;
        }

        View.Classes.Add("page");
        Follow(control);
    }

    public HtmlNode Node { get; }

    public Control View { get; }

    public Rect Place { get; set; }

    /// <summary>Whether something else was typed since the field got the keys.</summary>
    public bool HasChanged { get; set; }

    public string Text => (View as TextBox)?.Text ?? "";

    public int Index => (View as ComboBox)?.SelectedIndex ?? -1;

    /// <summary>Takes over what the page says now, but not what was typed meanwhile.</summary>
    public void Follow(PageControl control)
    {
        _isFollowing = true;
        View.IsEnabled = !control.IsDisabled;
        if (View is TextBox box)
        {
            box.IsReadOnly = control.IsReadOnly;
            box.PlaceholderText = control.Hint;
            box.MaxLength = control.MaximumLength;
            box.FontSize = control.Style.Size;
            if (_stamp != control.Stamp)
            {
                _known = control.Value;
                box.Text = control.Value;
            }
        }
        else if (View is ComboBox list)
        {
            list.FontSize = control.Style.Size;
            if (list.ItemsSource is not IReadOnlyList<string> old || !old.SequenceEqual(control.Options))
            {
                list.ItemsSource = control.Options;
            }

            if (!list.IsDropDownOpen)
            {
                list.SelectedIndex = control.Index;
            }
        }

        _stamp = control.Stamp;
        _isFollowing = false;
    }

    /// <summary>Shows that something is wrong with what stands in it.</summary>
    public void Warn(string text)
    {
        View.Classes.Add("wrong");
        ToolTip.SetTip(View, text);
        ToolTip.SetPlacement(View, PlacementMode.Bottom);
        ToolTip.SetIsOpen(View, true);
    }

    /// <summary>Tells the page what stands in the field. The field itself reports it a moment later, which is too late before Enter.</summary>
    public void TellText()
    {
        if (View is TextBox && Text != _known)
        {
            _known = Text;
            Note();
        }
    }

    private void Note()
    {
        if (!_isFollowing)
        {
            HasChanged = true;
            if (View.Classes.Remove("wrong"))
            {
                ToolTip.SetIsOpen(View, false);
                ToolTip.SetTip(View, null);
            }

            _changed(this);
        }
    }
}
