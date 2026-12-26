using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;
using TheSailOS.Core.Time;

namespace TheSailOS.Core.Tests.Time;

public sealed class TimeServerTests
{
    private static readonly DateTimeOffset s_time = new(2031, 3, 4, 5, 6, 7, TimeSpan.Zero);

    [Fact]
    public void Read_GoodAnswer_AddsHalfOfTheWay()
    {
        byte[] answer = Answer(s_time);

        DateTimeOffset? time = TimeServer.Read(answer, new byte[8], TimeSpan.FromMilliseconds(200));

        Assert.Equal(100, (time!.Value - s_time).TotalMilliseconds, 1.0);
        Assert.Equal(new DateTimeOffset(2040, 1, 1, 0, 0, 0, TimeSpan.Zero), TimeServer.Read(Answer(new(2040, 1, 1, 0, 0, 0, TimeSpan.Zero)), new byte[8], TimeSpan.Zero));
    }

    [Fact]
    public void Read_AnswerNobodyShouldTrust_IsIgnored()
    {
        byte[] other = Answer(s_time);
        other[25] = 1;
        byte[] notSynchronized = Answer(s_time);
        notSynchronized[0] |= 0xC0;
        byte[] refused = Answer(s_time);
        refused[1] = 0;
        byte[] question = Answer(s_time);
        question[0] = 0x23;

        foreach (byte[] answer in new[] { other, notSynchronized, refused, question, new byte[20] })
        {
            Assert.Null(TimeServer.Read(answer, new byte[8], TimeSpan.Zero));
        }
    }

    [Fact]
    public void SetTime_FromAServer_CorrectsTheClock()
    {
        using var shell = new ShellHarness().LogInAs("root");
        using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)server.Client.LocalEndPoint!).Port;

        // Its own thread, because those of the pool may be busy with other tests.
        var answering = new Thread(() =>
        {
            var sender = new IPEndPoint(IPAddress.Any, 0);
            byte[] question = server.Receive(ref sender);
            byte[] answer = Answer(s_time);
            question.AsSpan(40, 8).CopyTo(answer.AsSpan(24));
            server.Send(answer, sender);
        })
        { IsBackground = true };
        answering.Start();

        Assert.Equal(ExitCode.Success, shell.Execute($"settime -s 127.0.0.1:{port}"));

        answering.Join();
        Assert.InRange(shell.System.Clock.GetUtcNow() - s_time, TimeSpan.FromSeconds(-2), TimeSpan.FromSeconds(10));
        Assert.Equal(ExitCode.Denied, shell.LogInAs("anna").Execute("settime -s 127.0.0.1"));
    }

    private static byte[] Answer(DateTimeOffset time)
    {
        byte[] answer = new byte[48];
        answer[0] = 0x24;
        answer[1] = 2;
        uint seconds = unchecked((uint)(long)(time - new DateTimeOffset(1900, 1, 1, 0, 0, 0, TimeSpan.Zero)).TotalSeconds);
        BinaryPrimitives.WriteUInt32BigEndian(answer.AsSpan(32), seconds);
        BinaryPrimitives.WriteUInt32BigEndian(answer.AsSpan(40), seconds);
        return answer;
    }
}
