namespace TheSailOS.Core.Shell.Commands.Network;

/// <summary>Chooses the own port of a UDP client. Cosmos does not choose one for port 0.</summary>
internal static class LocalPort
{
    private const int First = 49152;
    private const int Count = 16384;

    private static int s_next = Random.Shared.Next(Count);

    public static int Take() => First + (int)((uint)Interlocked.Increment(ref s_next) % Count);
}
