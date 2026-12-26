using System.Text;
using TheSailOS.Core.Applications.Web;

namespace TheSailOS.Core.Tests.Applications.Web;

/// <summary>Measures time, so no other tests may run next to it.</summary>
[CollectionDefinition(DisableParallelization = true)]
[Collection(typeof(HostilePageTests))]
public sealed class HostilePageTests
{
    private static readonly Uri s_address = new("https://example.com/");

    [Fact]
    public void Lay_HostilePage_EndsInTime()
    {
        string deep = string.Concat(Enumerable.Repeat("<div><b>", 30_000)) + "x";
        string tables = string.Concat(Enumerable.Repeat("<table><tr><td>a<td>", 40)) + "x";
        string selectors = "<style>" + string.Concat(Enumerable.Repeat("div div div div div > b { color: red } ", 300)) + "</style>" + string.Concat(Enumerable.Repeat("<div>", 500)) + "y";
        string manyRules = "<style>" + string.Concat(Enumerable.Range(0, 5000).Select(static i => $".c{i} a, .c{i} > b {{ color: red }} ")) + "</style>" + string.Concat(Enumerable.Repeat("<p class='c1 c2 c3'><a href=x>word</a> and more", 3000));

        foreach (string html in new[]
        {
            deep, tables, selectors, manyRules, new string('<', 100_000), new string('&', 100_000), "<style>" + new string('{', 100_000), "<p style='width:1e300px;margin:-5e9em'>x",
        })
        {
            long start = Environment.TickCount64;
            Assert.True(WebPage.Parse(s_address, html).Lay(new SquareLetters(), 300, static _ => null).Height < 1e7);
            long duration = Environment.TickCount64 - start;

            // Usually far below a second. Something wrong took more than eight.
            Assert.True(duration < 8000, $"{html[..Math.Min(40, html.Length)]}: {duration} ms");
        }
    }
}
