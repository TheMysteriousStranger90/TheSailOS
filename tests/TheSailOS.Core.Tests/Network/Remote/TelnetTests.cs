using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using TheSailOS.Core.Consoles;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Tests.Network.Remote;

public sealed partial class TelnetTests
{
    [Fact]
    public void Decode_KeysOfATerminal_AreRecognized()
    {
        var keys = new List<string>();
        (int, int) size = default;
        var decoder = new TelnetDecoder(key => keys.Add($"{key.Modifiers}+{key.Key}".Replace("None+", "", StringComparison.Ordinal)), (width, height) => size = (width, height));

        decoder.Decode([255, 251, 31, 255, 250, 31, 0, 132, 0, 43, 255, 240]);
        Assert.Equal((132, 43), size);

        // One byte at a time, as a slow network may bring them.
        foreach (byte value in "a\r\nB\u001b[A\u001bOB\u001b[1;5C\u001b[3~\u001b[15~\u0003\u007f\t\u001b[Z\r\0\u001bx"u8.ToArray())
        {
            decoder.Decode([value]);
        }

        Assert.Equal(["A", "Enter", "Shift+B", "UpArrow", "DownArrow", "Control+RightArrow", "Delete", "F5", "Control+C", "Backspace", "Tab", "Shift+Tab", "Enter", "Alt+X"], keys);

        keys.Clear();
        decoder.Decode([0x1B]);
        decoder.Flush();
        decoder.Decode([255, 244]);
        Assert.Equal(["Escape", "Control+C"], keys);
    }

    [Fact]
    public void Decode_LettersOfOtherLanguagesAndNonsense_NeverFail()
    {
        var text = new StringBuilder();
        var decoder = new TelnetDecoder(key => text.Append(key.KeyChar), static (_, _) => { });

        decoder.Decode("привет"u8[..3]);
        decoder.Decode("привет"u8[3..]);
        Assert.Equal("привет", text.ToString());

        byte[] noise = new byte[50_000];
        new Random(5).NextBytes(noise);
        decoder.Decode(noise);
        decoder.Flush();
    }

    [Fact]
    public void Paint_Screen_ShowsTheSameOnTheOtherSide()
    {
        var screen = new TerminalScreen(40, 10);
        var painter = new TelnetPainter(screen);
        var other = new TinyTerminal(40, 10);
        var random = new Random(3);
        for (int i = 0; i < 300; i++)
        {
            switch (random.Next(8))
            {
                case 0:
                    screen.SetCursor(random.Next(40), random.Next(10));
                    break;
                case 1 when i % 40 == 0:
                    screen.Clear();
                    break;
                default:
                    screen.Write($"line {i} {new string((char)('a' + (i % 26)), random.Next(60))}{(random.Next(3) > 0 ? "\n" : "")}", (ConsoleColor)random.Next(1, 16));
                    break;
            }

            if (random.Next(3) == 0)
            {
                other.Take(painter.Paint());
                AssertSame(screen, other);
            }
        }

        other.Take(painter.Paint());
        AssertSame(screen, other);
        Assert.Equal("", painter.Paint());
        Assert.Equal((screen.CursorLeft, screen.CursorTop), (other.Left, other.Top));
    }

    [Fact]
    public void Paint_LongOutput_ScrollsInsteadOfDrawingEverythingAgain()
    {
        var screen = new TerminalScreen(80, 24);
        var painter = new TelnetPainter(screen);
        for (int i = 0; i < 24; i++)
        {
            screen.Write($"a line with a number in it: {i}\n");
        }

        painter.Paint();
        screen.Write("one more\n");

        Assert.InRange(painter.Paint().Length, 1, 60);
    }

