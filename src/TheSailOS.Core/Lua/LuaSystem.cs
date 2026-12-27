using System.Globalization;
using System.Text;
using Cosmos.Executable.Lua;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Execution;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Lua;

/// <summary>
/// What scripts find of TheSailOS: <c>io</c>, <c>json</c> and <c>sail</c>. Everything goes through <see cref="LuaAccess"/>
/// first, and then through the same services as for users.
/// </summary>
/// <param name="runtime">The system.</param>
/// <param name="terminal">Where the script writes, and whom it asks.</param>
/// <param name="access">What it may reach.</param>
/// <param name="frame">The script or command line that has started it, so that scripts cannot start each other without end.</param>
public sealed class LuaSystem(SystemRuntime runtime, ShellTerminal terminal, LuaAccess access, ShellFrame? frame = null) : IDisposable
{
    private const int MaximumFile = 16 * 1024 * 1024;
    private const int MaximumFiles = 64;
    private const int MaximumAnswer = 8 * 1024 * 1024;
    private const int SleepPiece = 50;
    private const string FileType = "file";

    private readonly List<LuaFile> _files = [];

    internal SystemRuntime Runtime => runtime;

    internal LuaAccess Access => access;

    internal DateTimeOffset UtcNow => runtime.Clock.GetUtcNow();

    internal TimeSpan Zone => runtime.Clock.GetLocalNow().Offset;

    public void Dispose()
    {
        // Files that the script has forgotten to close are written all the same, as in every Lua.
        foreach (LuaFile file in _files.Where(static file => !file.IsClosed).ToArray())
        {
            try
            {
                file.Close();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                terminal.Error.WriteLine(exception.Message);
            }
        }
    }

    internal void Write(string text) => terminal.Output.Write(LuaText.Decode(text));

    internal string? GetVariable(string name) => name switch
    {
        "HOME" => access.Session.Account.HomeDirectory.Value,
        "USER" => access.Session.UserName,
        _ => access.Session.Variables.GetValueOrDefault(name),
    };

