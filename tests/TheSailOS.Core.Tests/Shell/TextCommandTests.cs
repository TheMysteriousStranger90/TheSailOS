using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class TextCommandTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public TextCommandTests()
    {
        _shell.Volume.WriteFile("/Home/anna/crew.csv", "Anna,34,captain\nboris,7,cook\nCarla,100,pilot\nanna,34,captain\n");
        _shell.Volume.WriteFile("/Home/anna/windows.txt", "one\r\ntwo\r\n");
    }

    public void Dispose() => _shell.Dispose();

    [Theory]
    [InlineData("sort crew.csv | cut -d , -f 1", "Anna\nanna\nboris\nCarla\n")]
    [InlineData("cut -d , -f 2,1 crew.csv | sort -n -r | head -n 1", "100,Carla\n")]
    [InlineData("cut -d, -f2 crew.csv | sort -nu", "7\n34\n100\n")]
    [InlineData("cut -d, -f 3 crew.csv | sort | uniq -c", "     2 captain\n     1 cook\n     1 pilot\n")]
    [InlineData("grep -i ANNA crew.csv | wc -l", "2\n")]
    [InlineData("grep -vn captain crew.csv", "2:boris,7,cook\n3:Carla,100,pilot\n")]
    [InlineData("grep '^[a-z]+,\\d+,c' crew.csv", "boris,7,cook\nanna,34,captain\n")]
    [InlineData("grep -cF '1.0' crew.csv", "0\n")]
    [InlineData("grep one crew.csv windows.txt", "windows.txt:one\n")]
    [InlineData("tail -n 1 crew.csv", "anna,34,captain\n")]
    [InlineData("tail -1 crew.csv", "anna,34,captain\n")]
    [InlineData("cut -d , -f 2,1 crew.csv | sort -n -r | head -1", "100,Carla\n")]
    [InlineData("wc windows.txt", "2 2 10 windows.txt\n")]
    [InlineData("wc -w -c < windows.txt", "2 10\n")]
    [InlineData("echo hello | tr a-y b-z", "ifmmp\n")]
    [InlineData("echo hello | tr -d l", "heo\n")]
    [InlineData("seq 3 | tr '\\n' ' '", "1 2 3 ")]
    [InlineData("seq 2 4", "2\n3\n4\n")]
    [InlineData("compare crew.csv crew.csv && echo same", "same\n")]
    [InlineData("echo -n abc > abc; checksum abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad  abc\n")]
    [InlineData("find '*.CSV' ..", "/Home/anna/crew.csv\n")]
    [InlineData("mkdir d; mkdir d/.h; mkdir d/.h/i; create d/.h/i/j; create d/k; tree d", "/Home/anna/d\n  k\n")]
    [InlineData("mkdir d; mkdir d/e; create d/e/f; tree d", "/Home/anna/d\n  e/\n    f\n")]
    [InlineData("date; time", "2026-12-25\n12:00:00\n")]
    [InlineData("which cat; which grep", "cat: other name of read\ngrep: command\n")]
    public void Command_Text_PrintsTheExpectedText(string line, string expected)
    {
        Assert.InRange(_shell.Execute(line), 0, 1);

        Assert.Equal("", _shell.Error);
        Assert.Equal(expected, _shell.Output);
    }

    [Theory]
    [InlineData("sort")]
    [InlineData("grep x")]
    [InlineData("wc")]
    [InlineData("read")]
    [InlineData("tr a b")]
    [InlineData("sort -x crew.csv")]
    [InlineData("head -n x crew.csv")]
    [InlineData("cut crew.csv")]
    [InlineData("chmod 999 crew.csv")]
    [InlineData("exit 300")]
    public void Command_WithoutInputOrWithWrongOptions_ShowsItsUsage(string line)
    {
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute(line));
        Assert.Contains("Usage:", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void OldNamesAndUnixNames_StillWork()
    {
        Assert.Equal(ExitCode.Success, _shell.Execute(
            "touch a && cp a b && mv b c && rename c d && mkdir x && copydir x y && renamedir y z && rm -f x z d && dir && cd Documents && back && ls -a a"));
        Assert.Equal(ExitCode.Success, _shell.Execute("cp a crew.csv Documents && rm a && test -f Documents/a"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("cp crew.csv windows.txt nowhere"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("rm crew.csv missing"));
        Assert.Equal(ExitCode.Success, _shell.Execute("test -f crew.csv"));
    }

    /// <summary>The commands of version 0.0.4 that need no hardware. The others are in the kernel.</summary>
    [Fact]
    public void CommandNamesOfTheOldVersion_AllExist()
    {
        const string Names = "ls dir cd mkdir rmdir renamedir copydir back create delete read write copy move rename history help alias pwd "
            + "dns nettest netshutdown netconfig tcpserver tcpclient udpserver udpclient process timer date time playaudio stopaudio "
            + "snake tetris tictactoe login logout createuser deleteuser listusers useradmin userinfo changepassword changeusername "
            + "calculator textedit permissions setpermissions find log session";

        Assert.All(Names.Split(' '), name => Assert.True(_shell.Registry.TryGet(name, out _), name));
    }

    [Fact]
    public void Chown_ByTheAdministrator_ChangesOwnerAndGroup()
    {
        _shell.LogInAs("root");
        Assert.Equal(ExitCode.Success, _shell.Execute("echo x > /note; chown anna:users /note; permissions /note | head -n 3 | tail -n 2"));
        Assert.Equal("Owner:       anna\nGroup:       users\n", _shell.Output);
        Assert.Equal(ExitCode.Failure, _shell.Execute("chown nobody /note"));
        Assert.Equal(ExitCode.Denied, _shell.LogInAs("anna").Execute("chown root /note"));
    }

    [Fact]
    public void More_LongText_StopsAfterEachPage()
    {
        FakeScreen screen = new FakeScreen(60, 5).Type("x").Press(ConsoleKey.Spacebar).Press(ConsoleKey.Enter).Press(ConsoleKey.Q);

        Assert.Equal(ExitCode.Success, _shell.Interpreter.Execute("seq 20 | more", _shell.Terminal with { Screen = screen }, _shell.Session!));

        Assert.Equal("1\n2\n3\n4\n5\n6\n7\n8\n9\n", _shell.Output);
        Assert.Equal(0, screen.WaitingKeys);
        _shell.Execute("seq 20 | more | sort");
        Assert.Contains("needs the screen", _shell.Error, StringComparison.Ordinal);
    }
}
