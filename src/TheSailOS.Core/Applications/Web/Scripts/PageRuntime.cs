using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// A page that lives: what its reader does with it, and what its scripts do. Everything happens one after another on a
/// thread that does not draw. That thread is only there while there is something to do.
/// </summary>
public sealed class PageRuntime : IDisposable
{
    private const int MaximumScripts = 60;
    private const int MaximumWritten = 100;
    private const int MaximumScriptLength = 4 * 1024 * 1024;
    private const int MaximumWaiting = 200;
    private const long GestureMilliseconds = 3000;
    private const int HiddenInterval = 1000;

    private static readonly string[] s_beforeClick = ["pointerdown", "mousedown", "pointerup", "mouseup"];

    private readonly object _lock = new();
    private readonly Queue<Action> _jobs = [];
    private readonly Queue<(Func<object?> Work, Action<object?> Done)> _loads = [];
    private readonly CancellationTokenSource _closing = new();
    private readonly List<Action> _steps = [];
    private ScriptHost? _script;
    private HtmlNode? _focused;
    private HtmlNode? _hovered;
    private bool _isRunning;
    private bool _isLoading;
    private bool _isClosed;
    private long _gesture = long.MinValue / 2;
    private int _scripts;
    private int _scriptLength;
    private int _written;
    private IReadOnlyList<string> _messages = [];

    /// <param name="page">The page.</param>
    /// <param name="host">The browser.</param>
    /// <param name="services">What it shares with other pages of the user.</param>
    /// <param name="runsScripts">Whether the user wants scripts. Without them the forms work too.</param>
    public PageRuntime(WebPage page, IPageHost host, PageServices services, bool runsScripts)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(services);

