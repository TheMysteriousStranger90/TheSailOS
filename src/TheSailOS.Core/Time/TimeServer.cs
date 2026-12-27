using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace TheSailOS.Core.Time;

/// <summary>Asks a server for the time (SNTP, RFC 4330).</summary>
public static class TimeServer
{
    public const int DefaultPort = 123;

    private const int PacketLength = 48;
    private const int TransmitTime = 40;
    private const int ReceiveTime = 32;
    private const int OriginateTime = 24;

    /// <summary>Version 4, and the question of a client.</summary>
    private const byte ClientRequest = 0x23;
    private const int ServerMode = 4;
    private const int NotSynchronized = 3;
    private const int MaximumStratum = 15;

    /// <summary>The seconds are counted from 1900 and begin again at 0 in 2036.</summary>
    private static readonly DateTimeOffset s_firstEra = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset s_secondEra = s_firstEra.AddSeconds(uint.MaxValue + 1.0);

    /// <returns>The time of the server when this returns, or <see langword="null"/> if it does not answer or does not know the time.</returns>
    public static DateTimeOffset? Ask(IPEndPoint server, TimeSpan timeout, Func<bool>? isCancelled = null)
    {
        ArgumentNullException.ThrowIfNull(server);

        // Any number may stand in the question, and the answer repeats it. Nobody who has not seen it can answer in the place of the server.
        byte[] question = new byte[PacketLength];
        question[0] = ClientRequest;
        RandomNumberGenerator.Fill(question.AsSpan(TransmitTime, sizeof(ulong)));

        using var client = Shell.Commands.Network.LocalPort.Open();
        long start = Stopwatch.GetTimestamp();
        client.Send(question, question.Length, server);
        while (Stopwatch.GetElapsedTime(start) < timeout && isCancelled?.Invoke() != true)
        {
            if (client.Available == 0)
            {
                Thread.Sleep(5);
                continue;
            }

            var sender = new IPEndPoint(IPAddress.Any, 0);
            byte[] answer = client.Receive(ref sender);
            if (Read(answer, question.AsSpan(TransmitTime, sizeof(ulong)), Stopwatch.GetElapsedTime(start)) is { } time)
            {
                return time;
            }
        }

        return null;
    }

    /// <param name="answer">What came back.</param>
    /// <param name="mark">The number of the question.</param>
    /// <param name="duration">From the question to the answer.</param>
    /// <returns>The time when the answer arrived, or <see langword="null"/> if it cannot be used.</returns>
    internal static DateTimeOffset? Read(ReadOnlySpan<byte> answer, ReadOnlySpan<byte> mark, TimeSpan duration)
    {
        if (answer.Length < PacketLength
            || (answer[0] & 7) != ServerMode
            || answer[0] >> 6 == NotSynchronized
            || answer[1] is 0 or > MaximumStratum
            || !answer.Slice(OriginateTime, sizeof(ulong)).SequenceEqual(mark)
            || ReadTime(answer[TransmitTime..]) is not { } sent)
        {
            return null;
        }

        // The answer was half of the way under way, without the time the server has thought about it.
        TimeSpan work = ReadTime(answer[ReceiveTime..]) is { } received && sent > received ? sent - received : TimeSpan.Zero;
        TimeSpan way = duration > work ? (duration - work) / 2 : TimeSpan.Zero;
        return sent + way;
    }

    private static DateTimeOffset? ReadTime(ReadOnlySpan<byte> field)
    {
        ulong value = BinaryPrimitives.ReadUInt64BigEndian(field);
        if (value == 0)
        {
            return null;
        }

        // The highest bit is set from 1968 to 2036.
        uint seconds = (uint)(value >> 32);
        double fraction = (uint)value / (uint.MaxValue + 1.0);
        return (seconds >= 0x80000000 ? s_firstEra : s_secondEra).AddSeconds(seconds + fraction);
    }
}
