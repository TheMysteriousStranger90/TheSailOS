using System.Buffers;
using System.Globalization;
using System.Text;
using Cosmos.Executable.Lua;

namespace TheSailOS.Core.Lua;

/// <summary>
/// One Lua with everything taken away that could stop the system: whatever a script does, <see cref="LuaLimits"/> can end
/// it. What it may do outside of itself comes from <see cref="LuaSystem"/>.
/// </summary>
public sealed class LuaMachine : IDisposable
{
    /// <summary>What a script may compile while it runs. The compiler cannot be ended.</summary>
    private const int LongestText = 256 * 1024;

    /// <summary>What a function may make at once, in letters.</summary>
    private const int LongestResult = 32 * 1024 * 1024;
    private const int InstructionsForCheck = 1000;
    private const string HookSetter = "sail.sethook";

    private static readonly Lazy<string> s_prelude = new(static () =>
    {
        using Stream stream = typeof(LuaMachine).Assembly.GetManifestResourceStream("Prelude.lua")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    /// <summary>A pattern without these is only a text.</summary>
    private static readonly SearchValues<char> s_special = SearchValues.Create("^$*+?.([%-");

    private readonly LuaInterpreter _interpreter = new();
    private readonly LuaLimits _limits;
    private readonly LuaSystem _system;
    private readonly CSharpFunctionDelegate _watch;
    private int? _exitCode;

    public LuaMachine(LuaLimits limits, LuaSystem system)
    {
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(system);

        _limits = limits;
        _system = system;
        _watch = Watch;
        State = _interpreter.State;

        State.GetGlobal("debug");
        State.GetField(-1, "sethook");
        State.SetField(LuaDef.LUA_REGISTRYINDEX, HookSetter);
        State.Pop(1);

        // The files of the engine know no permissions.
        State.PushNil();
        State.SetGlobal("io");
        Check(State.L_LoadBufferX(LuaText.Encode(s_prelude.Value), "=prelude", "t"));
        PushNatives();
        Check(State.PCall(1, 0, 0));
        system.Open(this);
        SetHook(State, InstructionsForCheck);
    }

    public LuaLimits Limits => _limits;

    internal ILuaState State { get; }

    /// <summary>What <c>os.exit</c> has said, or <see langword="null"/> if the script has reached its end.</summary>
    public int? ExitCode => _exitCode;

    /// <summary>Runs a script.</summary>
    /// <param name="text">The script.</param>
    /// <param name="name">What errors call it.</param>
    /// <param name="arguments">What it finds in <c>...</c> and <c>arg</c>.</param>
    /// <exception cref="LuaFailedException">It has an error.</exception>
    /// <exception cref="LuaStoppedException">It was ended.</exception>
    public void Run(string text, string name, IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(arguments);

        // The first line may name a program, as in Unix.
        text = text.StartsWith("#!", StringComparison.Ordinal) ? "--" + text : text;
        Check(State.L_LoadBufferX(LuaText.Encode(text), LuaText.Encode("@" + name), "t"));
        State.CreateTable(arguments.Count, 1);
        State.PushText(name);
        State.RawSetI(-2, 0);
        for (int i = 0; i < arguments.Count; i++)
        {
            State.PushText(arguments[i]);
            State.RawSetI(-2, i + 1);
        }

        State.SetGlobal("arg");
        foreach (string argument in arguments)
        {
            State.PushText(argument);
        }

        Call(arguments.Count, 0);
    }

    /// <summary>Runs one line that somebody has typed.</summary>
    /// <returns>What it gives, or <see langword="null"/> if more has to be typed first.</returns>
    public IReadOnlyList<string>? RunLine(string text)
    {
        string encoded = LuaText.Encode(text);
        if (State.L_LoadBufferX("return " + encoded, "=line", "t") != ThreadStatus.LUA_OK)
        {
            State.Pop(1);
            if (State.L_LoadBufferX(encoded, "=line", "t") != ThreadStatus.LUA_OK)
            {
                string message = TakeError();
                return message.EndsWith("<eof>", StringComparison.Ordinal) ? null : throw new LuaFailedException(message);
            }
        }

        int before = State.GetTop() - 1;
        Call(0, LuaDef.LUA_MULTRET);
        var result = new List<string>();
        for (int i = before + 1; i <= State.GetTop(); i++)
        {
            result.Add(LuaText.Decode(State.L_ToString(i)));
            State.Pop(1);
        }

        State.SetTop(before);
        return result;
    }

    public void Dispose()
    {
        _system.Dispose();
        _interpreter.Dispose();
    }

    /// <summary>Calls the function on the stack below its arguments.</summary>
    /// <exception cref="LuaFailedException">It has an error.</exception>
    /// <exception cref="LuaStoppedException">It was ended.</exception>
    internal void Call(int arguments, int results)
    {
        ThreadStatus status = State.PCall(arguments, results, 0);
        if (_limits.Reason is { } reason)
        {
            throw new LuaStoppedException(reason);
        }

        if (_exitCode is not null)
        {
            State.SetTop(0);
            return;
        }

        Check(status);
    }

    /// <summary>Makes a function for scripts. What goes wrong in it is an error of the script, which it may catch.</summary>
    internal void Push(Func<ILuaState, int> function) => State.PushCSharpFunction(state =>
    {
        string message;
        try
        {
            return function(state);
        }
        catch (Exception exception) when (exception is LuaFailedException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException
            or InvalidDataException or NotSupportedException or FormatException or OutOfMemoryException or OverflowException)
        {
            message = exception.Message;
        }

        state.L_Where(1);
        state.PushText(message);
        state.Concat(2);
        return state.Error();
    });

    /// <summary>Gives scripts a table with functions.</summary>
    internal void AddLibrary(string name, params ReadOnlySpan<(string Name, Func<ILuaState, int> Function)> functions)
    {
        State.NewTable();
        foreach ((string function, Func<ILuaState, int> body) in functions)
        {
            Push(body);
            State.SetField(-2, function);
        }

        State.SetGlobal(name);
    }

    /// <summary>For long work in functions of the system.</summary>
    /// <exception cref="LuaStoppedException">The script has to end.</exception>
    internal void ThrowIfStopped()
    {
        if (_limits.Check())
        {
            throw new LuaStoppedException(_limits.Reason!);
        }
    }

    private static StringBuilder Append(StringBuilder text, string part) =>
        text.Length + part.Length > LongestResult ? throw new LuaFailedException("resulting string too large") : text.Append(part);

    private void Check(ThreadStatus status)
    {
        if (status != ThreadStatus.LUA_OK)
        {
            throw new LuaFailedException(TakeError());
        }
    }

    private string TakeError()
    {
        string message = LuaText.Decode(State.L_ToString(-1));
        State.Pop(2);
        return message;
    }

    /// <summary>The engine calls it again and again while a script runs.</summary>
    private int Watch(ILuaState state)
    {
        if (_exitCode is null && !_limits.Check())
        {
            return 0;
        }

        // It cannot be caught (see Prelude.lua).
        throw new LuaExitException(1);
    }

    private void SetHook(ILuaState state, int instructions)
    {
        state.GetField(LuaDef.LUA_REGISTRYINDEX, HookSetter);
        state.PushCSharpFunction(_watch);
        state.PushString("");
        state.PushInteger(instructions);
        state.Call(3, 0);
    }

    private void PushNatives()
    {
        State.NewTable();
        State.PushInteger(LongestText);
        State.SetField(-2, "longest");
        Add("watch", state =>
        {
            state.GetField(LuaDef.LUA_REGISTRYINDEX, HookSetter);
            state.PushValue(1);
            state.PushCSharpFunction(_watch);
            state.PushString("");
            state.PushInteger(InstructionsForCheck);
            state.Call(4, 0);
            return 0;
        });
        Add("stopping", state =>
        {
            // Asks anew: where calls are nested as deeply as possible, the watchman finds no place himself and is only one more error.
            state.PushBoolean(_exitCode is not null || _limits.Check());
            return 1;
        });
        Add("find", state => Find(state, isFind: true));
        Add("match", state => Find(state, isFind: false));
        Add("gmatch", FindAll);
        Add("gsub", Replace);
        Add("rep", Repeat);
        Add("concat", Concat);
        Add("used", static state =>
        {
            state.PushNumber(GC.GetTotalMemory(false) / 1024.0);
            return 1;
        });
        Add("time", GetTime);
        Add("zone", state =>
        {
            state.PushInteger((long)_system.Zone.TotalSeconds);
            return 1;
        });
        Add("exit", state =>
        {
            _exitCode = state.IsNoneOrNil(1) || (state.Type(1) == LuaType.LUA_TBOOLEAN && state.ToBoolean(1)) ? 0
                : state.Type(1) == LuaType.LUA_TBOOLEAN ? 1
                : (int)Math.Clamp(state.L_CheckInteger(1), 0, 255);
            throw new LuaExitException(1);
        });
        Add("print", state =>
        {
            _system.Write(state.L_CheckString(1));
            return 0;
        });
        Add("getenv", state =>
        {
            state.PushText(_system.GetVariable(state.GetText(1)));
            return 1;
        });
        Add("read_module", state =>
        {
            if (_system.ReadModule(state.GetText(1)) is not { } module)
            {
                return 0;
            }

            state.PushText(module.Text);
            state.PushText(module.Place);
            return 2;
        });
        Add("read_file", state =>
        {
            state.PushText(_system.ReadText(state.GetText(1)));
            return 1;
        });
        Add("remove", state =>
        {
            _system.Delete(state.GetText(1));
            state.PushBoolean(true);
            return 1;
        });
        Add("rename", state =>
        {
            _system.Move(state.GetText(1), state.GetText(2));
            state.PushBoolean(true);
            return 1;
        });

        void Add(string name, Func<ILuaState, int> function)
        {
            Push(function);
            State.SetField(-2, name);
        }
    }

    private int GetTime(ILuaState state)
    {
        if (state.IsNoneOrNil(1))
        {
            state.PushInteger(_system.UtcNow.ToUnixTimeSeconds());
            return 1;
        }

        state.L_CheckType(1, LuaType.LUA_TTABLE);
        try
        {
            // Too many days or minutes go over into the next month or hour.
            DateTime time = new DateTime(Read("year", null), 1, 1, 0, 0, 0, DateTimeKind.Utc)
                .AddMonths(Read("month", null) - 1).AddDays(Read("day", null) - 1).AddHours(Read("hour", 12)).AddMinutes(Read("min", 0)).AddSeconds(Read("sec", 0));
            state.PushInteger(new DateTimeOffset(time).ToUnixTimeSeconds() - (long)_system.Zone.TotalSeconds);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new LuaFailedException("time result cannot be represented", exception);
        }

        return 1;

        int Read(string name, int? usual) => state.GetFieldText(1, name) is { } text
            ? int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : throw new LuaFailedException($"field '{name}' is not an integer")
            : usual ?? throw new LuaFailedException($"field '{name}' missing in date table");
    }

    private static int Repeat(ILuaState state)
    {
        string text = state.L_CheckString(1);
        long count = Math.Max(0, state.L_CheckInteger(2));
        string separator = state.L_OptString(3, "");
        if (count == 0 || (text.Length == 0 && separator.Length == 0))
        {
            state.PushString("");
            return 1;
        }

        if (count > LongestResult || ((text.Length + (long)separator.Length) * count) > LongestResult)
        {
            throw new LuaFailedException("resulting string too large");
        }

        var result = new StringBuilder((int)((text.Length + separator.Length) * count));
        for (long i = 0; i < count; i++)
        {
            result.Append(text).Append(i + 1 < count ? separator : "");
        }

        state.PushString(result.ToString());
        return 1;
    }

    private int Concat(ILuaState state)
    {
        string separator = state.L_CheckString(2);
        long first = state.L_CheckInteger(3);
        long last = state.L_CheckInteger(4);
        var result = new StringBuilder();
        for (long i = first; i <= last; i++)
        {
            state.RawGetI(1, i);
            if (state.Type(-1) is not (LuaType.LUA_TSTRING or LuaType.LUA_TNUMBER))
            {
                throw new LuaFailedException($"invalid value (at index {i}) in table for 'concat'");
            }

            Append(result, state.ToString(-1));
            state.Pop(1);
            if (i < last)
            {
                Append(result, separator);
            }

            if ((i & 4095) == 0)
            {
                ThrowIfStopped();
            }
        }

        state.PushString(result.ToString());
        return 1;
    }

    private int Find(ILuaState state, bool isFind)
    {
        string text = state.L_CheckString(1);
        string pattern = state.L_CheckString(2);
        long start = state.L_OptInteger(3, 1);
        start = start > 0 ? start - 1 : start < 0 ? Math.Max(0, text.Length + start) : 0;
        if (start > text.Length)
        {
            state.PushNil();
            return 1;
        }

        if (isFind && (state.ToBoolean(4) || pattern.AsSpan().IndexOfAny(s_special) < 0))
        {
            int found = text.IndexOf(pattern, (int)start, StringComparison.Ordinal);
            if (found < 0)
            {
                state.PushNil();
                return 1;
            }

            state.PushInteger(found + 1);
            state.PushInteger(found + pattern.Length);
            return 2;
        }

        var search = new LuaPattern(text, pattern, ThrowIfStopped);
        bool isAtStart = pattern.StartsWith('^');
        for (int at = (int)start; at <= text.Length; at++)
        {
            int end = search.Match(at, isAtStart ? 1 : 0);
            if (end >= 0)
            {
                if (!isFind)
                {
                    return PushCaptures(state, search, at, end, isWhole: true);
                }

                state.PushInteger(at + 1);
                state.PushInteger(end);
                return 2 + PushCaptures(state, search, at, end, isWhole: false);
            }

            if (isAtStart)
            {
                break;
            }
        }

        state.PushNil();
        return 1;
    }

    /// <param name="state">Gets them.</param>
    /// <param name="search">Has them.</param>
    /// <param name="start">Where the match begins.</param>
    /// <param name="end">Where it ends.</param>
    /// <param name="isWhole">Whether the whole match counts if there are none.</param>
    private static int PushCaptures(ILuaState state, LuaPattern search, int start, int end, bool isWhole)
    {
        int count = search.Count == 0 && isWhole ? 1 : search.Count;
        state.L_CheckStack(count, "too many captures");
        for (int i = 0; i < count; i++)
        {
            PushCapture(state, search, i, start, end);
        }

        return count;
    }

    private static void PushCapture(ILuaState state, LuaPattern search, int index, int start, int end)
    {
        (string? text, int place) = search.Get(index, start, end);
        if (text is null)
        {
            state.PushInteger(place);
        }
        else
        {
            state.PushString(text);
        }
    }

    private int FindAll(ILuaState state)
    {
        string text = state.L_CheckString(1);
        string pattern = state.L_CheckString(2);
        long first = state.L_OptInteger(3, 1);
        int at = (int)Math.Clamp(first > 0 ? first - 1 : first < 0 ? text.Length + first : 0, 0, text.Length + 1L);
        int last = -1;
        var search = new LuaPattern(text, pattern, ThrowIfStopped);
        Push(next =>
        {
            for (; at <= text.Length; at++)
            {
                int end = search.Match(at, 0);
                if (end >= 0 && end != last)
                {
                    int start = at;
                    at = last = end;
                    return PushCaptures(next, search, start, end, isWhole: true);
                }
            }

            return 0;
        });
        return 1;
    }

    private int Replace(ILuaState state)
    {
        string text = state.L_CheckString(1);
        string pattern = state.L_CheckString(2);
        LuaType kind = state.Type(3);
        if (kind is not (LuaType.LUA_TNUMBER or LuaType.LUA_TSTRING or LuaType.LUA_TTABLE or LuaType.LUA_TFUNCTION))
        {
            return state.L_ArgError(3, "string/function/table expected");
        }

        string replacement = kind is LuaType.LUA_TNUMBER or LuaType.LUA_TSTRING ? state.ToString(3) : "";
        long most = state.L_OptInteger(4, text.Length + 1L);
        bool isAtStart = pattern.StartsWith('^');
        var search = new LuaPattern(text, pattern, ThrowIfStopped);
        var result = new StringBuilder();
        int at = 0;
        int last = -1;
        long count = 0;
        while (count < most)
        {
            int end = search.Match(at, isAtStart ? 1 : 0);
            if (end >= 0 && end != last)
            {
                count++;
                AddReplacement(end);
                at = last = end;
            }
            else if (at < text.Length)
            {
                result.Append(text[at++]);
            }
            else
            {
                break;
            }

            if (result.Length > LongestResult)
            {
                throw new LuaFailedException("resulting string too large");
            }

            if (isAtStart)
            {
                break;
            }
        }

        if (at < text.Length)
        {
            result.Append(text, at, text.Length - at);
        }

        state.PushString(result.ToString());
        state.PushInteger(count);
        return 2;

        void AddReplacement(int end)
        {
            switch (kind)
            {
                case LuaType.LUA_TTABLE:
                    PushCapture(state, search, 0, at, end);
                    state.GetTable(3);
                    break;
                case LuaType.LUA_TFUNCTION:
                    state.PushValue(3);
                    state.Call(PushCaptures(state, search, at, end, isWhole: true), 1);
                    break;
                default:
                    search.Expand(replacement, at, end, result);
                    return;
            }

            if (!state.ToBoolean(-1))
            {
                result.Append(text, at, end - at);
            }
            else if (state.IsString(-1))
            {
                result.Append(state.ToString(-1));
            }
            else
            {
                throw new LuaFailedException($"invalid replacement value (a {state.TypeName(state.Type(-1))})");
            }

            state.Pop(1);
        }
    }
}
