using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class CommandLineTokenizerTests
{
    [Theory]
    [InlineData("", new string[0])]
    [InlineData("   \t ", new string[0])]
    [InlineData("help", new[] { "help" })]
    [InlineData("  copy   a.txt\tb.txt ", new[] { "copy", "a.txt", "b.txt" })]
    [InlineData("read \"my file.txt\"", new[] { "read", "my file.txt" })]
    [InlineData("read 'my file.txt'", new[] { "read", "my file.txt" })]
    [InlineData("echo pre\"mid dle\"post", new[] { "echo", "premid dlepost" })]
    [InlineData("echo \"\"", new[] { "echo", "" })]
    [InlineData("echo my\\ file", new[] { "echo", "my file" })]
    [InlineData("echo \"say \\\"hi\\\"\"", new[] { "echo", "say \"hi\"" })]
    [InlineData("echo 'no \\escape'", new[] { "echo", "no \\escape" })]
    [InlineData("echo \"it's\"", new[] { "echo", "it's" })]
    [InlineData("echo привет", new[] { "echo", "привет" })]
    public void TryTokenize_ValidLine_SplitsIntoTokens(string line, string[] expected)
    {
        bool success = CommandLineTokenizer.TryTokenize(line, out IReadOnlyList<string> tokens, out string? error);

        Assert.True(success);
        Assert.Null(error);
        Assert.Equal(expected, tokens);
    }

    [Theory]
    [InlineData("echo \"open", "\"")]
    [InlineData("echo 'open", "'")]
    [InlineData("echo open\\", "\\")]
    public void TryTokenize_UnfinishedLine_ReportsWhatIsMissing(string line, string mentioned)
    {
        bool success = CommandLineTokenizer.TryTokenize(line, out IReadOnlyList<string> tokens, out string? error);

        Assert.False(success);
        Assert.Empty(tokens);
        Assert.Contains(mentioned, error, StringComparison.Ordinal);
    }
}