    [Fact]
    public void Telnet_User_WorksInTheShell()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Telnet);
        using var client = new Client(harness.Port);

        client.Expect("User:").Send("anna\r\n").Expect("Password:").Send(TemporarySystem.AnnaPassword + "\r\n").Expect("~>");
        Assert.DoesNotContain(TemporarySystem.AnnaPassword, client.Seen, StringComparison.Ordinal);
        RemoteConnection connection = Assert.Single(harness.Access.Connections);
        Assert.Equal(("anna", "127.0.0.1", RemoteProtocol.Telnet), (connection.UserName, connection.Address, connection.Protocol));

        client.Send("echo ahoy > boat.txt; whoami\r\n").Expect("anna");
        client.Send("cat boat.txt\r\n").Expect("ahoy");
        client.Send("cat /System/users.db\r\n").Expect("denied");

        // Ctrl+C reaches a command that is running.
        client.Send("sleep 60\r\n");
        Thread.Sleep(300);
        client.Send("\u0003").Send("echo $((40 + 2))\r\n").Expect("42");
        client.Send("exit\r\n");
        RemoteHarness.Wait(() => harness.Access.Connections.Count == 0 && client.IsClosed);
    }

    [Fact]
    public void Telnet_WrongPasswords_BlockTheAddressButNotTheAccount()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Telnet);
        using (var client = new Client(harness.Port))
        {
            for (int i = 0; i < 3; i++)
            {
                client.Expect("User:").Send("anna\r\n").Expect("Password:").Send("wrong\r\n").Expect("refused");
            }

            RemoteHarness.Wait(() => client.IsClosed);
        }

        using (var blocked = new Client(harness.Port))
        {
            RemoteHarness.Wait(() => blocked.IsClosed);
            Assert.DoesNotContain("User", blocked.Seen, StringComparison.Ordinal);
        }

        // Its owner still gets in at the machine itself.
        Assert.Equal(LoginStatus.Success, harness.Shell.System.Authenticator.Login("anna", TemporarySystem.AnnaPassword).Status);
        Assert.Equal(3, harness.Access.Attempts.Count);
        Assert.All(harness.Access.Attempts, static attempt => Assert.Null(attempt.UserName));
    }

    [Fact]
    public void Disconnect_ByAnAdministrator_EndsTheShell()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Telnet);
        using var client = new Client(harness.Port);
        client.Expect("User:").Send("anna\r\n").Expect("Password:").Send(TemporarySystem.AnnaPassword + "\r\n").Expect("~>");
        int id = harness.Access.Connections[0].Id;

        harness.Shell.LogInAs("root");
        Assert.Equal(0, harness.Shell.Execute($"remote end {id}"));

        RemoteHarness.Wait(() => client.IsClosed);
        RemoteHarness.Wait(() => harness.Shell.Runtime.Processes.Processes.All(static process => process.Name != "terminal"));
        Assert.NotEqual(0, harness.Shell.Execute($"remote end {id}"));
    }

    private static void AssertSame(TerminalScreen screen, TinyTerminal other)
    {
        var line = new TerminalCell[screen.Width];
        for (int row = 0; row < screen.Height; row++)
        {
            screen.CopyLine(screen.HistoryCount + row, line);
            Assert.Equal(string.Concat(line.Select(static cell => cell.Character)), other.GetRow(row));
        }
    }

    /// <summary>Somebody at a Telnet program.</summary>
    private sealed partial class Client : IDisposable
    {
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private readonly StringBuilder _seen = new();
        private int _forgotten;

        public Client(int port)
        {
            _tcp = new TcpClient("127.0.0.1", port);
            _stream = _tcp.GetStream();
            _stream.ReadTimeout = 10_000;
        }

        public string Seen => _seen.ToString();

        public bool IsClosed
        {
            get
            {
                try
                {
                    Read();
                    return _tcp.Client.Poll(0, SelectMode.SelectRead) && _tcp.Available == 0;
                }
                catch (Exception exception) when (exception is IOException or SocketException)
                {
                    return true;
                }
            }
        }

        public Client Send(string text)
        {
            _stream.Write(Encoding.UTF8.GetBytes(text));
            return this;
        }

        /// <summary>Waits for a text without colours and movements of the cursor.</summary>
        public Client Expect(string text)
        {
            bool isFound = SpinWait.SpinUntil(
                () =>
                {
                    Read();
                    int place = Seen.IndexOf(text, _forgotten, StringComparison.Ordinal);
                    _forgotten = place >= 0 ? place + text.Length : _forgotten;
                    return place >= 0;
                },
                TimeSpan.FromSeconds(15));
            Assert.True(isFound, $"'{text}' did not come, but: {Seen[_forgotten..]}");
            return this;
        }

        public void Dispose() => _tcp.Dispose();

        private void Read()
        {
            byte[] buffer = new byte[4096];
            while (_tcp.Available > 0)
            {
                int count = _stream.Read(buffer);
                _seen.Append(Sequence().Replace(Encoding.UTF8.GetString(buffer, 0, count), ""));
            }
        }

        [GeneratedRegex("\u001b\\[[0-9;?]*[A-Za-z]")]
        private static partial Regex Sequence();
    }

    /// <summary>The other end: understands as much of a VT100 as the painter uses.</summary>
    private sealed partial class TinyTerminal(int width, int height)
    {
        private readonly List<char[]> _rows = [.. Enumerable.Range(0, height).Select(_ => Empty(width))];

        public int Left { get; private set; }

        public int Top { get; private set; }

        public string GetRow(int row) => new(_rows[row]);

        public void Take(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    if (Top < height - 1)
                    {
                        Top++;
                    }
                    else
                    {
                        _rows.RemoveAt(0);
                        _rows.Add(Empty(width));
                    }
                }
                else if (text[i] == '\u001b')
                {
                    Match match = Order().Match(text, i);
                    i += match.Length - 1;
                    string[] numbers = match.Groups[1].Value.Split(';');
                    switch (match.Groups[2].Value)
                    {
                        case "H":
                            (Top, Left) = (int.Parse(numbers[0], System.Globalization.CultureInfo.InvariantCulture) - 1, int.Parse(numbers[1], System.Globalization.CultureInfo.InvariantCulture) - 1);
                            break;
                        case "K":
                            Array.Fill(_rows[Top], ' ', Left, width - Left);
                            break;
                        case "J":
                            _rows.ForEach(static row => Array.Fill(row, ' '));
                            break;
                    }
                }
                else
                {
                    // Many terminals wait at the end of a line, so nothing may rely on what comes after it.
                    _rows[Top][Left] = text[i];
                    Left = Math.Min(Left + 1, width - 1);
                }
            }
        }

        private static char[] Empty(int width)
        {
            char[] row = new char[width];
            Array.Fill(row, ' ');
            return row;
        }

        [GeneratedRegex("\\G\u001b\\[\\??([0-9;]*)([A-Za-z])")]
        private static partial Regex Order();
    }
}
