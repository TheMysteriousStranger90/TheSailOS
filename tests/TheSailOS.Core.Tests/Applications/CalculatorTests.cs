using TheSailOS.Core.Applications;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Applications;

public sealed class CalculatorTests
{
    [Theory]
    [InlineData("1 + 2 * 3", "7")]
    [InlineData("(1 + 2) * 3", "9")]
    [InlineData("10 - 4 - 3", "3")]
    [InlineData("2 ^ 3 ^ 2", "512")]
    [InlineData("-2 ^ 2", "-4")]
    [InlineData("2 ^ -1", "0.5")]
    [InlineData("7 % 4 + 1.5", "4.5")]
    [InlineData("--3", "3")]
    [InlineData("sqrt(16) + ABS(-2)", "6")]
    [InlineData("round(2 * pi)", "6")]
    [InlineData("0.1 + 0.2", "0.3")]
    [InlineData(".5 * 4", "2")]
    public void Evaluate_Expression_GivesTheResult(string expression, string expected)
    {
        Assert.Equal(expected, Calculator.Format(Calculator.Evaluate(expression)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1 +")]
    [InlineData("1 2")]
    [InlineData("(1")]
    [InlineData("1)")]
    [InlineData("1 / 0")]
    [InlineData("5 % 0")]
    [InlineData("sqrt(-1)")]
    [InlineData("sqrt 4")]
    [InlineData("foo(1)")]
    [InlineData("1..2")]
    [InlineData("10 ^ 1000")]
    public void Evaluate_NotAnExpression_Throws(string expression)
    {
        Assert.Throws<FormatException>(() => Calculator.Evaluate(expression));
    }

    [Theory]
    [InlineData('(')]
    [InlineData('^')]
    public void Evaluate_ExtremeNesting_IsRefused(char sign)
    {
        string text = sign == '(' ? new string('(', 100_000) : string.Concat(Enumerable.Repeat("1^", 100_000));

        Assert.Throws<FormatException>(() => Calculator.Evaluate(text));
    }

    [Fact]
    public void Command_WithoutArguments_GoesOnAfterAMistake()
    {
        using ShellHarness shell = new ShellHarness().LogInAs("anna");

        Assert.Equal(ExitCode.Success, shell.Execute("calc", "1 +", "2 * 21", ""));

        Assert.Contains("42\n", shell.Output, StringComparison.Ordinal);
        Assert.Contains("not finished", shell.Error, StringComparison.Ordinal);
    }
}
