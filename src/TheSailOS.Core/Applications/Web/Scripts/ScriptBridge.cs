using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Jint;
using Jint.Native;
using Jint.Native.Object;
using Jint.Runtime;
using Jint.Runtime.Interop;
using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// The functions that <c>Page.js</c> stands on. They know nothing but what is written here: scripts never see an object of
/// .NET, and nothing is found by its name at run time.
/// </summary>
internal sealed class ScriptBridge
{
    private const int MaximumNodes = 100_000;
    private const int MaximumText = 8_000_000;
    private const int MaximumKnownSelectors = 400;
    private const int ChangesForCount = 2000;
    private const int MaximumQuestions = 5;
    private const int MaximumRandom = 65_536;

    /// <summary>A script that measures after each change would lay out the page all the time.</summary>
    private const long MostForLayouts = 2000;

    private static readonly HashSet<string> s_pictureNames =
        ["svg", "path", "g", "circle", "rect", "line", "polyline", "polygon", "ellipse", "use", "defs", "symbol", "clippath", "lineargradient", "radialgradient", "stop", "tspan"];

    private readonly PageRuntime _runtime;
    private readonly ScriptHost _host;
    private readonly Engine _engine;
    private readonly ScriptNetwork _network;
    private readonly WebPage _page;
    private readonly Dictionary<string, CssSelector[]> _selectors = [];
    private (HtmlNode Root, int Version)? _refreshed;
    private (int Version, Dictionary<string, HtmlNode> Names)? _names;
    private int _changes;
    private int _questions;
    private long _laying;
    private long _layingSince;

    public ScriptBridge(PageRuntime runtime, ScriptHost host, Engine engine)
    {
        _runtime = runtime;
        _host = host;
        _engine = engine;
        _page = runtime.Page;
        _network = new ScriptNetwork(runtime);
        Functions = new JsObject(engine);
        AddTree();
        AddChanges();
        AddForms();
        AddWindow();
        AddTools();
    }

    public ObjectInstance Functions { get; }

    private static JsNumber Number(double value) => JsNumber.Create(value);

    private static JsBoolean Flag(bool value) => value ? JsBoolean.True : JsBoolean.False;

    private static JsValue Words(string? text) => text is null ? JsValue.Null : new JsString(text);

    private static HtmlNode? Find(JsValue[] arguments, int index) => index < arguments.Length && arguments[index] is ScriptNode handle ? handle.Node : null;

    private static string Text(JsValue[] arguments, int index) => TextOrNull(arguments, index) ?? "";

    private static string? TextOrNull(JsValue[] arguments, int index) =>
        index < arguments.Length && arguments[index] is var value && !value.IsNull() && !value.IsUndefined() ? value.ToString() : null;

    private static double Real(JsValue[] arguments, int index) => index < arguments.Length && arguments[index].IsNumber() ? arguments[index].AsNumber() : 0;

    private static bool IsTrue(JsValue[] arguments, int index) => index < arguments.Length && arguments[index].IsBoolean() && arguments[index].AsBoolean();

    private static HtmlNode ContentOf(HtmlNode node) => node.TemplateContent ?? node;

    private static bool IsPicture(HtmlNode node) => s_pictureNames.Contains(node.Name) || node.FindAround("svg") is not null;

