using System.Text;
using TheSailOS.Core.Applications.Web;

namespace TheSailOS.Core.Tests.Applications.Web;

public sealed class PageTests
{
    private static readonly Uri s_address = new("https://example.com/a/b.html");

    [Theory]
    [InlineData("<p>one<p>two", "html(head?body(p(one)p(two)))")]
    [InlineData("<ul><li>a<li>b<ul><li>c</ul><li>d</ul>", "html(body(ul(li(a)li(b ul(li(c)))li(d))))")]
    [InlineData("<table><tr><td>1<td>2<tr><td>3</table>after", "html(body(table(tr(td(1)td(2))tr(td(3)))after))")]
    [InlineData("<b>x<i>y</b>z</i>", "html(body(b(x i(y))z))")]
    [InlineData("<div>a</span></p>b</div>", "html(body(div(a p()b)))")]
    [InlineData("<title>A &amp; B</title><script>if (a<b) x('</p>')</script>c", "html(head(title(A & B)script())body(c))")]
    [InlineData("<!-- a > b --><!DOCTYPE html><p class='x y' id=z hidden>1 < 2", "html(body(p(1<2)))")]
    [InlineData("<h1>a<h2>b</h2>", "html(body(h1(a)h2(b)))")]
    [InlineData("<a href=1>x<a href=2>y", "html(body(a(x)a(y)))")]
    [InlineData("", "html(body())")]
    public void Parse_RealPages_AreUnderstoodLikeInABrowser(string text, string expected)
    {
        Assert.Equal(expected.Replace("head?", "", StringComparison.Ordinal), Describe(HtmlParser.Parse(text)));

        static string Describe(HtmlNode node)
        {
            var result = new StringBuilder(node.Name).Append('(');
            foreach (HtmlNode child in node.Children)
            {
                string part = child.IsText ? child.Text.Trim() : Describe(child);
                result.Append(!child.IsText && child.Index > 0 && node.Children[child.Index - 1].IsText ? " " : "").Append(part);
            }

            return result.Append(')').ToString();
        }
    }

    [Theory]
    [InlineData("a &lt;b&gt; &copy;&nbsp;2026", "a <b> ©\u00A02026")]
    [InlineData("&#1040;&#x42F;&#150;", "АЯ–")]
    [InlineData("AT&T &unknown; & &#0; &#xZZ;", "AT&T &unknown; & \uFFFD &#xZZ;")]
    [InlineData("&eacute&laquo", "é«")]
    public void Decode_Entities_BecomeCharacters(string text, string expected) => Assert.Equal(expected, HtmlEntities.Decode(text));

    [Fact]
    public void Decode_OldEncodings_AreRead()
    {
        Assert.Equal("Привет", PageText.Decode([0xCF, 0xF0, 0xE8, 0xE2, 0xE5, 0xF2], "text/html; charset=windows-1251"));
        Assert.Equal("Привет", PageText.Decode([0xF0, 0xD2, 0xC9, 0xD7, 0xC5, 0xD4], "text/html; charset=\"KOI8-R\""));
        Assert.Equal("<meta charset='windows-1252'>é€", PageText.Decode([.. "<meta charset='windows-1252'>"u8, 0xE9, 0x80], "text/html"));
        Assert.Equal("море", PageText.Decode("море"u8, ""));
    }

    [Theory]
    [InlineData("#68217A", 0xFF68217A)]
    [InlineData("#fff", 0xFFFFFFFF)]
    [InlineData("rgb(255, 0, 128)", 0xFFFF0080)]
    [InlineData("rgba(0 0 0 / 50%)", 0x80000000)]
    [InlineData("hsl(120, 100%, 25%)", 0xFF008000)]
    [InlineData("Navy", 0xFF000080)]
    [InlineData("transparent", 0u)]
    [InlineData("#12", null)]
    [InlineData("url(a.png)", null)]
    public void Parse_Color_IsUnderstood(string text, uint? expected) => Assert.Equal(expected, CssColor.Parse(text));

