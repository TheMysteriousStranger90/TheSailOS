using TheSailOS.Core.Applications;

namespace TheSailOS.Core.Tests.Applications;

public sealed class TextComparisonTests
{
    [Theory]
    [InlineData("", "", "")]
    [InlineData("a\nb\n", "a\nb", " a, b")]
    [InlineData("", "a\n", "+a")]
    [InlineData("a\n", "", "-a")]
    [InlineData("a\nb\nc", "a\nx\nc", " a,-b,+x, c")]
    [InlineData("a\nb\nc\nd", "b\nd\ne", "-a, b,-c, d,+e")]
    [InlineData("a\r\nb\r\n", "a\nb\n", " a, b")]
    [InlineData("a\n\nb", "a\nb", " a,-, b")]
    public void Compare_Texts_FindsTheShortestWay(string old, string current, string expected) =>
        Assert.Equal(expected, string.Join(',', TextComparison.Compare(old, current).Select(Format)));

    /// <summary>Whatever the texts are, the result contains both of them completely, with the right numbers.</summary>
    [Fact]
    public void Compare_ManyTexts_LeadsFromOneToTheOther()
    {
        var random = new Random(7);
        for (int round = 0; round < 500; round++)
        {
            string[] old = Create(random, round % 40);
            string[] current = Create(random, random.Next(40));

            IReadOnlyList<ComparedLine> lines = TextComparison.Compare(string.Join('\n', old.Append("")), string.Join('\n', current.Append("")));

            Assert.Equal(old, lines.Where(line => line.State != LineState.Added).Select(line => line.Text));
            Assert.Equal(current, lines.Where(line => line.State != LineState.Removed).Select(line => line.Text));
            Assert.All(lines.Where(line => line.OldNumber > 0), line => Assert.Equal(old[line.OldNumber - 1], line.Text));
            Assert.All(lines.Where(line => line.NewNumber > 0), line => Assert.Equal(current[line.NewNumber - 1], line.Text));
        }

        static string[] Create(Random random, int count) => [.. Enumerable.Range(0, count).Select(_ => ((char)('a' + random.Next(4))).ToString())];
    }

    [Fact]
    public void Compare_NothingInCommon_StaysFast()
    {
        string old = string.Join('\n', Enumerable.Range(0, 20_000));
        string current = string.Join('\n', Enumerable.Range(20_000, 20_000));

        Assert.Equal(40_000, TextComparison.Compare(old, current).Count);
    }

    [Fact]
    public void Shorten_LongEqualParts_LeavesThemOut()
    {
        string[] lines = [.. Enumerable.Range(1, 30).Select(number => $"{number}")];
        string old = string.Join('\n', lines);
        lines[14] = "x";

        IReadOnlyList<ComparedLine> result = TextComparison.Shorten(TextComparison.Compare(old, string.Join('\n', lines)), 2);

        Assert.Equal("...12, 13, 14,-15,+x, 16, 17,...13", string.Join(',', result.Select(Format)));
    }

    private static string Format(ComparedLine line) => line.State switch
    {
        LineState.Added => "+" + line.Text,
        LineState.Removed => "-" + line.Text,
        LineState.Skipped => $"...{line.OldNumber}",
        _ => " " + line.Text,
    };
}
