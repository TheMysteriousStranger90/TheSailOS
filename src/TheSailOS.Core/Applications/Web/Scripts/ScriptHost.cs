using System.Text;
using Jint;
using Jint.Native;
using Jint.Native.Error;
using Jint.Native.Object;
using Jint.Runtime;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// The engine of one page. Every way into it has limits: time, memory, the depth of calls. A script that breaks one is
/// ended, and after some of them the page goes on without scripts.
/// </summary>
internal sealed class ScriptHost : IDisposable
{
    private const int MaximumFailures = 3;
    private const int MaximumMessages = 100;
    private const int MaximumMessageLength = 500;
    private const int MaximumTimers = 1000;
    private const int LeastInterval = 10;

    /// <summary>Reading it takes longer than running it, and it is the same for all pages.</summary>
    private static readonly Lazy<Prepared<Acornima.Ast.Script>> s_library = new(static () =>
    {
        using Stream stream = typeof(ScriptHost).Assembly.GetManifestResourceStream("Page.js")!;
        using var reader = new StreamReader(stream);
        return ScriptText.Read(reader.ReadToEnd(), "Page.js");
    });

    private readonly PageRuntime _runtime;
    private readonly Engine _engine;
    private readonly ScriptModules _modules;
    private readonly JsValue _fire;
    private readonly JsValue _runTimer;
    private readonly HashSet<string> _listened = [];
    private readonly List<ScriptTimer> _timers = [];
    private readonly Queue<string> _messages = [];
    private int _failures;
    private int _depth;
    private int _lastTimer;
    private bool _isStopped;

    public ScriptHost(PageRuntime runtime)
    {
        _runtime = runtime;
        Limits = new ScriptLimits(() => runtime.Host.FreeMemory, runtime.Closing);
        _modules = new ScriptModules(runtime, Limits);
        _engine = new Engine(options =>
        {
            // A script can catch this one, as in every browser. It comes when the stack is nearly used up.
            options.Constraint(Limits);
            options.MaxArraySize(2_000_000);
            options.RegexTimeoutInterval(TimeSpan.FromSeconds(1));

            // No text becomes a script behind the back of ScriptText. Page.js has its own eval and Function, which ask it.
            options.DisableStringCompilation();
            options.Constraints.StackOverflowGuard = true;
            options.LocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("page", runtime.Services.Zone, "page", "page"));
            options.EnableModules(_modules);
            options.UseHostFactory(_ => new ScriptWorld(_modules));
        });