    [Theory]
    [InlineData("p { color: red }", "<p>", true)]
    [InlineData(".a.b { color: red }", "<p class='b a'>", true)]
    [InlineData("div > p { color: red }", "<div><section><p>", false)]
    [InlineData("div p { color: red }", "<div><section><p>", true)]
    [InlineData("h1 + p { color: red }", "<h1>x</h1> <p>", true)]
    [InlineData("[data-x^=ab] { color: red }", "<p data-x=abc>", true)]
    [InlineData("p:hover, p::before { color: red }", "<p>", false)]
    [InlineData("p:not(.a) { color: red }", "<p class=a>", false)]
    [InlineData("@media print { p { color: red } }", "<p>", false)]
    [InlineData("@media screen and (max-width: 600px) { p { color: red } }", "<p>", false)]
    [InlineData("@media (min-width: 600px) { p { color: red } }", "<p>", true)]
    [InlineData(":root { --c: red } p { color: var(--c) }", "<p>", true)]
    [InlineData("p { color: var(--none, red) }", "<p>", true)]
    [InlineData("p { color: red !important } #i { color: blue }", "<p id=i>", true)]
    [InlineData("p { color: red } #i { color: blue }", "<p id=i>", false)]
    [InlineData("#i { color: red } p { color: blue }", "<p id=i>", true)]
    [InlineData("p { } /* } */ p { color: red", "<p>", true)]
    public void Lay_Rule_ColorsWhatItIsFor(string css, string html, bool isRed)
    {
        WebPage page = WebPage.Parse(s_address, $"<style>{css}</style>{html}ahoy");

        PageFragment text = page.Lay(new SquareLetters(), 800, static _ => null).Fragments.Single(static fragment => fragment.Text == "ahoy");

        Assert.Equal(isRed, text.Style!.Color == 0xFFFF0000);
    }

    [Fact]
    public void Lay_Text_RunsFromLineToLine()
    {
        PageLayout layout = Lay("<style>body{margin:0}</style><p style='margin:0'>one two <b>th</b>ree four", 200);

        // Letters are 8 pixels wide. "three" must not be torn apart although its beginning is bold.
        Assert.Equal("one two three four", layout.GetText());
        Assert.Equal("one two\nthree four", Lay("<style>body{margin:0;font-size:36px}</style>one two <b>th</b>ree four", 200).GetText());
        Assert.All(layout.Fragments, fragment => Assert.True(fragment.X + fragment.Width <= 200));
    }

    [Fact]
    public void Lay_LongWord_IsBroken()
    {
        PageLayout layout = Lay("<style>body{margin:0}</style>" + new string('a', 60), 200);

        Assert.Equal([25, 25, 10], layout.Fragments.Select(static fragment => fragment.Text!.Length));
    }

    [Fact]
    public void Lay_Blocks_StandBelowEachOtherWithOneMargin()
    {
        PageLayout layout = Lay("<style>body{margin:0;line-height:1.25} p{margin:16px 0}</style><p>a</p><p>b</p><div style='padding:10px;background:#eee'>c</div>", 400);

        PageFragment[] texts = [.. layout.Fragments.Where(static fragment => fragment.Text is not null)];
        Assert.Equal(36, texts[1].Y - texts[0].Y);
        PageFragment box = layout.Fragments.Single(static fragment => fragment.Color == 0xFFEEEEEE);
        Assert.Equal((0, 400, 40), (box.X, box.Width, box.Height));
        Assert.Equal(10, texts[2].X);
        Assert.True(layout.Fragments.ToList().IndexOf(box) < layout.Fragments.ToList().IndexOf(texts[2]));
    }

    [Fact]
    public void Lay_Table_HasColumnsThatFit()
    {
        PageLayout layout = Lay(
            "<style>body{margin:0} td{padding:0}</style><table border=1><tr><td>a<td colspan=2>wide one<tr><td rowspan=2>b<td>c<td>d<tr><td>e<td>f</table>", 600);

        PageFragment Find(string text) => layout.Fragments.Single(fragment => fragment.Text == text);
        Assert.Equal(Find("a").X, Find("b").X);
        Assert.Equal(Find("wide one").X, Find("c").X);
        Assert.Equal(Find("c").X, Find("e").X);
        Assert.Equal(Find("d").X, Find("f").X);
        Assert.True(Find("d").X > Find("c").X && Find("e").Y > Find("c").Y && Find("c").Y == Find("d").Y);
        Assert.All(layout.Fragments, fragment => Assert.True(fragment.X + fragment.Width <= 600.01));
    }

    [Fact]
    public void Lay_NarrowWindow_NothingLeavesIt()
    {
        PageLayout layout = Lay("<table><tr><td>some longer text here<td><table><tr><td>a table in a table<td>and more</table><td>the end of it</table><pre>    a line of code that is too long for this window</pre>", 220);

        Assert.All(layout.Fragments, fragment => Assert.True(fragment.X >= 0 && fragment.X + fragment.Width <= 221, $"{fragment.Text}: {fragment.X} + {fragment.Width}"));
    }

    [Fact]
    public void Lay_List_HasMarkers()
    {
        Assert.Equal("3.\na\n4.\nb\n•\nc", Lay("<ol start=3><li>a<li>b</ol><ul><li>c</ul><ul style='list-style:none'></ul>", 400).GetText());
    }

