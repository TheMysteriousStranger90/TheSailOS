using TheSailOS.Core.Lua;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Lua;

public sealed class LuaTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Theory]
    [InlineData("print(1 + 2, 'a' .. 'b', nil, true)", "3\tab\tnil\ttrue")]
    [InlineData("print(#'é', utf8.len('é'), ('море'):upper() ~= nil)", "2\t1\ttrue")]
    [InlineData("print(('hello world'):find('o w'), ('hello'):find('l+'), ('a.b'):find('.', 1, true))", "5\t3\t2\t2")]
    [InlineData("print(('key = value'):match('^(%w+)%s*=%s*(%w+)$'))", "key\tvalue")]
    [InlineData("print(('  trim  '):match('^%s*(.-)%s*$') .. '|')", "trim|")]
    [InlineData("print(('hello world'):gsub('o', '0'), ('abc'):gsub('%w', '%0%0'), ('abc'):gsub('', '-'))", "hell0 w0rld\taabbcc\t-a-b-c-\t4")]
    [InlineData("print(('$name is $age'):gsub('%$(%w+)', { name = 'Anna', age = 7 }))", "Anna is 7\t2")]
    [InlineData("print((('a,b,,c'):gsub(',', function(x) return nil end)))", "a,b,,c")]
    [InlineData("local t = {} for k, v in ('a=1, b=2'):gmatch('(%w+)=(%w+)') do t[#t + 1] = k .. v end print(table.concat(t, ';'))", "a1;b2")]
    [InlineData("print(('f(a(b)c)d'):match('%b()'), ('THE (quick) fox'):find('%((%a+)%)'), ('x'):match('()x()'))", "(a(b)c)\t5\t1\t2")]
    [InlineData("print(('THE END'):gsub('%f[%a]%a+', string.lower))", "the end\t2")]
    [InlineData("print(('aa'):match('(a)%1'), ('ab'):match('(a)%1'), ('x-y'):match('[^%-]+'), ('a]b'):match('[]]'))", "a\tnil\tx\t]")]
    [InlineData("print(pcall(string.find, 'a', '[a'))", "false\tmalformed pattern (missing ']')")]
    [InlineData("print(('ab'):rep(3, '-'), ('x'):rep(0) == '', ('x'):rep(-1) == '')", "ab-ab-ab\ttrue\ttrue")]
    [InlineData("print(pcall(string.rep, 'x', 1 << 40))", "false\tresulting string too large")]
    [InlineData("local t = {3, 1, 2} table.sort(t) table.insert(t, 4) table.insert(t, 1, 0) print(table.remove(t), table.concat(t, ' '), table.unpack({1, 2}))", "4\t0 1 2 3\t1\t2")]
    [InlineData("print(table.concat(table.move({1, 2, 3}, 1, 3, 2), ','), table.remove({}), #table.pack(1, nil, 3))", "1,1,2,3\tnil\t3")]
    [InlineData("local p = setmetatable({}, {__index = function(_, i) return i <= 3 and i * 2 or nil end, __len = function() return 3 end}) print(table.concat(p, ','), table.unpack(p))", "2,4,6\t2\t4\t6")]
    [InlineData("local c = coroutine.wrap(function(a) local b = coroutine.yield(a + 1) return b * 2 end) print(c(1), c(5))", "2\t10")]
    [InlineData("print(pcall(coroutine.wrap(function() error('no') end)))", "false\tcode:1: no")]
    [InlineData("print(select(2, pcall(error, {code = 5})).code, pcall(error, nil))", "5\tfalse\t<no error object>")]
    [InlineData("print(load('return 1 + 1')(), load(function() return nil end) ~= nil, load('x ='))", "2\ttrue\tnil\t[string \"x =\"]:1: unexpected symbol near <eof>")]
    [InlineData("local e = {} load('a = 1', 'n', 't', e)() print(e.a, a)", "1\tnil")]
    [InlineData("print(os.time({year = 2026, month = 1, day = 1, hour = 0}), os.date('%Y-%m-%d %H:%M', 0), os.date('!%H', 0))", "1767225600\t1970-01-01 00:00\t00")]
    [InlineData("print(json.encode({1, 'a\"\\n', true, {x = 1.5}}), json.decode('{\"a\": [1, null, \"ü\"]}').a[3])", "[1,\"a\\\"\\n\",true,{\"x\":1.5}]\tü")]
    [InlineData("print(debug.getinfo, io.popen, string.dump, os.execute, loadfile, package.loadlib, debug.sethook)", "nil\tnil\tnil\tnil\tnil\tnil\tnil")]
    [InlineData("print(pcall(setmetatable, {}, {__gc = print}))", "false\t'__gc' is not supported here, use '__close'")]
    [InlineData("print(sail.user, os.getenv('HOME'), sail.version ~= nil)", "anna\t/Home/anna\ttrue")]
    public void Script_UsesTheLanguage_AsInEveryLua(string code, string expected)
    {
        int exitCode = Run(code);

        Assert.Equal("", _shell.Error);
        Assert.Equal((ExitCode.Success, expected), (exitCode, _shell.Output.TrimEnd('\n')));
    }

    [Fact]
    public void Files_AreReadAndWritten()
    {
        Assert.Equal(0, Run("""
            local f <close> = assert(io.open('list.txt', 'w'))
            f:write('one\n', 2, '\nthree'):write('\n4.5 rest')
            f:close()
            for line in io.lines('list.txt') do io.write('[', line, ']') end
            local g = io.open('list.txt', 'a+') g:write('!') g:seek('set', 0)
            print(g:read('l', 'n', 'L', 'l', 'n', 'a')) g:close()
            print(io.open('missing.txt'), io.type(g), io.type(5))
            print(os.rename('list.txt', 'new.txt'), pcall(os.remove, 'nothing'))
            sail.mkdir('sub') print(#sail.list('.'), sail.info('new.txt').size, sail.info('sub').directory, sail.info('no'))
            local h = io.open('open.txt', 'w') h:write('never closed')
            """));

        Assert.Equal("[one][2][three][4.5 rest]one\t2\t\n\tthree\t4.5\t rest!\n", _shell.Output[..(_shell.Output.IndexOf('!', StringComparison.Ordinal) + 2)]);
        Assert.Contains("closed file\tnil", _shell.Output, StringComparison.Ordinal);
        Assert.Equal("one\n2\nthree\n4.5 rest!", _shell.Volume.ReadFile("/Home/anna/new.txt"));
        Assert.Equal("never closed", _shell.Volume.ReadFile("/Home/anna/open.txt"));
    }

    [Fact]
    public void Script_CannotDoMoreThanItsUser()
    {
        Assert.Equal(0, Run("print(io.open('/System/users.db')) print(io.open('/Home/x', 'w')) print(pcall(dofile, '/System/users.db')) print(sail.list('/System/History'))"));

        Assert.Equal(4, _shell.Output.Split('\n').Count(static line => line.Contains("nil", StringComparison.Ordinal) || line.Contains("false", StringComparison.Ordinal)));
    }

    [Fact]
    public void Command_RunsFilesWithArgumentsAndModules()
    {
        _shell.Volume.WriteFile("/Home/anna/lib/tool.lua", "local name, place = ... return { twice = function(x) return x * 2 end, place = place }");
        _shell.Volume.WriteFile("/Home/anna/main.lua", "#!/usr/bin/lua\nlocal tool = require 'lib.tool' print(..., #arg, arg[2], tool.twice(4), tool.place, require 'lib.tool' == tool) os.exit(7)");

        Assert.Equal(7, _shell.Execute("lua main.lua 'a b' c"));

        Assert.Equal("a b\t2\tc\t8\ttool.lua\ttrue\n", _shell.Output);
    }

    [Fact]
    public void Command_ReadsAPipeAndAnswers()
    {
        _shell.Volume.WriteFile("/Home/anna/count.lua", "local n = 0 for line in io.lines() do n = n + #line end print(n)");
        Assert.Equal(0, _shell.Execute("echo hello | lua count.lua"));
        Assert.Equal("5\n", _shell.Output);

        Assert.Equal(0, _shell.Execute("lua -e 'print(\"Hi \" .. io.read())'", "Bob"));
        Assert.EndsWith("Hi Bob\n", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Command_RunsWhatIsTyped()
    {
        Assert.Equal(0, _shell.Execute("lua", "x = 5", "x * 2, 'a'", "for i = 1, 2 do", "print(i) end", "oops(", "", "nothing.x", ""));

        Assert.Contains("10\ta\n", _shell.Output, StringComparison.Ordinal);
        Assert.Contains("1\n2\n", _shell.Output, StringComparison.Ordinal);
        Assert.Contains("attempt to index a nil value", _shell.Error, StringComparison.Ordinal);
    }

    /// <summary>In the kernel the console knows only the thread of its shell.</summary>
    [Fact]
    public void Script_OnItsOwnThread_UsesTheTerminalOfTheShell()
    {
        int shell = Environment.CurrentManagedThreadId;
        var threads = new HashSet<int>();
        int looks = 0;
        using var output = new WatchedWriter(threads);
        ShellTerminal terminal = _shell.Terminal with
        {
            Output = output,
            IsInterrupted = () =>
            {
                threads.Add(Environment.CurrentManagedThreadId);
                return ++looks > 5;
            },
        };

        int exitCode = _shell.Interpreter.Execute("lua -e 'print(1) while true do pcall(error) end'", terminal, _shell.Session!);

        Assert.Equal((ExitCode.Interrupted, "1\n"), (exitCode, output.ToString()));
        Assert.Equal([shell], threads);
    }

    [Fact]
    public void Run_Command_GivesOutputAndCode()
    {
        Assert.Equal(0, Run("print(sail.run('echo a; echo b | wc -l; false')) print(sail.run('echo', '$HOME', \"it's\"))"));

        Assert.Equal("a\n1\n\t1\n$HOME it's\n\t0\n", _shell.Output);
    }

    [Fact]
    public void Error_SaysWhere()
    {
        _shell.Volume.WriteFile("/Home/anna/bad.lua", "local x = 1\nlocal function f() return x.y.z end\nf()");

        Assert.Equal(1, _shell.Execute("lua bad.lua"));

        Assert.Contains("bad.lua:2: attempt to index a number value", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Fetch_AsksServers()
    {
        using var server = new WebServer();
        server.Add("/data", "{\"n\": 3}", "X-Kind: test");
        server.Add("/send", "ok");
        server.AddStatus("/away", "302 Found", "Location: https://example.com/");

        Assert.Equal(0, Run($$"""
            local a = sail.fetch('{{server["/data"]}}') print(a.status, json.decode(a.body).n, a.headers['x-kind'])
            print(sail.fetch('{{server["/send"]}}', { body = 'a=1', headers = { ['X-Token'] = 't' } }).status, sail.fetch('{{server["/no"]}}').status)
            print(sail.fetch('{{server["/away"]}}'))
            print(pcall(sail.fetch, '{{server["/data"]}}', { headers = { ['a\nb'] = 'x' } }))
            """));

        Assert.StartsWith("200\t3\ttest\n200\t404\nnil\t127.0.0.1 leads to another server\nfalse\t", _shell.Output, StringComparison.Ordinal);
        Assert.Contains(server.Requests, static request => request.StartsWith("POST /send", StringComparison.Ordinal) && request.Contains("X-Token: t", StringComparison.OrdinalIgnoreCase) && request.EndsWith("a=1", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("while true do end")]
    [InlineData("while true do pcall(function() while true do end end) end")]
    [InlineData("local function f() while true do pcall(f) end end f()")]
    [InlineData("coroutine.wrap(function() while true do end end)()")]
    [InlineData("while true do coroutine.resume(coroutine.create(function() while true do end end)) end")]
    [InlineData("local c = coroutine.create(function() while true do pcall(function() while true do coroutine.yield() end end) end end) while true do coroutine.resume(c) end")]
    [InlineData("while true do local x <close> = setmetatable({}, {__close = function() while true do end end}) end")]
    [InlineData("xpcall(function() while true do end end, function() while true do end end) while true do end")]
    [InlineData("string.find(('a'):rep(28), ('a?'):rep(28) .. ('a'):rep(28)) while true do end")]
    [InlineData("while true do pcall(string.find, ('a'):rep(5000), '.-.-.-.-b') end")]
    [InlineData("table.move({}, 1, 1 << 40, 2)")]
    [InlineData("table.insert(setmetatable({}, {__len = function() return 1 << 40 end}), 1, 1)")]
    [InlineData("table.concat(setmetatable({}, {__index = tostring, __len = function() return 1 << 40 end}))")]
    [InlineData("local t = {} while true do t[#t + 1] = ('x'):rep(100000) end")]
    [InlineData("local t = {} while true do pcall(function() while true do t[#t + 1] = ('x'):rep(100000) end end) end")]
    [InlineData("sail.sleep(1e9)")]
    [InlineData("while true do pcall(sail.sleep, 100) end")]
    [InlineData("setmetatable(_G, {__index = function(t, k) while true do end end}) print(x)")]
    [InlineData("while true do pcall(load, ('x'):rep(100000)) end")]
    public void HostileScript_RunsForEver_IsStopped(string code)
    {
        long end = Environment.TickCount64 + 700;
        long memory = GC.GetTotalMemory(false);
        ShellTerminal terminal = _shell.Terminal with { IsInterrupted = () => Environment.TickCount64 > end };
        var limits = new LuaLimits(terminal.IsInterrupted, () => (300L << 20) - (GC.GetTotalMemory(false) - memory));
        using var machine = new LuaMachine(limits, new LuaSystem(_shell.Runtime, terminal, new LuaAccess(_shell.Session!, _shell.Session!.CurrentDirectory)));

        Assert.Throws<LuaStoppedException>(() => machine.Run(code, "code", []));

        Assert.True(Environment.TickCount64 < end + 8000);
    }

    [Theory]
    [InlineData("local function f() return 1 + f() end f()", "stack overflow")]
    [InlineData("local t = setmetatable({}, {}) getmetatable(t).__index = function(s, k) return s[k] end print(t.x)", "stack overflow")]
    [InlineData("local t t = setmetatable({}, {__tostring = function() return tostring(t) end}) tostring(t)", "stack overflow")]
    [InlineData("local function f(s) return (s:gsub('.', f)) end f('a')", "stack overflow")]
    [InlineData("local function f(a, b) table.sort({3, 2, 1}, f) return a < b end table.sort({3, 2, 1}, f)", "stack overflow")]
    [InlineData("local function f() coroutine.wrap(f)() end f()", "stack overflow")]
    [InlineData("assert(load('return ' .. ('('):rep(50000) .. '1' .. (')'):rep(50000)))", "stack overflow")]
    [InlineData("assert(load('return ' .. ('{'):rep(50000) .. ('}'):rep(50000)))", "stack overflow")]
    [InlineData("local t = {} t.t = t json.encode(t)", "too deep")]
    [InlineData("json.decode(('['):rep(100000))", "no JSON")]
    public void HostileScript_GoesTooDeep_IsAnError(string code, string expected)
    {
        Assert.Equal(1, Run(code));

        Assert.Contains(expected, _shell.Error, StringComparison.Ordinal);
    }

    private sealed class WatchedWriter(HashSet<int> threads) : StringWriter
    {
        public override void Write(string? value)
        {
            threads.Add(Environment.CurrentManagedThreadId);
            base.Write(value);
        }
    }

    private int Run(string code)
    {
        _shell.Volume.WriteFile("/Home/anna/code", code);
        return _shell.Execute("lua code");
    }
}