        Page = page;
        Host = host;
        Services = services;
        Closing = _closing.Token;
        page.HasScripts = runsScripts && page.Root.Descendants.Any(static node => IsCode(node) || node.AttributeNames.Any(static name => name.StartsWith("on", StringComparison.Ordinal)));
    }

    public WebPage Page { get; }

    /// <summary>The layout that is shown.</summary>
    public PageLayout? Layout { get; set; }

    public PageWindow Window { get; private set; } = new(0, 1000, 700);

    /// <summary>Whether somebody can see it. Otherwise its timers get less time.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>How many pages the tab has behind and before this one.</summary>
    public int HistoryLength { get; set; } = 1;

    /// <summary>How long a script may run while the page is loading, in milliseconds. Afterwards somebody waits for it, and it gets half of that.</summary>
    internal int Patience { get; init; } = 15_000;

    /// <summary>What scripts have written for programmers, the last lines.</summary>
    public IReadOnlyList<string> Messages => _script?.Messages ?? _messages;

    /// <summary>Whether nothing is left to do now, but for timers.</summary>
    public bool IsIdle
    {
        get
        {
            lock (_lock)
            {
                return _jobs.Count == 0 && _loads.Count == 0 && !_isLoading && !IsBusy;
            }
        }
    }

    internal IPageHost Host { get; }

    internal PageServices Services { get; }

    internal CancellationToken Closing { get; }

    /// <summary>What a script asks with <c>document.readyState</c>.</summary>
    internal string State { get; private set; } = "loading";

    internal HtmlNode? Focused => _focused;

    /// <summary>Whether the reader has just done something. Only then a script may open windows.</summary>
    public bool HasGesture => Environment.TickCount64 - _gesture < GestureMilliseconds;

    private bool IsBusy { get; set; }

    /// <summary>Runs the scripts of the page. The page can be seen already.</summary>
    public void Start()
    {
        if (Page.HasScripts)
        {
            Post(Load);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (!_isClosed)
            {
                _isClosed = true;
                _jobs.Clear();
                _loads.Clear();
                Monitor.PulseAll(_lock);

                // Still in the lock: the thread that works for the page lets go of this as soon as it sees that the page is closed.
                _closing.Cancel();
            }
        }

        DisposeScript();
    }

    /// <summary>Whether a script wants to hear about an event. Without that nobody has to tell it.</summary>
    public bool Listens(string type) => _script?.Listens(type) == true;

    /// <summary>The window has another size, or the page was scrolled.</summary>
    public void SetWindow(PageWindow window)
    {
        PageWindow old = Window;
        Window = window;
        if (old.Scroll != window.Scroll && Listens("scroll"))
        {
            Tell("scroll");
        }

        if ((old.Width != window.Width || old.Height != window.Height) && Listens("resize"))
        {
            Tell("resize");
        }
    }

    /// <summary>Somebody has clicked on the page.</summary>
    /// <param name="node">The innermost element there.</param>
    /// <param name="x">Where, from the left edge of the window.</param>
    /// <param name="y">Where, from the upper edge of the window.</param>
    /// <param name="isNewTab">Whether a link should open in a new tab.</param>
    public void Click(HtmlNode node, double x, double y, bool isNewTab)
    {
        NoteGesture();
        Post(() =>
        {
            string details = string.Create(global::System.Globalization.CultureInfo.InvariantCulture,
                $$"""{"clientX":{{x}},"clientY":{{y}},"pageX":{{x}},"pageY":{{y + Window.Scroll}},"ctrlKey":{{(isNewTab ? "true" : "false")}},"detail":1}""");
            foreach (string type in s_beforeClick)
            {
                Fire(node, type, true, true, details);
            }

            Click(node, details, isNewTab);
        });
    }

    /// <summary>The mouse is somewhere else.</summary>
    /// <param name="node">What is under it, or <see langword="null"/> if it has left the page.</param>
    /// <param name="x">Where, from the left edge of the window.</param>
    /// <param name="y">Where, from the upper edge of the window.</param>
    public void Hover(HtmlNode? node, double x, double y)
    {
        bool isMoving = Listens("mousemove") || Listens("pointermove");
        bool isEntering = Listens("mouseover") || Listens("mouseout") || Listens("mouseenter") || Listens("mouseleave");
        lock (_lock)
        {
            // The mouse is faster than most scripts. Only the last place counts.
            if (_jobs.Count > 0 || (!isMoving && !(isEntering && node != _hovered)))
            {
                return;
            }
        }

        Post(() =>
        {
            string details = string.Create(global::System.Globalization.CultureInfo.InvariantCulture, $$"""{"clientX":{{x}},"clientY":{{y}},"pageX":{{x}},"pageY":{{y + Window.Scroll}}}""");
            HtmlNode? old = _hovered;
            _hovered = node;
            if (old != node)
            {
                if (old is not null)
                {
                    Fire(old, "mouseout", true, true, details);
                    for (HtmlNode? above = old; above is not null && !above.Contains(node); above = above.Parent)
                    {
                        Fire(above, "mouseleave", false, false, details);
                    }
                }

                if (node is not null)
                {
                    Fire(node, "mouseover", true, true, details);
                    for (HtmlNode? above = node; above is not null && !above.Contains(old); above = above.Parent)
                    {
                        Fire(above, "mouseenter", false, false, details);
                    }
                }
            }

            if (node is not null)
            {
                Fire(node, "pointermove", true, true, details);
                Fire(node, "mousemove", true, true, details);
            }
        });
    }

    /// <summary>Somebody has typed into a field.</summary>
    public void Type(HtmlNode field, string value)
    {
        ArgumentNullException.ThrowIfNull(field);
        NoteGesture();
        field.Value = value;
        Tell("input", field);
    }

    /// <summary>Somebody has chosen something from a list.</summary>
    public void Choose(HtmlNode list, int index)
    {
        NoteGesture();
        Post(() =>
        {
            IReadOnlyList<HtmlNode> options = PageForm.GetOptions(list);
            if (index < 0 || index >= options.Count || PageForm.IsChosen(options[index]))
            {
                return;
            }

            Change(() => PageForm.Choose(options[index], isChosen: true));
            Fire(list, "input", true, false);
            Fire(list, "change", true, false);
        });
    }

    /// <summary>A field has got the keys, or <see langword="null"/> if none has them any more.</summary>
    /// <param name="field">The field.</param>
    /// <param name="hasChanged">Whether something else stands in the field before it now.</param>
    public void Focus(HtmlNode? field, bool hasChanged)
    {
        if (field == _focused)
        {
            return;
        }

        HtmlNode? old = _focused;
        _focused = field;
        if (Page.HasScripts)
        {
            Post(() =>
            {
                if (old is not null)
                {
                    if (hasChanged)
                    {
                        Fire(old, "change", true, false);
                    }

                    Fire(old, "blur", false, false);
                    Fire(old, "focusout", true, false);
                }

                if (field is not null)
                {
                    Fire(field, "focus", false, false);
                    Fire(field, "focusin", true, false);
                }
            });
        }
    }

    /// <summary>A key was pressed.</summary>
    /// <param name="field">The field that has the keys, or <see langword="null"/> for the page.</param>
    /// <param name="key">What it is called on the web, such as <c>a</c> or <c>ArrowUp</c>.</param>
    /// <param name="code">The place of the key, such as <c>KeyA</c>.</param>
    /// <param name="isDown">Whether it was pressed or let go.</param>
    /// <param name="hasChanged">Whether something else stands in the field than before. Enter says that to the page.</param>
    public void Press(HtmlNode? field, string key, string code, bool isDown, bool hasChanged = false)
    {
        bool isSending = isDown && key == "Enter" && field is { Name: "input" };
        if (!isSending && !Listens(isDown ? "keydown" : "keyup") && !(isDown && Listens("keypress")))
        {
            return;
        }

        NoteGesture();
        Post(() =>
        {
            HtmlNode target = field ?? Page.Body;
            string details = $$"""{"key":{{ScriptHost.Quote(key)}},"code":{{ScriptHost.Quote(code)}},"keyCode":{{GetKeyCode(key)}},"which":{{GetKeyCode(key)}}}""";
            bool isAllowed = Fire(target, isDown ? "keydown" : "keyup", true, true, details);
            if (isDown && isAllowed && (key.Length == 1 || key == "Enter"))
            {
                isAllowed = Fire(target, "keypress", true, true, details);
            }

            if (isSending && isAllowed)
            {
                if (hasChanged)
                {
                    Fire(target, "change", true, false);
                }

                SendFrom(target);
            }
        });
    }

    /// <summary>The reader went back or forward to another address of the same page.</summary>
    /// <param name="address">The address now.</param>
    /// <param name="state">What the script had left for it.</param>
    /// <param name="isMove">Whether the reader went back or forward, and not to another place on the page.</param>
    public void MoveTo(Uri address, string? state, bool isMove)
    {
        ArgumentNullException.ThrowIfNull(address);
        Uri old = Page.Address;
        Page.Address = address;
        if (!Page.HasScripts)
        {
            return;
        }

        Post(() =>
        {
            if (isMove)
            {
                Fire(null, "popstate", false, false, $$"""{"state":{{(state is null ? "null" : ScriptHost.Quote(state))}}}""");
            }

            if (old.Fragment != address.Fragment)
            {
                Fire(null, "hashchange", false, false, $$"""{"oldURL":{{ScriptHost.Quote(old.AbsoluteUri)}},"newURL":{{ScriptHost.Quote(address.AbsoluteUri)}}}""");
            }
        });
    }

    /// <summary>Runs something after everything else that waits.</summary>
    internal void Post(Action job)
    {
        lock (_lock)
        {
            if (_isClosed || _jobs.Count >= MaximumWaiting)
            {
                return;
            }

            _jobs.Enqueue(job);
            if (_isRunning)
            {
                Monitor.PulseAll(_lock);
                return;
            }

            _isRunning = true;
        }

        try
        {
            Host.Start(Work);
        }
        catch (InvalidOperationException)
        {
            // There is no memory for a thread now. What waits is done with the next click.
            lock (_lock)
            {
                _isRunning = false;
            }
        }
    }

    /// <summary>Loads something without stopping the page meanwhile. One thing after another.</summary>
    internal void LoadLater(Func<object?> work, Action<object?> done)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            _loads.Enqueue((work, done));
            if (_isLoading)
            {
                return;
            }

            _isLoading = true;
        }

        try
        {
            Host.Start(WorkOnLoads);
        }
        catch (InvalidOperationException)
        {
            lock (_lock)
            {
                _isLoading = false;
            }
        }
    }

    /// <summary>Changes the page while nobody lays it out.</summary>
    internal void Change(Action change)
    {
        lock (Page.SyncRoot)
        {
            change();
            Page.NoteChange();
        }
    }

    /// <returns>Whether the page allows what usually happens then.</returns>
    internal bool Fire(HtmlNode? node, string type, bool bubbles, bool isCancelable, string? details = null, HtmlNode? submitter = null) =>
        _script is null || _script.Fire(node, type, bubbles, isCancelable, details, submitter);

    /// <summary>A click, by the reader or by a script, with everything that follows from it.</summary>
    internal void Click(HtmlNode node, string? details, bool isNewTab)
    {
        HtmlNode? active = FindActive(node);
        bool isField = active is { Name: "input" or "button" or "select" or "textarea" };
        if (isField && PageForm.IsDisabled(active!))
        {
            return;
        }

        // A box changes before the page hears of the click, and back if the page does not want it.
        PageControlKind? kind = isField ? PageForm.GetKind(active!) : null;
        bool isBox = kind is PageControlKind.Box or PageControlKind.Choice;
        bool wasChosen = isBox && PageForm.IsChosen(active!);
        HtmlNode? other = kind == PageControlKind.Choice ? FindChosen(active!) : null;
        if (isBox)
        {
            Change(() => PageForm.Choose(active!, kind == PageControlKind.Choice || !wasChosen));
        }

        if (!Fire(node, "click", true, true, details))
        {
            if (isBox)
            {
                Change(() => PageForm.Choose(other ?? active!, other is not null || wasChosen));
            }

            return;
        }

        if (active is null || !Page.Root.Contains(active))
        {
            return;
        }

        switch (active.Name)
        {
            case "a" or "area":
                Follow(active["href"]!, isNewTab || string.Equals(active["target"], "_blank", StringComparison.OrdinalIgnoreCase));
                break;
            case "summary" when active.Parent is { Name: "details" } parent:
                Change(() => parent.SetAttribute("open", parent["open"] is null ? "" : null));
                Fire(parent, "toggle", false, false);
                break;
            case "label" when PageForm.FindLabelled(active) is { } labelled && !labelled.Contains(node):
                if (PageForm.GetKind(labelled) is PageControlKind.Box or PageControlKind.Choice or PageControlKind.Button)
                {
                    Click(labelled, details, isNewTab);
                }
                else
                {
                    Host.Request(new PageRequest(PageRequestKind.Focus) { Node = labelled });
                }

                break;
            default:
                if (isBox && PageForm.IsChosen(active) != wasChosen)
                {
                    Fire(active, "input", true, false);
                    Fire(active, "change", true, false);
                }
                else if (kind == PageControlKind.Button && PageForm.FindForm(active) is { } form)
                {
                    Press(active, form);
                }

                break;
        }
    }

    /// <summary>Sends a form if everything is filled in and the page allows it.</summary>
    internal void RequestSending(HtmlNode form, HtmlNode? button)
    {
        if (form["novalidate"] is null && button?["formnovalidate"] is null && PageForm.GetFields(form).FirstOrDefault(static field => !PageForm.IsValid(field)) is { } wrong)
        {
            if (Fire(wrong, "invalid", false, true))
            {
                Host.Request(new PageRequest(PageRequestKind.Focus) { Node = wrong, IsWrong = true });
            }

            return;
        }

        if (Fire(form, "submit", true, true, null, button))
        {
            Send(form, button);
        }
    }

    /// <summary>Sends a form without asking anybody.</summary>
    internal void Send(HtmlNode form, HtmlNode? button)
    {
        if (string.Equals(button?["formmethod"] ?? form["method"], "dialog", StringComparison.OrdinalIgnoreCase))
        {
            if (form.FindAround("dialog") is { } dialog)
            {
                Change(() => dialog.SetAttribute("open", null));
                Fire(dialog, "close", false, false);
            }

            return;
        }

        if (PageForm.CreateRequest(Page, form, button) is { } request)
        {
            Host.Request(request);
        }
    }

    /// <summary>Goes where a link leads.</summary>
    internal void Follow(string link, bool isNewTab)
    {
        const string Script = "javascript:";
        if (link.TrimStart().StartsWith(Script, StringComparison.OrdinalIgnoreCase))
        {
            _script?.Run(Uri.UnescapeDataString(link.TrimStart()[Script.Length..]), Page.Address.AbsoluteUri, null);
            return;
        }

        Host.Request(new PageRequest(PageRequestKind.Go)
        {
            Address = WebAddress.TryResolve(Page.BaseAddress, link, out Uri? address) ? address : null,
            IsNewTab = isNewTab,
        });
    }

    /// <summary>A script has put something into the page. Scripts in it run now.</summary>
    internal void NoteInserted(HtmlNode node)
    {
        if (!Page.Root.Contains(node))
        {
            return;
        }

        foreach (HtmlNode script in node.Descendants.Prepend(node).Where(static each => IsCode(each) && !each.HasRun).ToArray())
        {
            script.HasRun = true;
            if (script["src"] is not { Length: > 0 } source)
            {
                RunInline(script);
                continue;
            }

            if (++_scripts <= MaximumScripts)
            {
                LoadLater(() => WebPageLoader.LoadScript(Page, source, Services.Cookies, Closing), text => RunLoaded(script, source, text as string));
            }
        }
    }

    /// <summary>What a script writes comes right after it, but only while the page is loading.</summary>
    internal void Write(HtmlNode piece, HtmlNode? script)
    {
        if (State == "complete" || ++_written > MaximumWritten)
        {
            return;
        }

        HtmlNode[] nodes = [.. piece.Children];
        HtmlNode[] scripts = [.. piece.Descendants.Where(static node => IsCode(node))];
        Change(() =>
        {
            HtmlNode parent = script?.Parent ?? Page.Body;
            int index = script?.Parent is null ? parent.Children.Count : script.Index + 1;
            foreach (HtmlNode node in nodes)
            {
                node.Detach();
                parent.Insert(node, index++);
            }
        });
        for (int i = 0; i < scripts.Length; i++)
        {
            HtmlNode next = scripts[i];
            _steps.Insert(i, () => RunFromPage(next));
        }
    }

    internal static bool IsCode(HtmlNode node) =>
        node.Name == "script" && (node["type"]?.Trim() ?? "") is var type
        && (type.Length == 0 || type.Equals("module", StringComparison.OrdinalIgnoreCase) || type.Contains("javascript", StringComparison.OrdinalIgnoreCase) || type.Contains("ecmascript", StringComparison.OrdinalIgnoreCase));

    private static bool IsModule(HtmlNode script) => string.Equals(script["type"]?.Trim(), "module", StringComparison.OrdinalIgnoreCase);

    private static int GetKeyCode(string key) => key switch
    {
        "Backspace" => 8,
        "Tab" => 9,
        "Enter" => 13,
        "Shift" => 16,
        "Control" => 17,
        "Alt" => 18,
        "Escape" => 27,
        "PageUp" => 33,
        "PageDown" => 34,
        "End" => 35,
        "Home" => 36,
        "ArrowLeft" => 37,
        "ArrowUp" => 38,
        "ArrowRight" => 39,
        "ArrowDown" => 40,
        "Insert" => 45,
        "Delete" => 46,
        { Length: 1 } => char.ToUpperInvariant(key[0]),
        _ => 0,
    };

    /// <summary>What a click is for: often there is only a picture or a word of it under the mouse.</summary>
    private static HtmlNode? FindActive(HtmlNode? node)
    {
        while (node is not null && !(node.Name is "input" or "button" or "select" or "textarea" or "label" or "summary" || (node.Name is "a" or "area" && node["href"] is not null)))
        {
            node = node.Parent;
        }

        return node;
    }

    private static HtmlNode? FindChosen(HtmlNode choice)
    {
        HtmlNode? form = PageForm.FindForm(choice);
        return PageForm.GetRoot(choice).Descendants.FirstOrDefault(node =>
            node.Name == "input" && node["name"] == choice["name"] && PageForm.GetKind(node) == PageControlKind.Choice && PageForm.IsChosen(node) && PageForm.FindForm(node) == form);
    }

    private void NoteGesture() => _gesture = Environment.TickCount64;

    private void Tell(string type, HtmlNode? node = null)
    {
        if (Page.HasScripts)
        {
            Post(() => Fire(node, type, node is not null, false));
        }
    }

    private void Press(HtmlNode button, HtmlNode form)
    {
        switch (PageForm.GetInputType(button))
        {
            case "submit" or "image":
                RequestSending(form, button);
                break;
            case "reset" when Fire(form, "reset", true, true):
                Change(() => PageForm.Reset(form));
                break;
        }
    }

    /// <summary>Enter in a field presses the first button that sends the form.</summary>
    private void SendFrom(HtmlNode field)
    {
        if (PageForm.FindForm(field) is not { } form)
        {
            return;
        }

        if (PageForm.GetFields(form).FirstOrDefault(static each => PageForm.GetKind(each) == PageControlKind.Button && PageForm.GetInputType(each) is "submit" or "image") is { } button)
        {
            Click(button, null, isNewTab: false);
        }
        else
        {
            RequestSending(form, null);
        }
    }

    private void Load()
    {
        try
        {
            _script = new ScriptHost(this);
        }
#pragma warning disable CA1031 // Without scripts the page can still be read.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Host.Log($"browser scripts cannot start {exception.GetType().Name}");
            State = "complete";
            return;
        }

        if (Page.Root.Find("head") is null)
        {
            // Every page has one, even if nobody has written it.
            Change(() => Page.Root.Insert(new HtmlNode("head", null), 0));
        }

        HtmlNode[] all = [.. Page.Root.Descendants.Where(static node => IsCode(node) && node["nomodule"] is null)];
        _steps.AddRange(all.Where(static script => !IsLate(script)).Select(script => (Action)(() => RunFromPage(script))));
        _steps.Add(() => SetState("interactive"));
        _steps.AddRange(all.Where(IsLate).Select(script => (Action)(() => RunFromPage(script))));
        _steps.Add(() => Fire(Page.Document, "DOMContentLoaded", true, false));
        _steps.Add(() =>
        {
            SetState("complete");
            Fire(null, "load", false, false);
            Fire(null, "pageshow", false, false);
            Host.Log("browser scripts have run");
        });
        Post(LoadNext);

        static bool IsLate(HtmlNode script) => IsModule(script) || (script["defer"] is not null && script["src"] is not null);
    }

    /// <summary>One script after another, and between them the clicks that came meanwhile.</summary>
    private void LoadNext()
    {
        if (_steps.Count == 0)
        {
            return;
        }

        Action step = _steps[0];
        _steps.RemoveAt(0);
        try
        {
            step();
        }
        finally
        {
            // Also after a script that had to be ended: the page waits for the event "load".
            Post(LoadNext);
        }
    }

    /// <summary>Loads a part of a script that wants to have it before it goes on.</summary>
    internal string? LoadModule(string address) => ++_scripts <= MaximumScripts ? WebPageLoader.LoadScript(Page, address, Services.Cookies, Closing) : null;

    private void SetState(string state)
    {
        State = state;
        Fire(Page.Document, "readystatechange", false, false);
    }

    private void RunFromPage(HtmlNode script)
    {
        if (script.HasRun || !Page.Root.Contains(script))
        {
            return;
        }

        script.HasRun = true;
        if (script["src"] is not { Length: > 0 } source)
        {
            RunInline(script);
        }
        else if (++_scripts <= MaximumScripts)
        {
            RunLoaded(script, source, WebPageLoader.LoadScript(Page, source, Services.Cookies, Closing));
        }
    }

    private void RunInline(HtmlNode script) => Run(script, script.InnerText, Page.BaseAddress.AbsoluteUri);

    private void RunLoaded(HtmlNode script, string source, string? text)
    {
        if (text is null)
        {
            Fire(script, "error", false, false);
            return;
        }

        Run(script, text, WebAddress.TryResolve(Page.BaseAddress, source, out Uri? address) ? address.AbsoluteUri : source);
        Fire(script, "load", false, false);
    }

    private void Run(HtmlNode script, string text, string source)
    {
        _scriptLength += text.Length;
        if (_scriptLength > MaximumScriptLength)
        {
            return;
        }

        if (IsModule(script))
        {
            _script!.RunModule(text, source);
        }
        else
        {
            _script!.Run(text, source, script);
        }
    }

    private void Work()
    {
        while (Next() is { } job)
        {
            int version = Page.Version;
            Do(job);
            // An error for want of memory may look like any other error of a script. What it has taken is still taken then.
            if (_script is { } script && (script.IsOver || script.Limits.HasTakenAll()))
            {
                EndScripts();
            }

            if (Page.Version != version)
            {
                Refresh();
            }
        }

        DisposeScript();
    }

    /// <summary>The scripts were too much. The page stays as it is, and everything they have made is free again.</summary>
    private void EndScripts()
    {
        lock (_lock)
        {
            _jobs.Clear();
            _loads.Clear();
        }

        _messages = _script!.Messages;
        _script.Dispose();
        _script = null;
        _steps.Clear();
        State = "complete";
        ForgetHandles();
        GC.Collect();
        Host.Log("browser scripts were stopped");
    }

    /// <summary>The elements hold what the scripts know them as, and that holds everything else.</summary>
    private void ForgetHandles()
    {
        foreach (HtmlNode node in Page.Root.Descendants.Prepend(Page.Root).Prepend(Page.Document))
        {
            node.Handle = null;
        }
    }

    /// <summary>The engine is let go by whoever is the last: the thread that works with it, or the one that closes the page.</summary>
    private void DisposeScript()
    {
        ScriptHost? script = null;
        lock (_lock)
        {
            if (_isClosed && !_isRunning)
            {
                (script, _script) = (_script, null);
            }
        }

        if (script is not null)
        {
            // The view may show the page a moment longer, but nobody runs its scripts.
            script.Dispose();
            ForgetHandles();
            _closing.Dispose();
        }
    }

    /// <summary>Waits for the next job or timer.</summary>
    /// <returns><see langword="null"/> if nothing is left to wait for.</returns>
    private Action? Next()
    {
        lock (_lock)
        {
            IsBusy = false;
            while (!_isClosed)
            {
                if (_jobs.TryDequeue(out Action? job))
                {
                    IsBusy = true;
                    return job;
                }

                if (_script?.GetNextTimer() is not { } due)
                {
                    break;
                }

                long wait = due - Environment.TickCount64;
                if (wait <= 0)
                {
                    IsBusy = true;
                    return _script.RunTimer;
                }

                Monitor.Wait(_lock, (int)Math.Min(IsVisible ? wait : Math.Max(wait, HiddenInterval), int.MaxValue));
            }

            _isRunning = false;
            return null;
        }
    }

    private void Do(Action job)
    {
        try
        {
            if (_script is null)
            {
                job();
            }
            else
            {
                _script.Do(job, State == "complete" ? Patience / 2 : Patience);
            }
        }
#pragma warning disable CA1031 // A page from a stranger must not take the browser with it.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Host.Log($"browser page failed {exception.GetType().Name}");
        }
    }

    /// <summary>The page has changed. It may want other style sheets now.</summary>
    private void Refresh()
    {
        try
        {
            WebPageLoader.LoadSheets(Page, Services.Cookies, Closing);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        Host.NoteChange();
    }

    private void WorkOnLoads()
    {
        while (true)
        {
            Func<object?> work;
            Action<object?> done;
            lock (_lock)
            {
                if (_isClosed || !_loads.TryDequeue(out var next))
                {
                    _isLoading = false;
                    return;
                }

                (work, done) = next;
            }

            object? result = null;
            try
            {
                result = work();
            }
#pragma warning disable CA1031 // The page hears that there is no answer.
            catch (Exception)
#pragma warning restore CA1031
            {
                // Nothing came.
            }

            Post(() => done(result));
        }
    }
}
