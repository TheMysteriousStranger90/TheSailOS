using System.Net;
using System.Net.Sockets;

namespace TheSailOS.Core.Shell.Commands.Network;

/// <summary>Turns what a user typed into an address.</summary>
internal static class HostName
{
    /// <exception cref="IOException">Nobody knows the name.</exception>
    public static IPAddress Resolve(string text) =>
        TryParse(text, out IPAddress? address) ? address : ResolveAll(text)[0];

    /// <exception cref="IOException">Nobody knows the name.</exception>
    public static IPAddress[] ResolveAll(string name)
    {
        try
        {
            IPAddress[] addresses = [.. Dns.GetHostAddresses(name).Where(address => address.AddressFamily == AddressFamily.InterNetwork)];
            return addresses.Length > 0 ? addresses : throw new IOException($"{name} has no address");
        }
        catch (SocketException)
        {
            throw new IOException($"{name} was not found");
        }
    }

    /// <summary>Accepts only the usual form with four numbers; .NET would also take "1" for an address.</summary>
    public static bool TryParse(string text, [global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IPAddress? address)
    {
        address = null;
        return text.Count(character => character == '.') == 3
            && text.All(character => char.IsAsciiDigit(character) || character == '.')
            && IPAddress.TryParse(text, out address);
    }

    public static bool TryParsePort(string text, out int port) =>
        int.TryParse(text, global::System.Globalization.NumberStyles.None, global::System.Globalization.CultureInfo.InvariantCulture, out port)
        && port is >= 1 and <= ushort.MaxValue;
}
