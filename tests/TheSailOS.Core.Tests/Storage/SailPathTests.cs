using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.Storage;

public sealed class SailPathTests
{
    [Theory]
    [InlineData("/", "/")]
    [InlineData("notes.txt", "/Home/anna/notes.txt")]
    [InlineData("/System/users.db", "/System/users.db")]
    [InlineData("..", "/Home")]
    [InlineData("../boris/x", "/Home/boris/x")]
    [InlineData("./a/./b/../c", "/Home/anna/a/c")]
    [InlineData("//Home///anna//", "/Home/anna")]
    [InlineData("../../../../../System", "/System")]
    [InlineData("/../../System/./users.db", "/System/users.db")]
    public void Parse_AnySpelling_GivesTheNormalizedPath(string text, string expected)
    {
        Assert.Equal(expected, SailPath.Parse(text, SailPath.Parse("/Home/anna")).Value);
    }

    [Theory]
    [InlineData(@"0:\System")]
    [InlineData(@"..\System")]
    [InlineData("a\tb")]
    [InlineData("a\nb")]
    [InlineData("secret.")]
    [InlineData("secret ")]
    [InlineData("...")]
    [InlineData("what?")]
    [InlineData("a|b")]
    public void Parse_NameThatIsNotAllowed_Throws(string text)
    {
        Assert.Throws<ArgumentException>(() => SailPath.Parse(text));
    }

    [Theory]
    [InlineData("/Home/anna", "/Home", true)]
    [InlineData("/home/ANNA/x", "/Home/anna", true)]
    [InlineData("/Home/annabel", "/Home/anna", false)]
    [InlineData("/Home", "/Home/anna", false)]
    public void IsWithin_SimilarNames_ComparesWholeNames(string path, string directory, bool expected)
    {
        Assert.Equal(expected, SailPath.Parse(path).IsWithin(SailPath.Parse(directory)));
    }
}