    [Fact]
    public void Lay_Pictures_AreFittedOrReplacedByTheirWords()
    {
        WebPage page = WebPage.Parse(s_address, "<style>body{margin:0}</style><img src=big.png><br><img src=small.png width=50><img src=gone.png alt='a boat'><img src=dot.png width=1 height=1>");

        PageLayout layout = page.Lay(new SquareLetters(), 400, static name => name is "big.png" ? (800, 600) : name is "gone.png" ? null : (100, 80));

        PageFragment[] pictures = [.. layout.Fragments.Where(static fragment => fragment.Picture is not null)];
        Assert.Equal([(400, 300), (50, 40)], pictures.Select(static picture => (picture.Width, picture.Height)));
        Assert.Contains("a boat", layout.GetText(), StringComparison.Ordinal);
        Assert.Equal(["big.png", "small.png", "gone.png", "dot.png"], page.Pictures);
    }

    [Fact]
    public void Lay_HiddenThings_AreNotThere()
    {
        string html = "a<div style='display:none'>1</div><script>2</script><span hidden>3</span><div style='position:absolute;left:-9999px'>4</div>"
            + "<div style='position:absolute;width:1px;height:1px'>5</div><noscript>b</noscript><button>6</button>";

        Assert.Equal("ab", Lay(html, 400).GetText());
    }

    [Fact]
    public void FindLink_Place_GivesTheAddress()
    {
        PageLayout layout = Lay("<a href='/x'>first</a> and <a href='y#z'><b>second</b></a><p id=z>end", 400);

        PageFragment second = layout.Fragments.Single(static fragment => fragment.Text == "second");
        Assert.Equal("y#z", layout.Links[layout.FindLink(second.X + 1, second.Y + 1)]);
        Assert.Equal(-1, layout.FindLink(second.X + second.Width + 50, second.Y + 1));
        Assert.True(layout.FindPlace("z") > second.Y);
        Assert.Null(layout.FindPlace("none"));
    }

    [Fact]
    public void Find_Text_AlsoOverTheEndOfALine()
    {
        PageLayout layout = Lay("<style>body{margin:0}</style>The wide <b>sea</b> is blue and the WIDE Sea is deep", 200);

        IReadOnlyList<IReadOnlyList<PageMatch>> hits = layout.Find(" wide  sea ");

        Assert.Equal(2, hits.Count);
        Assert.All(hits, hit => Assert.Equal("wide sea", string.Concat(hit.Select(static piece => piece.Fragment.Text!.Substring(piece.Start, piece.Length))).Replace("WIDES", "WIDE S", StringComparison.Ordinal), ignoreCase: true));
        Assert.Empty(layout.Find("river"));
        Assert.Empty(layout.Find("  "));
    }

    [Fact]
    public void Lay_Reader_ShowsOnlyTheText()
    {
        string text = string.Concat(Enumerable.Repeat("The wind blows over the sea and the boat goes on. ", 30));
        WebPage page = WebPage.Parse(s_address,
            $"<style>p{{color:#fff}}</style><nav><ul><li><a href=1>Menu</a></ul></nav><div><article><h1>Boats</h1><p>{text}</p><p>{text}</p></article><aside><p>Buy now</p></aside></div><footer>Imprint</footer>");

        Assert.True(page.HasArticle);
        PageLayout layout = page.Lay(new SquareLetters(), 1000, static _ => null, new ReaderColors(0xFF101010, 0xFFEEEEEE, 0xFF8080FF));

        string shown = layout.GetText();
        Assert.StartsWith("Boats", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Menu", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Buy", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Imprint", shown, StringComparison.Ordinal);
        Assert.Equal(0xFFEEEEEE, layout.Fragments[^1].Style!.Color);
        Assert.Equal(0xFF101010, page.Paper);
        Assert.False(WebPage.Parse(s_address, "<ul><li><a href=1>Menu</a></ul>").HasArticle);
    }

    [Fact]
    public void Page_Head_TellsTitleSheetsAndForward()
    {
        WebPage page = WebPage.Parse(s_address,
            "<title> A\n page </title><base href='/c/'><link rel=stylesheet href=a.css><link rel=stylesheet media=print href=b.css><meta http-equiv=Refresh content=\"0; URL='next.html'\"><body bgcolor=#000080>");
        page.Lay(new SquareLetters(), 400, static _ => null);

        Assert.Equal("A page", page.Title);
        Assert.Equal("https://example.com/c/", page.BaseAddress.AbsoluteUri);
        Assert.Equal(["a.css"], page.SheetLinks);
        Assert.Equal("next.html", page.Forward);
        Assert.Equal(0xFF000080, page.Paper);
    }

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
            Assert.True(Lay(html, 300).Height < 1e7);
            long duration = Environment.TickCount64 - start;

            // Usually far below a second. Something wrong took more than eight, and that without the other tests next to it.
            Assert.True(duration < 8000, $"{html[..Math.Min(40, html.Length)]}: {duration} ms");
        }
    }

    private static PageLayout Lay(string html, double width) => WebPage.Parse(s_address, html).Lay(new SquareLetters(), width, static _ => null);
}
