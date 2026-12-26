using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace TheSailOS.Core.Network;

public static class AddressText
{
    /// <summary>Accepts only the usual form with four numbers; .NET would also take "1" for an address.</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out IPAddress? address)
    {
        ArgumentNullException.ThrowIfNull(text);

        address = null;
        return text.Count(character => character == '.') == 3
            && text.All(character => char.IsAsciiDigit(character) || character == '.')
            && IPAddress.TryParse(text, out address);
    }
}
