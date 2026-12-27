using System.Globalization;
using Cosmos.Executable.Lua;
using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Core.Lua;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Execution;
using LuaLimits = TheSailOS.Core.Lua.LuaLimits;

namespace TheSailOS.Core.Packages.Ui;

/// <summary>
/// A package with a window. It runs in a process of its own as long as the window is open: first its script, which says
/// what is in the window, and then its functions, one after another, whenever something happens.
/// </summary>
public sealed class PackageApp : IDisposable
{
    private const int MillisecondsForStart = 20_000;
    private const int MillisecondsForEvent = 8_000;
    private const int MaximumElements = 1000;
    private const int MaximumShapes = 5000;
    private const int MaximumText = 100_000;
    private const int MaximumTimers = 100;
    private const int MaximumWaiting = 200;
    private const int LeastInterval = 20;
    private const int MaximumLevels = 30;

    private static readonly Lazy<string> s_library = new(static () =>
    {
        using Stream stream = typeof(PackageApp).Assembly.GetManifestResourceStream("Ui.lua")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    private readonly SystemRuntime _runtime;
    private readonly ShellSession _session;
    private readonly InstalledPackage _package;
    private readonly IAppHost _host;
    private readonly object _lock = new();
    private readonly Queue<(string Kind, int Id, object[] Values)> _events = [];
    private readonly CancellationTokenSource _closing = new();
    private readonly Dictionary<int, Element> _elements = [];
    private readonly Dictionary<int, (long Due, int Interval)> _timers = [];
    private LuaMachine _machine = null!;
    private int _dispatcher;
    private int _lastElement;
    private int _lastTimer;
    private int _root;
    private int _drawn;
    private int _wanted;
    private List<AppShape> _shapes = [];
    private bool _hasChanged;
    private bool _isClosed;
    private bool _hasEnded;

    public PackageApp(SystemRuntime runtime, ShellSession session, InstalledPackage package, IAppHost host)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        _runtime = runtime;
        _session = session;
        _package = package;
        _host = host;
    }

    /// <summary>Whether nothing waits to be done, but for timers.</summary>
    public bool IsIdle
    {
        get
        {
            lock (_lock)
            {
                return _events.Count == 0 && !IsBusy;
            }
        }
    }

    private bool IsBusy { get; set; } = true;

    /// <exception cref="InvalidOperationException">There is no memory for a process.</exception>
    public void Start() => _runtime.Processes.Start(_package.Name, _session.UserName, ProcessKind.Job, Run, Dispose);

    /// <summary>Something has happened in the window.</summary>
    /// <param name="kind">Such as <c>click</c>, <c>change</c> or <c>key</c>.</param>
    /// <param name="id">The part it happened to.</param>
    /// <param name="values">Texts, numbers and yes or no for the function of the package.</param>
    public void Post(string kind, int id, params object[] values)
    {
        lock (_lock)
        {
            if (_isClosed || _events.Count >= MaximumWaiting)
            {
                return;
            }

            // The mouse is faster than most scripts. Only its last place counts.
            if (kind == "move" && _events.Any(static waiting => waiting.Kind == "move"))
            {
                return;
            }

            _events.Enqueue((kind, id, values));
            Monitor.PulseAll(_lock);
        }
    }

    /// <summary>The window is closed.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            _isClosed = true;
            _events.Clear();
            Monitor.PulseAll(_lock);

            // Still in the lock: the process of the package lets go of this as soon as it sees that the window is closed.
            _closing.Cancel();
        }
    }

    private void Run(SailProcess process)
    {
        string? message = null;
        try
        {
            using var output = new AppOutput(_host.Report);
            var terminal = new ShellTerminal(output, output, new BackgroundPrompt()) { IsInteractive = false };
            var limits = new LuaLimits(() => _isClosed || process.IsCancelled, () => _runtime.Probe.FreeMemory);
            using var machine = new LuaMachine(limits, new LuaSystem(_runtime, terminal, new PackageAccess(_session, _package)));
            _machine = machine;
            OpenLibrary();
            Do(MillisecondsForStart, () => machine.Run(_runtime.Packages.ReadMain(_session, _package), _package.Manifest.Main, []));
            while (machine.ExitCode is null && !_hasEnded && Next() is { } next)
            {
                Do(MillisecondsForEvent, () => Dispatch(next.Kind, next.Id, next.Values));
            }
        }
        catch (LuaStoppedException exception)
        {
            message = _isClosed ? null : exception.Message;
        }
#pragma warning disable CA1031 // A package from a stranger must not take the desktop with it.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            message = exception.Message;
        }

        bool wasOpen = !_isClosed;
        Dispose();
        lock (_lock)
        {
            _closing.Dispose();
        }

        if (wasOpen)
        {
            _host.Close(message);
        }
    }

    /// <summary>Runs something of the package and shows what has changed. A mistake in it does not end the package.</summary>
    private void Do(int milliseconds, Action work)
    {
        _machine.Limits.Begin(milliseconds);
        try
        {
            work();
        }
        catch (LuaFailedException exception) when (_root != 0)
        {
            _host.Report(exception.Message);
        }

        _machine.Limits.End();
        if (_hasChanged && _root != 0)
        {
            _hasChanged = false;
            _host.Show(Describe(_root, 0));
        }

        // Only now is the part certainly in the window.
        if (_wanted != 0 && _root != 0)
        {
            _host.Focus(_wanted);
            _wanted = 0;
        }
    }

    private (string Kind, int Id, object[] Values)? Next()
    {
        lock (_lock)
        {
            IsBusy = false;
            while (!_isClosed)
            {
                if (_events.TryDequeue(out var next))
                {
                    IsBusy = true;
                    return next;
                }

                // A script that shows nothing has nothing more to do.
                if (_root == 0)
                {
                    return null;
                }

                if (_timers.Count == 0)
                {
                    Monitor.Wait(_lock);
                    continue;
                }

                (int id, (long due, int interval)) = _timers.MinBy(static timer => timer.Value.Due);
                long wait = due - Environment.TickCount64;
                if (wait > 0)
                {
                    Monitor.Wait(_lock, (int)Math.Min(wait, int.MaxValue));
                    continue;
                }

                if (interval > 0)
                {
                    // A slow package does not have to catch up.
                    _timers[id] = (Math.Max(due + interval, Environment.TickCount64), interval);
                }
                else
                {
                    _timers.Remove(id);
                }

                IsBusy = true;
                return ("timer", id, []);
            }

            return null;
        }
    }

    private void Dispatch(string kind, int id, object[] values)
    {
        // What somebody has typed or chosen is so before the package hears of it.
        if (_elements.TryGetValue(id, out Element? element) && values.Length > 0 && kind == "change")
        {
            element.Now = values[0] switch
            {
                bool isChecked => element.Now with { IsChecked = isChecked },
                int index => element.Now with { Index = index },
                _ => element.Now with { Value = values[0].ToString()! },
            };
        }
        else if (kind == "size" && element is not null)
        {
            element.Size = ((double)values[0], (double)values[1]);
            values = [];
        }

        ILuaState state = _machine.State;
        state.RawGetI(LuaDef.LUA_REGISTRYINDEX, _dispatcher);
        state.PushText(kind);
        state.PushInteger(id);
        foreach (object value in values)
        {
            switch (value)
            {
                case bool flag:
                    state.PushBoolean(flag);
                    break;
                case int number:
                    state.PushInteger(kind == "change" ? number + 1 : number);
                    break;
                case double number:
                    state.PushNumber(number);
                    break;
                default:
                    state.PushText(value.ToString());
                    break;
            }
        }

        _machine.Call(2 + values.Length, 0);
    }

    private AppElement Describe(int id, int level)
    {
        Element element = _elements[id];
        return element.Children.Count == 0 || level > MaximumLevels ? element.Now : element.Now with { Children = [.. element.Children.Select(child => Describe(child, level + 1))] };
    }

    private Element Get(ILuaState state) =>
        _elements.GetValueOrDefault((int)Math.Clamp(state.L_CheckInteger(1), 0, int.MaxValue)) ?? throw new LuaFailedException("this part is not there any more");

    private static double Number(ILuaState state, int index, double most = 100_000)
    {
        double number = state.L_CheckNumber(index);
        return double.IsFinite(number) ? Math.Clamp(number, -most, most) : 0;
    }

    private static string Color(ILuaState state, int index) => state.L_OptString(index, "text") is { Length: <= 20 } color ? color : throw new LuaFailedException("this is no colour");

    private void OpenLibrary()
    {
        ILuaState state = _machine.State;
        if (state.L_LoadBufferX(LuaText.Encode(s_library.Value), "=ui", "t") != ThreadStatus.LUA_OK)
        {
            throw new LuaFailedException(state.ToString(-1));
        }

        state.NewTable();
        AddElements();
        AddDrawing();
        AddWindow();
        _machine.Call(1, 1);
        _dispatcher = state.L_Ref(LuaDef.LUA_REGISTRYINDEX);
    }

    private void Add(string name, Func<ILuaState, int> function)
    {
        _machine.Push(function);
        _machine.State.SetField(-2, name);
    }

    private void Add(string name, Action<ILuaState> function) => Add(name, state =>
    {
        function(state);
        return 0;
    });

    private void AddElements()
    {
        Add("create", state =>
        {
            if (_elements.Count >= MaximumElements)
            {
                throw new LuaFailedException("the window has too many parts");
            }

            AppElementKind kind = Enum.Parse<AppElementKind>(state.GetText(1), ignoreCase: true);
            _elements[++_lastElement] = new Element(new AppElement(_lastElement, kind) { Gap = kind is AppElementKind.Column or AppElementKind.Row ? 8 : 0 });
            state.PushInteger(_lastElement);
            return 1;
        });
        Add("add", state =>
        {
            Element parent = Get(state);
            int child = (int)state.L_CheckInteger(2);
            if (parent.Now.Kind is not (AppElementKind.Column or AppElementKind.Row) || !_elements.ContainsKey(child))
            {
                throw new LuaFailedException("only columns and rows have parts");
            }

            // A part in itself would have no end.
            if (child == parent.Now.Id || Contains(child, parent.Now.Id, 0))
            {
                throw new LuaFailedException("a part cannot be in itself");
            }

            foreach (Element other in _elements.Values)
            {
                other.Children.Remove(child);
            }

            parent.Children.Add(child);
            _hasChanged = true;
        });
        Add("clear", state =>
        {
            Element parent = Get(state);
            foreach (int child in parent.Children.ToArray())
            {
                Forget(child, 0);
            }

            parent.Children.Clear();
            _hasChanged = true;
        });
        Add("remove", state =>
        {
            int id = Get(state).Now.Id;
            foreach (Element other in _elements.Values)
            {
                other.Children.Remove(id);
            }

            Forget(id, 0);
            _hasChanged = true;
        });
        Add("listen", state =>
        {
            Element element = Get(state);
            var events = new HashSet<string>(element.Now.Events);
            _ = state.ToBoolean(3) ? events.Add(state.GetText(2)) : events.Remove(state.GetText(2));
            element.Now = element.Now with { Events = events };
            _hasChanged = true;
        });
        Add("options", state =>
        {
            Element element = Get(state);
            element.Now = element.Now with { Options = [.. Enumerable.Range(2, Math.Max(0, state.GetTop() - 1)).Select(state.GetText)] };
            _hasChanged = true;
        });
        Add("set", state =>
        {
            Element element = Get(state);
            AppElement next = Change(state, element.Now, state.GetText(2));
            _hasChanged |= next != element.Now;
            element.Now = next;
        });
        Add("get", state =>
        {
            AppElement now = Get(state).Now;
            switch (state.GetText(2))
            {
                case "text":
                    state.PushText(now.Text);
                    break;
                case "value" when now.Kind == AppElementKind.Progress:
                    state.PushNumber(double.TryParse(now.Value, CultureInfo.InvariantCulture, out double number) ? number : 0);
                    break;
                case "value":
                    state.PushText(now.Value);
                    break;
                case "checked":
                    state.PushBoolean(now.IsChecked);
                    break;
                case "index":
                    state.PushInteger(now.Index + 1);
                    break;
                case "enabled":
                    state.PushBoolean(now.IsEnabled);
                    break;
                case "visible":
                    state.PushBoolean(now.IsVisible);
                    break;
                default:
                    state.PushNil();
                    break;
            }

            return 1;
        });
    }

    private static AppElement Change(ILuaState state, AppElement element, string name)
    {
        const int Value = 3;
        switch (name)
        {
            case "text":
                return element with { Text = Text() };
            case "hint":
                return element with { Hint = Text() };
            case "value":
                string value = element.Kind == AppElementKind.Progress ? Math.Clamp(state.L_CheckNumber(Value), 0, 1).ToString(CultureInfo.InvariantCulture) : Text();
                return value == element.Value ? element : element with { Value = value, Stamp = element.Stamp + 1 };
            case "checked":
                return state.ToBoolean(Value) == element.IsChecked ? element : element with { IsChecked = state.ToBoolean(Value), Stamp = element.Stamp + 1 };
            case "index":
                return element with { Index = (int)Math.Clamp(state.L_CheckInteger(Value) - 1, -1, element.Options.Count - 1), Stamp = element.Stamp + 1 };
            case "enabled":
                return element with { IsEnabled = state.ToBoolean(Value) };
            case "visible":
                return element with { IsVisible = state.ToBoolean(Value) };
            case "size":
                return element with { Size = Math.Clamp(Number(state, Value), 6, 200) };
            case "bold":
                return element with { IsBold = state.ToBoolean(Value) };
            case "color":
                return element with { Color = Color(state, Value) };
            case "align":
                return element with { Align = Text() };
            case "width":
                return element with { Width = Math.Clamp(Number(state, Value), 0, 4000) };
            case "height":
                return element with { Height = Math.Clamp(Number(state, Value), 0, 4000) };
            case "grow":
                return element with { IsGrowing = state.ToBoolean(Value) };
            case "gap":
                return element with { Gap = Math.Clamp(Number(state, Value), 0, 200) };
            case "padding":
                return element with { Padding = Math.Clamp(Number(state, Value), 0, 200) };
            case "lines":
                return element with { Lines = (int)Math.Clamp(state.L_CheckInteger(Value), 1, 100) };
            case "scroll":
                return element with { CanScroll = state.ToBoolean(Value) };
            default:
                throw new LuaFailedException($"a part of a window has no '{name}'");
        }

        string Text()
        {
            string text = state.Type(Value) == LuaType.LUA_TNIL ? "" : LuaText.Decode(state.L_ToString(Value));
            return text.Length <= MaximumText ? text : throw new LuaFailedException("the text is too long");
        }
    }

    private void AddDrawing()
    {
        Add("size", state =>
        {
            (double width, double height) = Get(state).Size;
            state.PushNumber(width);
            state.PushNumber(height);
            return 2;
        });
        Add("begin", state =>
        {
            _drawn = Get(state).Now.Id;
            _shapes = [];
        });
        Add("finish", _ =>
        {
            if (_elements.TryGetValue(_drawn, out Element? canvas))
            {
                canvas.Now = canvas.Now with { Shapes = _shapes };
                _hasChanged = true;
            }

            _drawn = 0;
            _shapes = [];
        });
        Add("fill", state => Draw(new AppShape(AppShapeKind.Fill, 0, 0, 0, 0, Color(state, 1))));
        Add("rect", state => Draw(new AppShape(AppShapeKind.Rectangle, Number(state, 1), Number(state, 2), Number(state, 3), Number(state, 4), Color(state, 5))));
        Add("circle", state => Draw(new AppShape(AppShapeKind.Circle, Number(state, 1), Number(state, 2), Number(state, 3), 0, Color(state, 4))));
        Add("line", state => Draw(new AppShape(AppShapeKind.Line, Number(state, 1), Number(state, 2), Number(state, 3), Number(state, 4), Color(state, 5)) { Thickness = Math.Clamp(Number(state, 6), 0.5, 100) }));
        Add("text", state => Draw(new AppShape(AppShapeKind.Text, Number(state, 1), Number(state, 2), Math.Clamp(Number(state, 5), 6, 200), 0, Color(state, 4))
        {
            Text = state.GetText(3) is { Length: <= 1000 } text ? text : throw new LuaFailedException("the text is too long"),
        }));

        void Draw(AppShape shape)
        {
            if (_drawn == 0)
            {
                throw new LuaFailedException("this is only possible in the function 'draw' of a canvas");
            }

            if (_shapes.Count >= MaximumShapes)
            {
                throw new LuaFailedException("too much is drawn");
            }

            _shapes.Add(shape);
        }
    }

    private void AddWindow()
    {
        Add("show", state =>
        {
            _root = Get(state).Now.Id;
            _hasChanged = true;
        });
        Add("title", state => _host.SetTitle(state.GetText(1) is var title && title.Length > 100 ? title[..100] : title));
        Add("close", _ => _hasEnded = true);
        Add("focus", state =>
        {
            // With an arrow only, the number would be taken for the count of results.
            _wanted = Get(state).Now.Id;
        });
        Add("dark", state =>
        {
            state.PushBoolean(_host.IsDark);
            return 1;
        });
        Add("ask", state =>
        {
            PageQuestionKind kind = state.GetText(1) switch { "notice" => PageQuestionKind.Notice, "choice" => PageQuestionKind.Choice, _ => PageQuestionKind.Text };
            var question = new PageQuestion(kind, state.GetText(2), state.GetText(3));

            // The user may take as long as they want.
            _machine.Limits.End();
            string? answer = _host.Ask(question, _closing.Token);
            _machine.Limits.Begin(MillisecondsForEvent);
            state.PushText(answer);
            return 1;
        });
        Add("start", state =>
        {
            if (_timers.Count >= MaximumTimers)
            {
                throw new LuaFailedException("there are too many timers");
            }

            int interval = (int)Math.Clamp(Number(state, 1) * 1000, LeastInterval, int.MaxValue);
            lock (_lock)
            {
                _timers[++_lastTimer] = (Environment.TickCount64 + interval, state.ToBoolean(2) ? interval : 0);
            }

            state.PushInteger(_lastTimer);
            return 1;
        });
        Add("stop", state =>
        {
            lock (_lock)
            {
                _timers.Remove((int)state.L_CheckInteger(1));
            }
        });
    }

    private bool Contains(int id, int wanted, int level) =>
        level <= MaximumLevels && _elements.TryGetValue(id, out Element? element) && element.Children.Any(child => child == wanted || Contains(child, wanted, level + 1));

    private void Forget(int id, int level)
    {
        if (level <= MaximumLevels && _elements.Remove(id, out Element? element))
        {
            foreach (int child in element.Children)
            {
                Forget(child, level + 1);
            }

            if (id == _root)
            {
                _root = 0;
            }
        }
    }

    /// <summary>A part while the package works with it.</summary>
    private sealed class Element(AppElement now)
    {
        public AppElement Now { get; set; } = now;

        public List<int> Children { get; } = [];

        /// <summary>How large the canvas is on the screen.</summary>
        public (double Width, double Height) Size { get; set; }
    }
}
