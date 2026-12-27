using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace TheSailOS.Core.Network;

/// <summary>
/// IPv6 addresses as 16 bytes. In the kernel <see cref="global::System.Net.IPAddress"/> holds only the four bytes of an old address.
/// </summary>
public static class Address6Text
{
    private const int Length = 16;
    private const int Groups = 8;

    /// <summary>Whether a text is meant as such an address, right or wrong.</summary>
    public static bool IsCandidate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Contains(':', StringComparison.Ordinal);
    }

    public static bool TryParse(string text, [NotNullWhen(true)] out byte[]? address)
    {
        ArgumentNullException.ThrowIfNull(text);

        address = null;
        int gap = text.IndexOf("::", StringComparison.Ordinal);
        if (gap >= 0 && text.IndexOf("::", gap + 1, StringComparison.Ordinal) >= 0)
        {
            return false;
        }

        if (!TryReadGroups(gap < 0 ? text : text[..gap], out List<ushort>? first)
            || !TryReadGroups(gap < 0 ? "" : text[(gap + 2)..], out List<ushort>? last)
            || (gap < 0 ? first.Count != Groups : first.Count + last.Count >= Groups))
        {
            return false;
        }

        address = new byte[Length];
        for (int i = 0; i < first.Count; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(address.AsSpan(2 * i), first[i]);
        }

        for (int i = 0; i < last.Count; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(address.AsSpan(2 * (Groups - last.Count + i)), last[i]);
        }

        return true;
    }

    /// <summary>The short form of RFC 5952: the longest row of zeros becomes <c>::</c>.</summary>
    public static string Format(ReadOnlySpan<byte> address)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(address.Length, Length);

        var groups = new string[Groups];
        int bestStart = -1;
        int bestLength = 1;
        int start = 0;
        for (int i = 0; i < Groups; i++)
        {
            ushort group = BinaryPrimitives.ReadUInt16BigEndian(address[(2 * i)..]);
            groups[i] = group.ToString("x", CultureInfo.InvariantCulture);
            if (group != 0)
            {
                start = i + 1;
            }
            else if (i + 1 - start > bestLength)
            {
                bestStart = start;
                bestLength = i + 1 - start;
            }
        }

        return bestStart < 0
            ? string.Join(':', groups)
            : $"{string.Join(':', groups[..bestStart])}::{string.Join(':', groups[(bestStart + bestLength)..])}";
    }

    private static bool TryReadGroups(string text, [NotNullWhen(true)] out List<ushort>? groups)
    {
        groups = [];
        if (text.Length == 0)
        {
            return true;
        }

        foreach (string part in text.Split(':'))
        {
            if (part.Length is 0 or > 4 || !ushort.TryParse(part, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort group))
            {
                groups = null;
                return false;
            }

            groups.Add(group);
        }

        return groups.Count <= Groups;
    }
}
