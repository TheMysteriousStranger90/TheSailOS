using TheSailOS.Core.Applications;

namespace TheSailOS.Core.Tests.Applications;

public sealed class TextDocumentTests
{
    [Fact]
    public void Insert_OverASelectionOfSeveralLines_ReplacesIt()
    {
        var document = new TextDocument("one\r\ntwo\nthree");
        document.MoveTo(0, 2);
        document.MoveTo(2, 1, isSelecting: true);
        Assert.Equal("e\ntwo\nt", document.SelectedText);

        document.Insert("X\nY");

        Assert.Equal("onX\nYhree", document.Text);
        Assert.Equal(new TextPosition(1, 1), document.Cursor);
        Assert.False(document.HasSelection);
    }

    [Fact]
    public void Undo_TypedWords_GoWordByWordAndComeBack()
    {
        var document = new TextDocument("");
        foreach (char character in "ab cd")
        {
            document.Insert(character);
        }

        document.InsertLineEnd();
        document.Undo();
        document.Undo();
        Assert.Equal("ab", document.Text);
        document.Undo();
        Assert.Equal("", document.Text);
        Assert.False(document.CanUndo);

        document.Redo();
        document.Redo();
        document.Redo();
        Assert.Equal("ab cd\n", document.Text);
        Assert.False(document.CanRedo);
    }

    [Fact]
    public void Undo_RandomChanges_AlwaysReturnsToTheStart()
    {
        const string Original = "alpha beta\n\n  gamma\ndelta";
        var random = new Random(7);
        for (int round = 0; round < 50; round++)
        {
            var document = new TextDocument(Original);
            var states = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                document.MoveTo(random.Next(6), random.Next(12));
                document.MoveTo(random.Next(6), random.Next(12), isSelecting: random.Next(2) == 0);
                switch (random.Next(7))
                {
                    case 0:
                        document.Insert("x\ny");
                        break;
                    case 1:
                        document.Delete();
                        break;
                    case 2:
                        document.DeleteBack();
                        break;
                    case 3:
                        document.DeleteLine();
                        break;
                    case 4:
                        document.Indent(4, isOut: random.Next(2) == 0);
                        break;
                    case 5:
                        document.InsertLineEnd(keepsIndent: true);
                        break;
                    default:
                        document.ReplaceAll("a", "bb");
                        break;
                }

                states.Add(document.Text);
            }

            string last = document.Text;
            while (document.CanUndo)
            {
                document.Undo();
            }

            Assert.Equal(Original, document.Text);
            Assert.False(document.IsChanged);
            while (document.CanRedo)
            {
                document.Redo();
            }

            Assert.Equal(last, document.Text);
        }
    }

    [Fact]
    public void IsChanged_AfterSavingAndUndo_ComparesWithTheFile()
    {
        var document = new TextDocument("a");
        document.Insert('b');
        document.MarkSaved();
        Assert.False(document.IsChanged);

        document.Insert('c');
        Assert.True(document.IsChanged);
        document.Undo();
        Assert.False(document.IsChanged);
        document.Undo();
        Assert.True(document.IsChanged);
    }

    [Fact]
    public void Indent_SeveralLines_MovesThemAndBack()
    {
        var document = new TextDocument("a\n\nb\nc");
        document.MoveTo(0, 0);
        document.MoveTo(3, 0, isSelecting: true);

        document.Indent(4, isOut: false);
        Assert.Equal("    a\n\n    b\nc", document.Text);
        document.Indent(4, isOut: true);

        Assert.Equal("a\n\nb\nc", document.Text);
    }

    [Theory]
    [InlineData(false, 1, 4)]
    [InlineData(true, 3, 0)]
    public void SelectNext_FromTheMiddle_FindsTheNearestInBothDirections(bool isBackwards, int row, int column)
    {
        var document = new TextDocument("sail\nthe SAIL\nx\nsail");
        document.MoveTo(0, 0);

        Assert.True(document.SelectNext("sail"));
        Assert.True(document.SelectNext("sail", isBackwards));

        Assert.Equal(new TextPosition(row, column), document.SelectionStart);
        Assert.False(document.SelectNext("boat"));
    }

    [Fact]
    public void MoveRight_ByWords_StopsAtTheirStarts()
    {
        var document = new TextDocument("int x_1 = 2;\nend");
        var places = new List<TextPosition>();
        for (int i = 0; i < 5; i++)
        {
            document.MoveRight(isWord: true);
            places.Add(document.Cursor);
        }

        Assert.Equal([new(0, 4), new(0, 10), new(0, 12), new(1, 0), new(1, 3)], places);
        document.MoveLeft(isWord: true);
        document.MoveLeft(isWord: true);
        document.MoveLeft(isWord: true);
        Assert.Equal(new TextPosition(0, 10), document.Cursor);
    }

    [Fact]
    public void Decode_FileWithZeros_IsNoText()
    {
        Assert.Equal("жé", TextFiles.Decode([0xEF, 0xBB, 0xBF, .. "жé"u8]));
        Assert.Throws<InvalidDataException>(() => TextFiles.Decode([65, 0, 66]));
    }
}
