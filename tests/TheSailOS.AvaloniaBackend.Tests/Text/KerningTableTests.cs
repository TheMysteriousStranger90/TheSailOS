using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using TheSailOS.AvaloniaBackend.Text;

namespace TheSailOS.AvaloniaBackend.Tests.Text;

/// <summary>With tables written by hand after the OpenType specification.</summary>
public sealed class KerningTableTests
{
    private const ushort A = 10;
    private const ushort O = 11;
    private const ushort V = 20;
    private const ushort W = 21;

    /// <summary>A table with one script-independent feature "kern" and one lookup with one subtable.</summary>
    private static readonly byte[] s_header = Words(
        1, 0, 0, 10, 24, // version, scripts, features, lookups
        1, 0x6B65, 0x726E, 8, 0, 1, 0); // one feature "kern" at 8: no parameters, one lookup, number 0

    private static readonly byte[] s_pairs = Words(
        1, 18, 4, 0, 1, 12, // format 1, coverage, x advance for the left glyph only, one set
        1, V, Signed(-80), // the set: one pair
        1, 1, A); // coverage: glyph A

    private static readonly byte[] s_classes = Words(
        2, 24, 4, 0, 34, 44, 2, 2, // format 2, coverage, x advance, class tables, two by two classes
        0, 0, 0, Signed(-50), // the matrix
        2, 1, A, O, 0, // coverage: a range from A to O
        1, A, 2, 1, 1, // left classes: A and O are 1
        2, 1, V, W, 1); // right classes: a range from V to W is 1

    [Fact]
    public void Get_PairInTheList_GivesItsDistance()
    {
        var table = new KerningTable(new Font("GPOS", [.. s_header, .. Lookup(2), .. s_pairs]));

        Assert.Equal(-80, table.Get(A, V));
        Assert.Equal(0, table.Get(A, W));
        Assert.Equal(0, table.Get(V, A));
    }

    [Theory]
    [InlineData(A, V, -50)]
    [InlineData(O, W, -50)]
    [InlineData(A, O, 0)]
    [InlineData(V, V, 0)]
    public void Get_PairOfClasses_GivesTheDistanceOfTheClasses(ushort left, ushort right, short expected) =>
        Assert.Equal(expected, new KerningTable(new Font("GPOS", [.. s_header, .. Lookup(2), .. s_classes])).Get(left, right));

    [Fact]
    public void Get_ExtendedLookup_FollowsTheLongOffset()
    {
        var table = new KerningTable(new Font("GPOS", [.. s_header, .. Lookup(9), .. Words(1, 2, 0, 8), .. s_pairs]));

        Assert.Equal(-80, table.Get(A, V));
    }

    [Fact]
    public void Get_OldKernTable_IsUsedWithoutGpos()
    {
        var table = new KerningTable(new Font("kern", Words(0, 1, 0, 20, 1, 1, 0, 0, 0, A, V, Signed(-30))));

        Assert.Equal(-30, table.Get(A, V));
        Assert.Equal(0, table.Get(V, A));
    }

    [Fact]
    public void Get_TableCutOffAnywhere_NeverThrows()
    {
        byte[] whole = [.. s_header, .. Lookup(2), .. s_classes];

        for (int length = 0; length < whole.Length; length++)
        {
            Assert.InRange(new KerningTable(new Font("GPOS", whole[..length])).Get(A, V), -50, 0);
        }
    }

    /// <summary>A list with one lookup of a type, whose subtable follows at once.</summary>
    private static byte[] Lookup(ushort type) => Words(1, 4, type, 0, 1, 8);

    private static ushort Signed(short value) => unchecked((ushort)value);

    private static byte[] Words(params ReadOnlySpan<ushort> values)
    {
        byte[] result = new byte[2 * values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(2 * i), values[i]);
        }

        return result;
    }

    private sealed class Font(string tag, byte[] table) : IPlatformTypeface
    {
        public string FamilyName => "Test";

        public FontWeight Weight => FontWeight.Normal;

        public FontStyle Style => FontStyle.Normal;

        public FontStretch Stretch => FontStretch.Normal;

        public FontSimulations FontSimulations => FontSimulations.None;

        public bool TryGetTable(OpenTypeTag wanted, out ReadOnlyMemory<byte> result)
        {
            result = table;
            return wanted == OpenTypeTag.Parse(tag);
        }

        public bool TryGetStream([NotNullWhen(true)] out Stream? stream)
        {
            stream = null;
            return false;
        }

        public void Dispose()
        {
        }
    }
}