        RangeError = (ErrorConstructor)_engine.Evaluate("RangeError");
        SyntaxError = (ErrorConstructor)_engine.Evaluate("SyntaxError");
        NoteAttributes(runtime.Page.Root);
        JsValue library = _engine.Evaluate(s_library.Value);
        var bridge = new ScriptBridge(runtime, this, _engine);
        ObjectInstance entries = _engine.Call(library, bridge.Functions, _engine.Evaluate("globalThis")).AsObject();
        _fire = entries.Get("fire");
        _runTimer = entries.Get("runTimer");
    }

    public ErrorConstructor RangeError { get; }

    public ErrorConstructor SyntaxError { get; }

    public ScriptLimits Limits { get; }

    /// <summary>Whether nothing will run any more, and everything the scripts have can be let go.</summary>
    public bool IsOver => _isStopped;

    /// <summary>The script that runs now, while the page is loading.</summary>
    public HtmlNode? Current { get; private set; }

    public IReadOnlyList<string> Messages
    {
        get
        {
            lock (_messages)
            {
                return [.. _messages];
            }
        }
    }

    public void Dispose() => _engine.Dispose();

    public static string Quote(string text)
    {
        var result = new StringBuilder("\"");
        foreach (char character in text)
        {
            if (character is '"' or '\\' or < ' ' or '\u2028' or '\u2029')
            {
                result.Append("\\u").Append(((int)character).ToString("x4", global::System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                result.Append(character);
            }
        }

        return result.Append('"').ToString();
    }

    public bool Listens(string type)
    {
        lock (_listened)
        {
            return _listened.Contains(type);
        }
    }

    public void NoteListener(string type)
    {
        lock (_listened)
        {
            _listened.Add(type);
        }
    }

    /// <summary>Attributes such as <c>onclick</c> listen too.</summary>
    public void NoteAttributes(HtmlNode root)
    {
        foreach (string name in root.Descendants.Prepend(root).SelectMany(static node => node.AttributeNames).Where(static name => name.StartsWith("on", StringComparison.Ordinal)))
        {
            NoteListener(name[2..]);
        }
    }

    public void NoteMessage(string kind, string text)
    {
        lock (_messages)
        {
            _messages.Enqueue($"{kind}: {(text.Length > MaximumMessageLength ? text[..MaximumMessageLength] : text)}");
            if (_messages.Count > MaximumMessages)
            {
                _messages.Dequeue();
            }
        }
    }

    /// <summary>One piece of work with everything the scripts do in it. It never throws.</summary>
    public void Do(Action work, int milliseconds)
    {
        Limits.Begin(milliseconds);
        Guard(work);

        // What waits for a promise belongs to it.
        Guard(_engine.Advanced.ProcessTasks);
    }

    public void Run(string text, string source, HtmlNode? script)
    {
        if (_isStopped)
        {
            return;
        }

        HtmlNode? before = Current;
        Current = script;
        try
        {
            // An error in one script does not keep the next one from running, and not the one that has put it into the page.
            Guard(() => _engine.Execute(ScriptText.Read(text, source)));
        }
        finally
        {
            Current = before;
        }
    }

    public void RunModule(string text, string source)
    {
        if (!_isStopped)
        {
            Guard(() => _engine.Modules.Import(_modules.Add(text, source)));
        }
    }

    /// <summary>Makes a function of the text of an attribute.</summary>
    /// <param name="text">Such as <c>count(); return false</c>.</param>
    /// <param name="argument">The name of what it gets, or empty.</param>
    public JsValue Compile(string text, string argument)
    {
        return Evaluate($"(function ({argument}) {{{text}\n}})");
    }

    /// <summary>Runs a text a script has made, for <c>eval</c>. It is checked like any other script.</summary>
    public JsValue Evaluate(string text)
    {
        Limits.CheckTime();
        try
        {
            return _engine.Evaluate(ScriptText.Read(text, _runtime.Page.Address.AbsoluteUri));
        }
        catch (ScriptPreparationException exception)
        {
            // The script that has made the text may want to know.
            throw new JavaScriptException(SyntaxError, exception.Message);
        }
    }

    /// <returns>Whether the page allows what usually happens then.</returns>
    public bool Fire(HtmlNode? node, string type, bool bubbles, bool isCancelable, string? details, HtmlNode? submitter)
    {
        if (_isStopped || !Listens(type))
        {
            return true;
        }

        bool isAllowed = true;
        Guard(() => isAllowed = _engine.Call(
            _fire,
            node is null ? JsValue.Null : Wrap(node),
            new JsString(type),
            bubbles ? JsBoolean.True : JsBoolean.False,
            isCancelable ? JsBoolean.True : JsBoolean.False,
            details is null ? JsValue.Null : new JsString(details),
            submitter is null ? JsValue.Null : Wrap(submitter)).AsBoolean());
        return isAllowed;
    }

    public ScriptNode Wrap(HtmlNode node)
    {
        var handle = node.Handle as ScriptNode ?? new ScriptNode(_engine, node);
        node.Handle = handle;
        return handle;
    }

    public void Call(JsValue function, params JsValue[] arguments) => Guard(() => _engine.Call(function, arguments));

    public int StartTimer(JsValue action, double delay, bool isAgain)
    {
        if (_timers.Count >= MaximumTimers)
        {
            throw new JavaScriptException(RangeError, "There are too many timers.");
        }

        int interval = double.IsFinite(delay) ? (int)Math.Clamp(delay, LeastInterval, int.MaxValue) : LeastInterval;
        _timers.Add(new ScriptTimer(++_lastTimer, action, Environment.TickCount64 + interval, isAgain ? interval : 0));
        return _lastTimer;
    }

    public void StopTimer(int id) => _timers.RemoveAll(timer => timer.Id == id);

    /// <summary>When something has to be done, or <see langword="null"/>.</summary>
    public long? GetNextTimer() => _isStopped || _timers.Count == 0 ? null : _timers.Min(static timer => timer.Due);

    public void RunTimer()
    {
        long now = Environment.TickCount64;
        if (_timers.Where(timer => timer.Due <= now).MinBy(static timer => timer.Due) is not { } next)
        {
            return;
        }

        if (next.Interval == 0)
        {
            _timers.Remove(next);
        }

        Call(_runTimer, next.Action);

        // Counted from the end, so that a slow one leaves time for the others.
        next.Due = Environment.TickCount64 + next.Interval;
    }

    private void Guard(Action work)
    {
        if (_isStopped)
        {
            return;
        }

        // Kept here, because a filter is asked before the calls further in have ended.
        int depth = ++_depth;
        try
        {
            work();
        }
        catch (JavaScriptException exception)
        {
            NoteMessage("error", Describe(exception));
        }
        catch (ScriptPreparationException exception)
        {
            NoteMessage("error", exception.Message);
        }
#pragma warning disable CA1031 // The engine has many ways to say that something is too much. None of them may reach the system.
        catch (Exception exception) when (depth == 1)
#pragma warning restore CA1031
        {
            // Not in between: a script may have clicked on something whose script was too much, and then both end.
            NoteMessage("error", $"{exception.GetType().Name} {exception.Message}");
            _engine.Advanced.ResetCallStack();
            if (++_failures >= MaximumFailures || Limits.HasTakenAll() || exception is OutOfMemoryException || _runtime.Closing.IsCancellationRequested)
            {
                _isStopped = true;
                _timers.Clear();
            }
        }
        finally
        {
            _depth--;
        }
    }

    private static string Describe(JavaScriptException exception)
    {
        try
        {
            return $"{exception.Message} {exception.JavaScriptStackTrace}".Trim();
        }
#pragma warning disable CA1031 // The words of an error may come from a script, which may fail again.
        catch (Exception)
#pragma warning restore CA1031
        {
            return "An error without words";
        }
    }
}