    private static void Write(HtmlNode node, StringBuilder text, bool isWhole)
    {
        if (node.IsText)
        {
            text.Append(node.Parent?.Name is "script" or "style" ? node.Text : WebUtility.HtmlEncode(node.Text));
            return;
        }

        if (node.Name == HtmlNode.CommentName)
        {
            text.Append("<!--").Append(node.Text).Append("-->");
            return;
        }

        isWhole &= node.IsElement;
        if (isWhole)
        {
            text.Append('<').Append(node.Name);
            foreach (string name in node.AttributeNames)
            {
                text.Append(' ').Append(name).Append("=\"").Append(node[name]!.Replace("&", "&amp;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal)).Append('"');
            }

            text.Append('>');
        }

        // The depth of a page is limited, so this is too.
        foreach (HtmlNode child in ContentOf(node).Children)
        {
            Write(child, text, isWhole: true);
        }

        if (isWhole && node.Name is not ("area" or "base" or "br" or "col" or "embed" or "hr" or "img" or "input" or "link" or "meta" or "source" or "track" or "wbr"))
        {
            text.Append("</").Append(node.Name).Append('>');
        }
    }

    private void Add(string name, Func<JsValue[], JsValue> function) => Functions.Set(name, new ClrFunction(_engine, name, (_, arguments) => function(arguments)));

    private void Add(string name, Action<JsValue[]> function) => Add(name, arguments =>
    {
        function(arguments);
        return JsValue.Undefined;
    });

    private JavaScriptException Fail(string message) => new(_engine.Intrinsics.TypeError, message);

    private HtmlNode Need(JsValue[] arguments, int index) => Find(arguments, index) ?? throw Fail("This is no part of a page.");

    private JsValue Give(HtmlNode? node) => node is null ? JsValue.Null : _host.Wrap(node);

    private JsArray List(IEnumerable<JsValue> values) => new(_engine, [.. values]);

    private JsArray Give(IEnumerable<HtmlNode> nodes) => List(nodes.Select(node => (JsValue)_host.Wrap(node)));

    private JsArray Give(IEnumerable<string> texts) => List(texts.Select(static text => (JsValue)new JsString(text)));

    // The document has no children for the layout, so that it does not see it.
    private IReadOnlyList<HtmlNode> ChildrenOf(HtmlNode node) => node == _page.Document ? [_page.Root] : node.Children;

    private HtmlNode? ParentOf(HtmlNode node) => node == _page.Root ? _page.Document : node.Parent;

    private bool Contains(HtmlNode node, HtmlNode? other) => other is not null && (node == _page.Document ? other == node || _page.Root.Contains(other) : node.Contains(other));

    private void AddTree()
    {
        Add("document", _ => Give(_page.Document));
        Add("root", _ => Give(_page.Root));
        Add("body", _ => Give(_page.Body));
        Add("kind", a => Number(Need(a, 0) switch
        {
            { IsText: true } => 3,
            { Name: HtmlNode.CommentName } => 8,
            { Name: HtmlNode.DocumentName } => 9,
            { Name: HtmlNode.FragmentName } => 11,
            _ => 1,
        }));
        Add("name", a => Words(Need(a, 0).Name));
        Add("isPicture", a => Flag(IsPicture(Need(a, 0))));
        Add("parent", a => Give(ParentOf(Need(a, 0))));
        Add("children", a => Give(ChildrenOf(Need(a, 0)).Where(child => !IsTrue(a, 1) || child.IsElement)));
        Add("childAt", a => Give(ChildrenOf(Need(a, 0)) is { Count: > 0 } all ? all[Real(a, 1) < 0 ? all.Count - 1 : 0] : null));
        Add("sibling", a =>
        {
            HtmlNode node = Need(a, 0);
            int step = Real(a, 1) < 0 ? -1 : 1;
            for (int i = node.Index + step; node.Parent is { } parent && i >= 0 && i < parent.Children.Count; i += step)
            {
                if (!IsTrue(a, 2) || parent.Children[i].IsElement)
                {
                    return Give(parent.Children[i]);
                }
            }

            return JsValue.Null;
        });
        Add("contains", a => Flag(Contains(Need(a, 0), Find(a, 1))));
        Add("compare", a => Number(Compare(Need(a, 0), Need(a, 1))));
        Add("getText", a => Words(Need(a, 0) is var node && (node.IsText || node.Name == HtmlNode.CommentName) ? node.Text : node.InnerText));
        Add("getAttribute", a => Words(Need(a, 0)[Text(a, 1)]));
        Add("getAttributeNames", a => Give(Need(a, 0).AttributeNames));
        Add("getById", a => Give(FindNamed(Text(a, 1))));
        Add("find", a => Give(Select(Need(a, 0), Text(a, 1), IsTrue(a, 2))));
        Add("matches", a =>
        {
            HtmlNode node = Need(a, 0);
            CssSelector[] selectors = Read(Text(a, 1));
            Refresh(PageForm.GetRoot(node));
            return Flag(node.IsElement && Array.Exists(selectors, selector => selector.Matches(node)));
        });
        Add("getHtml", a =>
        {
            var text = new StringBuilder();
            Write(Need(a, 0), text, IsTrue(a, 1));
            return Words(text.ToString());
        });
        Add("getContent", a =>
        {
            HtmlNode node = Need(a, 0);
            if (node.TemplateContent is null)
            {
                Change(() =>
                {
                    node.TemplateContent = new HtmlNode(HtmlNode.FragmentName, null);
                    Move(node, node.TemplateContent, 0);
                });
            }

            return Give(node.TemplateContent);
        });
        Add("getTitle", _ => Words(_page.Title));
        Add("currentScript", _ => Give(_host.Current));
        Add("readyState", _ => Words(_runtime.State));
    }

    private void AddChanges()
    {
        Add("create", a => Give(new HtmlNode(CheckName(Text(a, 0)), null)));
        Add("createText", a => Give(new HtmlNode(Text(a, 0))));
        Add("createComment", a => Give(new HtmlNode(HtmlNode.CommentName, null) { Text = Text(a, 0) }));
        Add("createFragment", _ => Give(new HtmlNode(HtmlNode.FragmentName, null)));
        Add("parse", a =>
        {
            var document = new HtmlNode(HtmlNode.FragmentName, null);
            document.Add(HtmlParser.Parse(CheckLength(Text(a, 0)), keepsScripts: true));
            MarkScripts(document);
            return Give(document);
        });
        Add("copy", a => Give(Need(a, 0).Copy(IsTrue(a, 1))));
        Add("insert", a => Insert(Need(a, 0), Need(a, 1), Find(a, 2)));
        Add("remove", a =>
        {
            HtmlNode node = Need(a, 0);
            Change(node.Detach);
        });
        Add("setText", a =>
        {
            HtmlNode node = Need(a, 0);
            string text = Text(a, 1);
            Change(() =>
            {
                if (node.IsText || node.Name == HtmlNode.CommentName)
                {
                    node.Text = text;
                    return;
                }

                node.Clear();
                if (text.Length > 0)
                {
                    node.Add(new HtmlNode(text));
                }
            });
            if (node.Name is "script")
            {
                _runtime.NoteInserted(node);
            }
        });
        Add("setHtml", a =>
        {
            HtmlNode node = Need(a, 0);
            HtmlNode piece = HtmlParser.ParsePiece(CheckLength(Text(a, 1)));
            CheckDepth(node, piece);
            _host.NoteAttributes(piece);

            // Scripts that come as text never run. That is so in every browser, and pages rely on it.
            MarkScripts(piece);
            Change(() =>
            {
                node.TemplateContent = null;
                node.Clear();
                Move(piece, node, 0);
            });
            CheckCount(1 + node.Children.Count);
        });
        Add("setAttribute", a =>
        {
            HtmlNode node = Need(a, 0);
            string name = CheckName(Text(a, 1));
            string? value = TextOrNull(a, 2);
            if (node[name] == value)
            {
                return;
            }

            Change(() => node.SetAttribute(name, value));
            if (name.StartsWith("on", StringComparison.Ordinal))
            {
                _host.NoteListener(name[2..]);
            }
            else if (name == "src" && value is not null && node.Name == "script")
            {
                _runtime.NoteInserted(node);
            }
        });
        Add("setTitle", a =>
        {
            string title = Text(a, 0).Trim();
            Change(() => _page.Title = title);
        });
        Add("write", a =>
        {
            HtmlNode piece = HtmlParser.ParsePiece(CheckLength(Text(a, 0)));
            _host.NoteAttributes(piece);
            _runtime.Write(piece, _host.Current);
        });
    }

    private void AddForms()
    {
        Add("getForm", a => Give(PageForm.FindForm(Need(a, 0))));
        Add("getFields", a => Give(PageForm.GetFields(Need(a, 0))));
        Add("getLabelled", a => Give(PageForm.FindLabelled(Need(a, 0))));
        Add("getValue", a => Words(PageForm.GetValue(Need(a, 0))));
        Add("setValue", a =>
        {
            HtmlNode node = Need(a, 0);
            string value = Text(a, 1);
            if (PageForm.GetValue(node) != value)
            {
                Change(() =>
                {
                    node.Value = value;
                    node.ValueStamp++;
                });
            }
        });
        Add("isChosen", a => Flag(PageForm.IsChosen(Need(a, 0))));
        Add("choose", a =>
        {
            HtmlNode node = Need(a, 0);
            Change(() => PageForm.Choose(node, IsTrue(a, 1)));
        });
        Add("isValid", a => Flag(PageForm.IsValid(Need(a, 0))));
        Add("collect", a => Give(PageForm.Collect(Need(a, 0), Find(a, 1)).SelectMany(static field => new[] { field.Key, field.Value })));
        Add("encodeForm", a =>
        {
            string[] all = [.. a.Length > 0 && a[0] is JsArray list ? list.Select(static item => item.ToString()) : []];
            return Words(PageForm.Encode(all.Chunk(2).Where(static pair => pair.Length == 2).Select(static pair => KeyValuePair.Create(pair[0], pair[1]))));
        });
        Add("submit", a => _runtime.Send(Need(a, 0), Find(a, 1)));
        Add("requestSubmit", a => _runtime.RequestSending(Need(a, 0), Find(a, 1)));
        Add("reset", a =>
        {
            HtmlNode form = Need(a, 0);
            Change(() =>
            {
                PageForm.Reset(form);
                foreach (HtmlNode field in PageForm.GetFields(form))
                {
                    field.ValueStamp++;
                }
            });
        });
        Add("click", a => _runtime.Click(Need(a, 0), null, isNewTab: false));
        Add("focus", a => _runtime.Host.Request(new PageRequest(PageRequestKind.Focus) { Node = Find(a, 0) }));
        Add("focused", _ => Give(_runtime.Focused));
    }

    private void AddWindow()
    {
        Add("address", _ => Words(_page.Address.AbsoluteUri));
        Add("base", _ => Words(_page.BaseAddress.AbsoluteUri));
        Add("go", a =>
        {
            if (Text(a, 0) is var link && link.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _runtime.Host.Request(new PageRequest(PageRequestKind.Go) { Address = WebAddress.TryResolve(_page.BaseAddress, link, out Uri? address) ? address : null, IsInPlace = IsTrue(a, 1) });
        });
        Add("open", a =>
        {
            if (_runtime.HasGesture && WebAddress.TryResolve(_page.BaseAddress, Text(a, 0), out Uri? address))
            {
                _runtime.Host.Request(new PageRequest(PageRequestKind.Go) { Address = address, IsNewTab = true });
            }
        });
        Add("reload", _ => _runtime.Host.Request(new PageRequest(PageRequestKind.Reload)));
        Add("move", a => _runtime.Host.Request(new PageRequest(PageRequestKind.Move) { Place = Math.Clamp(Real(a, 0), -100, 100) }));
        Add("historyLength", _ => Number(_runtime.HistoryLength));
        Add("rename", a =>
        {
            if (!WebAddress.TryResolve(_page.Address, Text(a, 0), out Uri? address) || !WebSite.AreSame(address, _page.Address))
            {
                // Otherwise a page could call itself the bank.
                throw Fail("A page cannot take the address of another server.");
            }

            _page.Address = address;
            _runtime.Host.Request(new PageRequest(PageRequestKind.Rename) { Address = address, State = TextOrNull(a, 1), IsInPlace = IsTrue(a, 2) });
        });
        Add("view", _ => List([Number(_runtime.Window.Scroll), Number(Math.Round(_runtime.Window.Width)), Number(Math.Round(_runtime.Window.Height)), Number(GetLayout()?.Height ?? 0)]));
        Add("getRoom", a =>
        {
            (double x, double y, double width, double height) = GetLayout()?.FindRoom(Need(a, 0)) ?? default;
            return List([Number(x), Number(y - (IsTrue(a, 1) && width > 0 ? _runtime.Window.Scroll : 0)), Number(width), Number(height)]);
        });
        Add("findAt", a => Give(GetLayout()?.FindNode(Real(a, 0), Real(a, 1) + _runtime.Window.Scroll)));
        Add("scroll", a => _runtime.Host.Request(Find(a, 0) is { } node
            ? new PageRequest(PageRequestKind.Scroll) { Place = GetLayout()?.FindRoom(node)?.Y ?? _runtime.Window.Scroll }
            : new PageRequest(PageRequestKind.Scroll) { Place = Math.Max(0, Real(a, 1)) }));
        Add("getStyle", a =>
        {
            GetLayout();
            return Describe(Need(a, 0));
        });
        Add("matchesMedia", a => Flag(new StyleSheet(_runtime.Window.Width).IsWanted("@media " + Text(a, 0))));
        Add("ask", a =>
        {
            if (_runtime.HasGesture)
            {
                _questions = 0;
            }

            // Otherwise a page could keep its reader busy for ever.
            if (++_questions > MaximumQuestions)
            {
                return JsValue.Null;
            }

            PageQuestionKind kind = Text(a, 0) switch { "alert" => PageQuestionKind.Notice, "confirm" => PageQuestionKind.Choice, _ => PageQuestionKind.Text };
            _host.Limits.Pause();
            string? answer = _runtime.Host.Ask(new PageQuestion(kind, Text(a, 1), Text(a, 2)), _runtime.Closing);
            _host.Limits.Resume();
            return Words(answer);
        });
        Add("getCookies", _ => Words(_runtime.Services.Cookies?.GetVisible(_page.Address) ?? ""));
        Add("setCookie", a => _runtime.Services.Cookies?.Set(_page.Address, _page.Address, Text(a, 0), isScript: true));
        Add("hasCookies", _ => Flag(_runtime.Services.Cookies is not null));
        Add("getStored", a => Words(_runtime.Services.Storage.Get(GetPlace(IsTrue(a, 0)), Text(a, 1))));
        Add("getStoredKeys", a => Give(_runtime.Services.Storage.GetKeys(GetPlace(IsTrue(a, 0)))));
        Add("store", a => Flag(_runtime.Services.Storage.Set(GetPlace(IsTrue(a, 0)), Text(a, 1), TextOrNull(a, 2))));
        Add("request", a =>
        {
            string[] headers = [.. a.Length > 2 && a[2] is JsArray list ? list.Select(static item => item.ToString()) : []];
            var question = new ScriptQuestion(Text(a, 0), Text(a, 1), [.. headers.Chunk(2).Where(static pair => pair.Length == 2).Select(static pair => KeyValuePair.Create(pair[0], pair[1]))], TextOrNull(a, 3), IsTrue(a, 4));
            JsValue done = a[5];
            _runtime.LoadLater(() => _network.Load(question), result =>
            {
                ScriptAnswer answer = result as ScriptAnswer ?? ScriptAnswer.Failed("Broken");
                _host.Call(done, Number(answer.Status), Words(answer.Reason), Words(answer.Address), Give(answer.Headers.SelectMany(static header => new[] { header.Key, header.Value })), Words(answer.Text));
            });
        });
    }

    private void AddTools()
    {
        Add("listen", a => _host.NoteListener(Text(a, 0)));
        Add("compile", a => _host.Compile(Text(a, 0), Text(a, 1)));
        Add("evaluate", a => _host.Evaluate(Text(a, 0)));
        Add("startTimer", a => Number(_host.StartTimer(a[0], Real(a, 1), IsTrue(a, 2))));
        Add("stopTimer", a => _host.StopTimer((int)Math.Clamp(Real(a, 0), 0, int.MaxValue)));
        Add("log", a => _host.NoteMessage(Text(a, 0), Text(a, 1)));
        Add("now", _ => Number(Environment.TickCount64));
        Add("agent", _ => Words(WebLoader.Agent));
        Add("languages", _ => Give(_runtime.Services.Languages.Split(',').Select(static language => language.Split(';')[0].Trim())));
        Add("newUuid", _ => Words(Guid.NewGuid().ToString()));
        Add("random", a => Give(RandomNumberGenerator.GetBytes((int)Math.Clamp(Real(a, 0), 0, MaximumRandom))));
        Add("toBytes", a => Give(Encoding.UTF8.GetBytes(CheckLength(Text(a, 0)))));
        Add("fromBytes", a => Words(a[0] is JsArray list ? Encoding.UTF8.GetString([.. list.Select(static item => (byte)item.AsNumber())]) : ""));
        Add("toBase64", a => Words(Text(a, 0) is var text && text.All(static letter => letter < 256) ? Convert.ToBase64String(Encoding.Latin1.GetBytes(text)) : null));
        Add("fromBase64", a =>
        {
            string text = string.Concat(Text(a, 0).Where(static letter => !char.IsWhiteSpace(letter))).TrimEnd('=');
            byte[] bytes = new byte[text.Length];
            return Words(Convert.TryFromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '='), bytes, out int count) ? Encoding.Latin1.GetString(bytes, 0, count) : null);
        });
        Add("parseUrl", a => ReadAddress(Text(a, 0), Text(a, 1)) is { } address
            ? Give([
                address.AbsoluteUri, address.Scheme is "http" or "https" ? address.GetLeftPart(UriPartial.Authority) : "null", address.Scheme + ":",
                address.IsDefaultPort || address.Port < 0 ? address.IdnHost : string.Create(CultureInfo.InvariantCulture, $"{address.IdnHost}:{address.Port}"), address.IdnHost,
                address.IsDefaultPort || address.Port < 0 ? "" : address.Port.ToString(CultureInfo.InvariantCulture), address.AbsolutePath, address.Query.Length > 1 ? address.Query : "", address.Fragment.Length > 1 ? address.Fragment : "",
            ])
            : JsValue.Null);
    }

    private JsArray Give(byte[] bytes) => List(bytes.Select(static each => (JsValue)JsNumber.Create((int)each)));

    /// <summary>What was kept only for this tab has another name.</summary>
    private string GetPlace(bool isLasting) => (isLasting ? "" : "session ") + _page.Address.GetLeftPart(UriPartial.Authority);

    private static Uri? ReadAddress(string link, string page)
    {
        link = link.Trim();
        int colon = link.IndexOf(':', StringComparison.Ordinal);
        bool isWhole = colon > 0 && char.IsAsciiLetter(link[0]) && link.AsSpan(0, colon).IndexOfAnyExceptInRange('+', 'z') < 0 && link.AsSpan(0, colon).IndexOfAny('/', '?') < 0;

        // Without a page only a whole address means something. Otherwise .NET takes "/a" for a file.
        return isWhole ? Uri.TryCreate(link, UriKind.Absolute, out Uri? address) ? address : null
            : page.Length > 0 && Uri.TryCreate(page, UriKind.Absolute, out Uri? known) && Uri.TryCreate(known, link, out Uri? resolved) ? resolved
            : null;
    }

    private string CheckName(string name) =>
        name.Length is > 0 and < 200 && name[0] != '#' && !name.Any(static letter => char.IsWhiteSpace(letter) || letter is '<' or '>' or '/' or '=' or '"' or '\'' or '\0')
            ? name
            : throw Fail($"'{(name.Length > 50 ? name[..50] : name)}' cannot be a name.");

    private string CheckLength(string text) => text.Length <= MaximumText ? text : throw new JavaScriptException(_host.RangeError, "The text is too long.");

    private void CheckDepth(HtmlNode parent, HtmlNode child)
    {
        if (parent.GetDepth() + 1 + child.GetHeight() > HtmlNode.MaximumDepth)
        {
            throw new JavaScriptException(_host.RangeError, "The page is nested too deeply.");
        }
    }

    /// <summary>Counting takes a while, so it happens only after many changes.</summary>
    private void CheckCount(int added)
    {
        _changes += added;
        if (_changes < ChangesForCount)
        {
            return;
        }

        _changes = 0;
        _host.Limits.CheckMemory();
        if (_page.Root.Descendants.Take(MaximumNodes + 1).Count() > MaximumNodes)
        {
            throw new JavaScriptException(_host.RangeError, "The page has too many parts.");
        }
    }

    private static void MarkScripts(HtmlNode root)
    {
        foreach (HtmlNode script in root.Descendants.Where(static node => node.Name == "script"))
        {
            script.HasRun = true;
        }
    }

    private static void Move(HtmlNode from, HtmlNode to, int index)
    {
        HtmlNode[] all = [.. from.Children];
        from.Clear();
        foreach (HtmlNode child in all)
        {
            to.Insert(child, index++);
        }
    }

    private void Change(Action change) => _runtime.Change(change);

    private void Insert(HtmlNode parent, HtmlNode node, HtmlNode? before)
    {
        if (parent.IsText || parent == _page.Document || node == _page.Root || node == _page.Document || node.Contains(parent) || (before is not null && before.Parent != parent))
        {
            throw Fail("This cannot be put there.");
        }

        if (node == before)
        {
            return;
        }

        CheckDepth(parent, node);
        HtmlNode[] added = node.Name == HtmlNode.FragmentName ? [.. node.Children] : [node];
        Change(() =>
        {
            if (node.Name == HtmlNode.FragmentName)
            {
                node.Clear();
            }
            else
            {
                node.Detach();
            }

            int index = before?.Index ?? parent.Children.Count;
            foreach (HtmlNode child in added)
            {
                parent.Insert(child, index++);
            }
        });
        CheckCount(added.Length);
        foreach (HtmlNode child in added)
        {
            _runtime.NoteInserted(child);
        }
    }

    private int Compare(HtmlNode node, HtmlNode other)
    {
        const int Apart = 1, Before = 2, After = 4, Around = 8, Inside = 16;
        if (node == other)
        {
            return 0;
        }

        if (Contains(node, other))
        {
            return Inside | After;
        }

        if (Contains(other, node))
        {
            return Around | Before;
        }

        HtmlNode root = PageForm.GetRoot(node);
        return root != PageForm.GetRoot(other) ? Apart | Before
            : root.Descendants.First(each => each == node || each == other) == node ? After
            : Before;
    }

    private HtmlNode? FindNamed(string name)
    {
        if (_names is not { } known || known.Version != _page.Version)
        {
            var all = new Dictionary<string, HtmlNode>();
            foreach (HtmlNode node in _page.Root.Descendants)
            {
                if (node["id"] is { Length: > 0 } id)
                {
                    all.TryAdd(id, node);
                }
            }

            _names = known = (_page.Version, all);
        }

        return known.Names.GetValueOrDefault(name);
    }

    private CssSelector[] Read(string text)
    {
        if (!_selectors.TryGetValue(text, out CssSelector[]? selectors))
        {
            CssSelector?[] parts = [.. StyleSheet.SplitOutside(text.Replace(":scope", $"[{Scope}]", StringComparison.Ordinal), ',').Select(static part => CssSelector.Parse(part.Trim()))];
            if (parts.Length == 0 || Array.Exists(parts, static part => part is null))
            {
                throw new JavaScriptException(_host.SyntaxError, $"'{(text.Length > 100 ? text[..100] : text)}' is not a valid selector.");
            }

            if (_selectors.Count >= MaximumKnownSelectors)
            {
                _selectors.Clear();
            }

            _selectors[text] = selectors = parts!;
        }

        return selectors;
    }

    private const string Scope = "sail-scope";

    private HtmlNode[] Select(HtmlNode from, string text, bool isFirst)
    {
        CssSelector[] selectors = Read(text);
        HtmlNode start = from == _page.Document ? _page.Root : from;
        Refresh(PageForm.GetRoot(start));
        bool isScoped = text.Contains(":scope", StringComparison.Ordinal);
        if (isScoped)
        {
            Mark("");
        }

        try
        {
            IEnumerable<HtmlNode> found = (from == start ? start.Descendants : start.Descendants.Prepend(start))
                .Where(node => node.IsElement && Array.Exists(selectors, selector => selector.Matches(node)));
            return [.. isFirst ? found.Take(1) : found];
        }
        finally
        {
            if (isScoped)
            {
                Mark(null);
            }
        }

        void Mark(string? value)
        {
            lock (_page.SyncRoot)
            {
                start.SetAttribute(Scope, value);
            }
        }
    }

    /// <summary>The selectors need to know what is around each element.</summary>
    private void Refresh(HtmlNode root)
    {
        if (_refreshed is not { } done || done.Root != root || done.Version != _page.Version)
        {
            root.RefreshSurroundings();
            _refreshed = (root, _page.Version);
        }
    }

    /// <summary>The layout of the page as it is now. A script that asks too often gets an old one.</summary>
    private PageLayout? GetLayout()
    {
        PageLayout? known = _runtime.Layout;
        if (known?.Version == _page.Version)
        {
            return known;
        }

        long now = Environment.TickCount64;
        if (now - _layingSince > 2 * MostForLayouts)
        {
            (_layingSince, _laying) = (now, 0);
        }

        if (known is not null && _laying > MostForLayouts)
        {
            return known;
        }

        _host.Limits.Pause();
        PageLayout? layout = _runtime.Host.Lay();
        _host.Limits.Resume();
        _laying += Environment.TickCount64 - now;
        return _runtime.Layout = layout ?? known;
    }

    private JsObject Describe(HtmlNode node)
    {
        var result = new JsObject(_engine);
        if (node.Style is not { } style || !_page.Root.Contains(node))
        {
            return result;
        }

        (double _, double _, double width, double height) = _runtime.Layout?.FindRoom(node) ?? default;
        Set("display", style.Display switch
        {
            PageDisplay.None => "none",
            PageDisplay.Inline => "inline",
            PageDisplay.Table => "table",
            PageDisplay.Row => "flex",
            _ => "block",
        });
        Set("visibility", style.IsHidden ? "hidden" : "visible");
        Set("color", Color(style.Text.Color));
        Set("background-color", Color(style.Background));
        Set("font-size", Pixels(style.Text.Size));
        Set("font-weight", style.Text.IsBold ? "700" : "400");
        Set("font-style", style.Text.IsItalic ? "italic" : "normal");
        Set("line-height", Pixels(style.Text.Size * style.LineHeight));
        Set("text-align", style.Alignment.ToString().ToUpperInvariant() switch { "CENTER" => "center", "RIGHT" => "right", _ => "left" });
        Set("width", Pixels(width));
        Set("height", Pixels(height));
        Set("position", "static");
        Set("opacity", "1");
        Set("overflow", "visible");
        Set("float", "none");
        foreach ((string name, PageEdges edges, string end) in new[] { ("margin", style.Margin, ""), ("padding", style.Padding, ""), ("border", style.Border, "-width") })
        {
            Set($"{name}-top{end}", Pixels(edges.Top));
            Set($"{name}-right{end}", Pixels(edges.Right));
            Set($"{name}-bottom{end}", Pixels(edges.Bottom));
            Set($"{name}-left{end}", Pixels(edges.Left));
        }

        return result;

        void Set(string name, string value) => result.Set(name, new JsString(value));

        static string Pixels(double value) => string.Create(CultureInfo.InvariantCulture, $"{Math.Round(value, 2)}px");

        static string Color(uint color) => color >> 24 == 255
            ? string.Create(CultureInfo.InvariantCulture, $"rgb({(color >> 16) & 255}, {(color >> 8) & 255}, {color & 255})")
            : string.Create(CultureInfo.InvariantCulture, $"rgba({(color >> 16) & 255}, {(color >> 8) & 255}, {color & 255}, {Math.Round((color >> 24) / 255.0, 3)})");
    }
}