    internal (string Text, string Place)? ReadModule(string name)
    {
        SailPath path = access.ResolveModule(name);
        try
        {
            return (Encoding.UTF8.GetString(ReadFile(path)), path.Name);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    internal string ReadText(string path) => Encoding.UTF8.GetString(ReadFile(access.Resolve(path, isWriting: false)));

    internal void Delete(string path) => runtime.System.Files.Delete(access.Session.Identity, access.Resolve(path, isWriting: true));

    internal void Move(string from, string to) =>
        runtime.System.Files.Move(access.Session.Identity, access.Resolve(from, isWriting: true), access.Resolve(to, isWriting: true));

    /// <summary>Puts everything into a new Lua.</summary>
    internal void Open(LuaMachine machine)
    {
        AddFiles(machine);
        machine.AddLibrary(
            "json",
            ("decode", state =>
            {
                LuaJson.Decode(state, state.GetText(1));
                return 1;
            }),
            ("encode", state =>
            {
                state.L_CheckAny(1);
                state.PushText(LuaJson.Encode(state, 1, machine.ThrowIfStopped));
                return 1;
            }));
        machine.AddLibrary(
            "sail",
            ("run", state => RunCommand(state, machine)),
            ("fetch", state => Try(state, () => Fetch(state, machine))),
            ("list", state => Try(state, () => List(state))),
            ("info", state => Try(state, () => GetInfo(state))),
            ("mkdir", state => Try(state, () =>
            {
                runtime.System.Files.CreateDirectory(access.Session.Identity, access.Resolve(state.GetText(1), isWriting: true));
                state.PushBoolean(true);
                return 1;
            })),
            ("notify", state =>
            {
                access.RequireNotifications();
                runtime.Sessions.Notify(access.Session.UserName, OneLine(state.GetText(1)));
                return 0;
            }),
            ("beep", state =>
            {
                access.RequireSound();
                runtime.Sound.Beep((int)Math.Clamp(state.L_OptInteger(1, 880), 20, 20_000), (int)Math.Clamp(state.L_OptInteger(2, 200), 1, 2000));
                return 0;
            }),
            ("sleep", state =>
            {
                long end = Environment.TickCount64 + (long)Math.Clamp(state.L_CheckNumber(1) * 1000, 0, 86_400_000);
                while (Environment.TickCount64 < end)
                {
                    machine.ThrowIfStopped();
                    Thread.Sleep((int)Math.Clamp(end - Environment.TickCount64, 1, SleepPiece));
                }

                return 0;
            }));
        machine.State.GetGlobal("sail");
        machine.State.PushText(ProductInfo.Version);
        machine.State.SetField(-2, "version");
        machine.State.PushText(access.Session.UserName);
        machine.State.SetField(-2, "user");
        machine.State.PushText(access.OwnFiles?.Value);
        machine.State.SetField(-2, "data");
        machine.State.Pop(1);
    }

    private static string OneLine(string text) => string.Concat(text.Select(static letter => char.IsControl(letter) ? ' ' : letter).Take(300));

    /// <summary>Things that often go wrong give nothing and the reason, as everywhere in Lua, and end no script.</summary>
    private static int Try(ILuaState state, Func<int> action)
    {
        string message;
        try
        {
            return action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            message = exception.Message;
        }

        state.PushNil();
        state.PushText(message);
        return 2;
    }

    private byte[] ReadFile(SailPath path)
    {
        // The size is asked first, so that a film does not have to fit into the memory to be refused.
        FileEntry entry = runtime.System.Files.GetEntry(access.Session.Identity, path);
        return entry.Size <= MaximumFile
            ? runtime.System.Files.ReadAllBytes(access.Session.Identity, path)
            : throw new IOException($"{path} is too long for a script. The most are {MaximumFile / (1024 * 1024)} MiB.");
    }

    private int RunCommand(ILuaState state, LuaMachine machine)
    {
        string[] words = [.. Enumerable.Range(1, Math.Max(1, state.GetTop())).Select(state.GetText)];
        string line = access.GetCommandLine(words);
        machine.ThrowIfStopped();
        using var output = new OutputBuffer();
        var quiet = new ShellTerminal(output, output, new BackgroundPrompt()) { IsInteractive = false, IsInterrupted = terminal.IsInterrupted };
        int exitCode = runtime.Interpreter.Execute(line, quiet, access.Session.Fork(), CommandInterpreter.CreateFrame("lua", [], frame ?? new ShellFrame("lua", [], depth: 0)));
        state.PushText(output.ToString());
        state.PushInteger(exitCode);
        return 2;
    }

    private int List(ILuaState state)
    {
        IReadOnlyList<FileEntry> entries = runtime.System.Files.List(access.Session.Identity, access.Resolve(state.L_OptString(1, "."), isWriting: false));
        state.CreateTable(entries.Count, 0);
        for (int i = 0; i < entries.Count; i++)
        {
            PushEntry(state, entries[i]);
            state.RawSetI(-2, i + 1);
        }

        return 1;
    }

    private int GetInfo(ILuaState state)
    {
        PushEntry(state, runtime.System.Files.GetEntry(access.Session.Identity, access.Resolve(state.GetText(1), isWriting: false)));
        return 1;
    }

    private static void PushEntry(ILuaState state, FileEntry entry)
    {
        state.CreateTable(0, 3);
        state.PushText(entry.Name);
        state.SetField(-2, "name");
        state.PushInteger(entry.Size);
        state.SetField(-2, "size");
        state.PushBoolean(entry.IsDirectory);
        state.SetField(-2, "directory");
    }

    private int Fetch(ILuaState state, LuaMachine machine)
    {
        if (!WebAddress.TryParse(state.GetText(1), out Uri? address))
        {
            throw new IOException("This is no address of the web.");
        }

        bool mayBeLocal = access.RequireNetwork(address.IdnHost);
        bool hasOptions = state.Type(2) == LuaType.LUA_TTABLE;
        string? body = hasOptions ? state.GetFieldText(2, "body") : null;
        var query = new WebQuery(address)
        {
            Method = hasOptions ? CheckWord(state.GetFieldText(2, "method")?.ToUpperInvariant()) : null,
            Body = body is null ? null : Encoding.UTF8.GetBytes(body),
            BodyType = (hasOptions ? state.GetFieldText(2, "type") : null) ?? "application/x-www-form-urlencoded",
            Headers = hasOptions ? ReadHeaders(state) : [],
            MayBePacked = true,
            TakesErrors = true,
            RefusesLocal = !mayBeLocal,

            // Otherwise a server that is allowed could lead on to one that is not.
            StaysOnServer = true,
        };
        machine.ThrowIfStopped();
        using WebAnswer answer = WebLoader.Open(query);
        byte[] contents = answer.ReadAll(MaximumAnswer);
        state.CreateTable(0, 4);
        state.PushInteger(answer.Status);
        state.SetField(-2, "status");
        state.PushBytes(contents);
        state.SetField(-2, "body");
        state.PushText(answer.Address.AbsoluteUri);
        state.SetField(-2, "url");
        state.CreateTable(0, answer.Headers.Count);
        foreach ((string name, string value) in answer.Headers)
        {
#pragma warning disable CA1308 // The names of the web have small letters.
            state.PushText(name.ToLowerInvariant());
#pragma warning restore CA1308
            state.PushText(value);
            state.RawSet(-3);
        }

        state.SetField(-2, "headers");
        return 1;
    }

    private static List<KeyValuePair<string, string>> ReadHeaders(ILuaState state)
    {
        var headers = new List<KeyValuePair<string, string>>();
        state.GetField(2, "headers");
        if (state.Type(-1) == LuaType.LUA_TTABLE)
        {
            int table = state.GetTop();
            state.PushNil();
            while (state.Next(table))
            {
                if (state.Type(-2) == LuaType.LUA_TSTRING && state.Type(-1) == LuaType.LUA_TSTRING)
                {
                    headers.Add(KeyValuePair.Create(CheckWord(LuaText.Decode(state.ToString(-2)))!, LuaText.Decode(state.ToString(-1))));
                }

                state.Pop(1);
            }
        }

        state.Pop(1);
        return headers;
    }

    /// <summary>A name in a question to a server. A line break in it would begin another line.</summary>
    private static string? CheckWord(string? text) =>
        text is null || (text.Length is > 0 and < 100 && text.All(static letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_'))
            ? text
            : throw new LuaFailedException("This cannot be the name of a header or a method.");

    private void AddFiles(LuaMachine machine)
    {
        ILuaState state = machine.State;
        state.L_NewMetaTable(FileType);
        state.NewTable();
        Add("read", current => Read(current, GetFile(current), 2));
        Add("lines", current => ReadLines(current, machine, GetFile(current), 2, closes: false));
        Add("write", current => WriteAll(current, GetFile(current), 2));
        Add("seek", current => Try(current, () =>
        {
            current.PushInteger(GetFile(current).Seek(current.L_OptString(2, "cur"), current.L_OptInteger(3, 0)));
            return 1;
        }));
        Add("flush", current => Try(current, () =>
        {
            GetFile(current).Flush();
            current.PushValue(1);
            return 1;
        }));
        Add("close", Close);
        state.SetField(-2, "__index");
        Add("__close", current =>
        {
            GetFile(current).Close();
            return 0;
        });
        Add("__tostring", current =>
        {
            LuaFile file = GetFile(current);
            current.PushText(file.IsClosed ? "file (closed)" : $"file ({file.Path?.Value ?? "terminal"})");
            return 1;
        });
        state.PushBoolean(false);
        state.SetField(-2, "__metatable");
        state.Pop(1);

        var input = new LuaFile(ReadFromUser, null);
        var output = new LuaFile(null, Write);
        var error = new LuaFile(null, text => terminal.Error.Write(LuaText.Decode(text)));
        machine.AddLibrary(
            "io",
            ("open", current => Try(current, () =>
            {
                PushFile(current, OpenFile(current.GetText(1), current.L_OptString(2, "r")));
                return 1;
            })),
            ("lines", current => current.IsNoneOrNil(1)
                ? ReadLines(current, machine, input, 2, closes: false)
                : ReadLines(current, machine, OpenFile(current.GetText(1), "r"), 2, closes: true)),
            ("read", current => Read(current, input, 1)),
            ("write", current => WriteAll(current, output, 1)),
            ("close", Close),
            ("type", current =>
            {
                current.PushText(current.L_TestUData(1, FileType) is LuaFile file ? file.IsClosed ? "closed file" : "file" : null);
                return 1;
            }));
        state.GetGlobal("io");
        foreach ((string name, LuaFile file) in new[] { ("stdin", input), ("stdout", output), ("stderr", error) })
        {
            PushFile(state, file);
            state.SetField(-2, name);
        }

        state.Pop(1);

        void Add(string name, Func<ILuaState, int> function)
        {
            machine.Push(function);
            state.SetField(-2, name);
        }
    }

    private static LuaFile GetFile(ILuaState state) => (LuaFile)state.L_CheckUData(1, FileType);

    private static void PushFile(ILuaState state, LuaFile file)
    {
        state.NewUserData(file);
        state.L_SetMetaTable(FileType);
    }

    private static int Close(ILuaState state) => Try(state, () =>
    {
        GetFile(state).Close();
        state.PushBoolean(true);
        return 1;
    });

    private string? ReadFromUser()
    {
        string? line = terminal.Input is { } input ? input.ReadLine() : terminal.Prompt.ReadLine("");
        return line is null ? null : LuaText.Encode(line);
    }

    private LuaFile OpenFile(string name, string mode)
    {
        string kind = mode.TrimEnd('b');
        if (kind is not ("r" or "w" or "a" or "r+" or "w+" or "a+"))
        {
            throw new LuaFailedException($"invalid mode '{mode}'");
        }

        _files.RemoveAll(static file => file.IsClosed);
        if (_files.Count >= MaximumFiles)
        {
            throw new IOException("Too many files are open.");
        }

        bool isWriting = kind != "r";
        SailPath path = access.Resolve(name, isWriting);
        if (isWriting)
        {
            runtime.System.Files.RequireWritable(access.Session.Identity, path);
        }

        string contents = "";
        if (kind[0] != 'w')
        {
            try
            {
                contents = string.Concat(ReadFile(path).Select(static each => (char)each));
            }
            catch (FileNotFoundException) when (kind[0] == 'a')
            {
                // It is made when the script writes something.
            }
        }

        var file = new LuaFile(path, contents, canRead: kind is "r" || kind.EndsWith('+'), isAppending: kind[0] == 'a', isWriting ? bytes => runtime.System.Files.WriteAllBytes(access.Session.Identity, path, bytes) : null);
        if (kind[0] == 'w')
        {
            // The old contents are gone, even if nothing is written.
            file.MarkChanged();
        }

        _files.Add(file);
        return file;
    }

    private static int WriteAll(ILuaState state, LuaFile file, int first) => Try(state, () =>
    {
        for (int i = first; i <= state.GetTop(); i++)
        {
            file.Write(state.L_CheckString(i), MaximumFile);
        }

        PushFile(state, file);
        return 1;
    });

    private static int Read(ILuaState state, LuaFile file, int first)
    {
        int count = state.GetTop() - first + 1;
        if (count <= 0)
        {
            state.PushString("l");
            count = 1;
        }

        for (int i = 0; i < count; i++)
        {
            if (!ReadOne(state, file, first + i))
            {
                return i + 1;
            }
        }

        return count;
    }

    /// <returns>Whether there was something.</returns>
    private static bool ReadOne(ILuaState state, LuaFile file, int format)
    {
        string? result;
        if (state.Type(format) == LuaType.LUA_TNUMBER)
        {
            result = file.Read((int)Math.Clamp(state.L_CheckInteger(format), 0, MaximumFile));
        }
        else
        {
            switch (state.L_CheckString(format).TrimStart('*'))
            {
                case ['l', ..]:
                    result = file.ReadLine(keepsBreak: false);
                    break;
                case ['L', ..]:
                    result = file.ReadLine(keepsBreak: true);
                    break;
                case ['a', ..]:
                    result = file.ReadAll();
                    break;
                case ['n', ..]:
                    // Pushes the number itself if it is one.
                    if (state.StringToNumber(file.ReadNumber()) > 0)
                    {
                        return true;
                    }

                    result = null;
                    break;
                default:
                    throw new LuaFailedException("invalid format");
            }
        }

        if (result is null)
        {
            state.PushNil();
            return false;
        }

        state.PushString(result);
        return true;
    }

    private static int ReadLines(ILuaState state, LuaMachine machine, LuaFile file, int first, bool closes)
    {
        string? format = state.GetTextOrNull(first);
        machine.Push(current =>
        {
            current.SetTop(0);
            current.PushText(format ?? "l");
            if (!ReadOne(current, file, 1) && closes)
            {
                file.Close();
            }

            return 1;
        });
        return 1;
    }
}
