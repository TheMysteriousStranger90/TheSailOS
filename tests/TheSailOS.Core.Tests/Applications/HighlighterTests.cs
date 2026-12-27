using TheSailOS.Core.Applications;
using TheSailOS.Core.Applications.Highlighting;

namespace TheSailOS.Core.Tests.Applications;

public sealed class HighlighterTests
{
    [Theory]
    [InlineData("a.sail", "for i in $list; do echo \"$i\" # all", "Keyword:for|Keyword:in|Name:$list|Keyword:do|Keyword:echo|Quoted:\"$i\"|Comment:# all")]
    [InlineData("a.cs", "var x = 1.5; // half", "Keyword:var|Number:1.5|Comment:// half")]
    [InlineData("a.cs", "s = \"a\\\"b\" + 'c'; variable", "Quoted:\"a\\\"b\"|Quoted:'c'")]
    [InlineData("a.json", "{ \"name\": \"x\", \"n\": 3, \"b\": true }", "Name:\"name\"|Quoted:\"x\"|Name:\"n\"|Number:3|Name:\"b\"|Keyword:true")]
    [InlineData("a.xml", "<a b=\"1\"/>text<!-- c -->", "Keyword:<a|Name:b|Quoted:\"1\"|Keyword:/>|Comment:<!-- c -->")]
    [InlineData("a.md", "# Title", "Heading:# Title")]
    [InlineData("a.md", "- a `b` **c**", "Keyword:-|Quoted:`b`|Keyword:**c**")]
    [InlineData("a.ini", "key=value", "Name:key|Quoted:value")]
    public void Highlight_OneLine_FindsItsParts(string file, string line, string expected)
    {
        var tokens = new List<Token>();

        Highlighter.ForFile(file)!.Highlight(line, Highlighter.Start, tokens);

        Assert.Equal(expected, string.Join('|', tokens.Select(token => $"{token.Kind}:{line.Substring(token.Start, token.Length)}")));
    }

    [Fact]
    public void ForFile_UnknownExtension_HasNoColours()
    {
        Assert.Null(Highlighter.ForFile("notes.txt"));
        Assert.Empty(new HighlightedText(new TextDocument("if"), null).GetTokens(0));
    }

    [Fact]
    public void GetTokens_CommentOverSeveralLines_FollowsChanges()
    {
        var document = new TextDocument("a /* b\nint c\nint d */ int");
        var text = new HighlightedText(document, Highlighter.ForFile("a.cs"));
        Assert.Equal(TokenKind.Comment, Assert.Single(text.GetTokens(1)).Kind);
        Assert.Equal([TokenKind.Comment, TokenKind.Keyword], text.GetTokens(2).Select(token => token.Kind));

        // Without its beginning there is no comment.
        document.MoveTo(0, 2);
        document.Delete();
        document.Delete();

        Assert.Equal(TokenKind.Keyword, Assert.Single(text.GetTokens(1)).Kind);
        document.Undo();
        document.Undo();
        Assert.Equal(TokenKind.Comment, Assert.Single(text.GetTokens(1)).Kind);
    }

    [Theory]
    [InlineData("a.cs")]
    [InlineData("a.sail")]
    [InlineData("a.xml")]
    [InlineData("a.md")]
    [InlineData("a.json")]
    [InlineData("a.ini")]
    [InlineData("a.lua")]
    public void Highlight_AnyText_GivesPartsInOrderInsideTheLine(string file)
    {
        const string Signs = "ab1 \"'`<>/*-#$[]!=:;.{}\\";
        var random = new Random(3);
        int state = Highlighter.Start;
        for (int i = 0; i < 3000; i++)
        {
            string line = string.Concat(Enumerable.Range(0, random.Next(14)).Select(_ => Signs[random.Next(Signs.Length)]));
            var tokens = new List<Token>();
            state = Highlighter.ForFile(file)!.Highlight(line, state, tokens);

            int end = 0;
            foreach (Token token in tokens)
            {
                Assert.True(token.Start >= end && token.Length > 0 && token.Start + token.Length <= line.Length, $"{line}: {token}");
                end = token.Start + token.Length;
            }
        }
    }
}
