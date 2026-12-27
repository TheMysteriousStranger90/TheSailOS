using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class ShellLanguageTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Theory]
    [InlineData("echo a   b\tc", "a b c\n")]
    [InlineData("echo 'a  b' \"c  d\" e\\ f", "a  b c  d e f\n")]
    [InlineData("echo \"\" x", " x\n")]
    [InlineData("echo pre\"mid dle\"post", "premid dlepost\n")]
    [InlineData("echo \"it's\" 'say \"hi\"' \"\\\"q\\\"\"", "it's say \"hi\" \"q\"\n")]
    [InlineData("echo привет", "привет\n")]
    [InlineData("echo a # a comment", "a\n")]
    [InlineData("echo a#b", "a#b\n")]
    [InlineData("echo one; echo two", "one\ntwo\n")]
    [InlineData("echo one && echo two", "one\ntwo\n")]
    [InlineData("false && echo no; echo $?", "1\n")]
    [InlineData("false || echo yes", "yes\n")]
    [InlineData("true || echo no && echo yes", "yes\n")]
    [InlineData("echo done if then", "done if then\n")]
    [InlineData("echo 2 3", "2 3\n")]
    public void Execute_QuotesAndOperators_PrintsTheExpectedText(string line, string expected) => Prints(expected, line);

    [Theory]
    [InlineData("name=World; echo \"Hello $name\"", "Hello World\n")]
    [InlineData("name=a; echo '$name' \\$name ${name}b $nameb.", "$name $name ab .\n")]
    [InlineData("list='a  b'; echo $list \"$list\"", "a b a  b\n")]
    [InlineData("x=1 echo $x-", "-\n")]
    [InlineData("x=; echo [$x]", "[]\n")]
    [InlineData("echo $USER $HOME $PWD", "anna /Home/anna /Home/anna\n")]
    [InlineData("echo costs 5$", "costs 5$\n")]
    [InlineData("echo $(echo a; echo b)", "a b\n")]
    [InlineData("echo \"$(echo a; echo b)\"", "a\nb\n")]
    [InlineData("x=1; y=$(x=2; echo $x); echo $x $y", "1 2\n")]
    [InlineData("echo $(echo $(echo deep))", "deep\n")]
    [InlineData("n=4; echo $((n * (2 + 3) - 1)) $((7 / 2)) $((7 % 4)) $((2 > 1 && 1 == 1))", "19 3 3 1\n")]
    [InlineData("echo $((1 - -1)) $((!5)) $((undefined + 1))", "2 0 1\n")]
    public void Execute_VariablesAndSubstitutions_PrintsTheExpectedText(string line, string expected) => Prints(expected, line);

    [Theory]
    [InlineData("for i in 1 2 3; do echo -n $i; done", "123")]
    [InlineData("i=0; while test $i -lt 3; do i=$((i + 1)); echo -n $i; done", "123")]
    [InlineData("for i in 1 2 3 4; do if [ $i = 2 ]; then continue; fi; if [ $i = 4 ]; then break; fi; echo -n $i; done", "13")]
    [InlineData("for a in 1 2; do for b in x y z; do if [ $b = y ]; then break; fi; echo -n $a$b; done; done", "1x2x")]
    [InlineData("if false; then echo a; elif true; then echo b; else echo c; fi", "b\n")]
    [InlineData("if false\nthen echo a\nelse\n  echo c\nfi", "c\n")]
    [InlineData("for i in b a; do echo $i; done | sort", "a\nb\n")]
    [InlineData("for i in; do echo $i; done; echo end", "end\n")]
    [InlineData("seq 3 | while ask n; do echo -n \"<$n>\"; done", "<1><2><3>")]
    [InlineData("echo a > /dev/null; cat nothing 2> /dev/null; cat < /dev/null; echo b", "b\n")]
    public void Execute_Loops_PrintsTheExpectedText(string line, string expected) => Prints(expected, line);

    [Fact]
    public void Redirections_ReadWriteAndAppend()
    {
        Prints("", "echo b > list; echo a >> list; echo c >> list");
        Prints("b\na\nc\n", "read list");
        Prints("a\nb\nc\n", "sort < list");
        Prints("", "sort list > list");
        Prints("a\nb\nc\n", "cat list");
        Prints("", "read missing 2> errors");
        Prints("1\n", "grep -c missing errors");
        Prints("1\n", "read missing 2>&1 | wc -l");
        Prints("x\n", "echo x | tee one two > three; cat three");
        Prints("x\nx\n", "cat one two");
    }

    [Fact]
    public void Redirection_ToAForbiddenFile_DoesNotRunTheCommand()
    {
        Assert.Equal(ExitCode.Denied, _shell.Execute("create ran > /System/users.db"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("create ran >> /Home/root/x"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("test -e ran"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("cat < /System/users.db"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("echo x | tee /System/x"));
    }

    [Fact]
    public void Patterns_FindFilesButNotHiddenOrQuotedOnes()
    {
        _shell.Execute("mkdir box; create a.txt b.TXT c.log .hidden.txt box/d.txt 'with space.txt'");

        Prints("a.txt b.TXT with space.txt\n", "echo *.txt");
        Prints("a.txt\n", "echo ?.txt | cut -d ' ' -f 1");
        Prints("box/d.txt\n", "echo */d*");
        Prints("~/box/d.txt\n", "echo ~/bo?/*.txt");
        Prints("*.txt *.txt *.none\n", "echo '*.txt' \\*.txt *.none");
        Prints("/System/*\n", "echo /System/*");
        Prints("3\n", "n=0; for f in *.txt; do n=$((n + 1)); done; echo $n");
        Prints("", "delete *.txt; ls -1 *.none 2> /Home/anna/e; test -e c.log");
        Prints("c.log\ne\n", "ls -1 | grep -v /; ", ignore: "Documents\nDownloads\nbox\n");
    }

    [Theory]
    [InlineData("echo \"open")]
    [InlineData("echo 'open")]
    [InlineData("echo open\\")]
    [InlineData("echo a |")]
    [InlineData("echo a &&")]
    [InlineData("if true")]
    [InlineData("if true; then echo a")]
    [InlineData("for i in a b")]
    [InlineData("while true; do")]
    [InlineData("echo $(echo a")]
    [InlineData("echo $((1 + 2")]
    [InlineData("echo ${name")]
    [InlineData("echo >")]
    [InlineData("| a")]
    [InlineData("a | | b")]
    [InlineData("a ;; & b")]
    [InlineData("fi")]
    [InlineData("echo )")]
    [InlineData("if ; then echo; fi")]
    [InlineData("echo ${a b}")]
    public void Execute_InvalidSyntax_RunsNothing(string line)
    {
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute(line));
        Assert.NotEmpty(_shell.Error);
        Assert.Empty(_shell.Output);
    }

    [Theory]
    [InlineData("echo $((1 / 0))")]
    [InlineData("echo $((9223372036854775807 + 1))")]
    [InlineData("echo $((-9223372036854775807 - 2))")]
    [InlineData("echo $((1 +))")]
    [InlineData("x=abc; echo $((x))")]
    [InlineData("echo a > one two > $(echo b c)")]
    public void Execute_SubstitutionFails_ReportsItAndGoesOn(string line)
    {
        Assert.Equal(ExitCode.Failure, _shell.Execute(line));
        Assert.NotEmpty(_shell.Error);
        Prints("still here\n", "echo still here");
    }

    [Fact]
    public void Execute_ExtremeNesting_IsRefused()
    {
        string deep = string.Concat(Enumerable.Repeat("$(echo ", 5000)) + new string(')', 5000);

        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("echo " + deep));
        Assert.Equal(ExitCode.Failure, _shell.Execute($"echo $(({new string('(', 5000)}1{new string(')', 5000)}))"));
    }

    [Fact]
    public void Execute_Interrupted_StopsAnEndlessLoop()
    {
        int checks = 0;
        ShellTerminal terminal = _shell.Terminal with { IsInterrupted = () => ++checks > 100 };

        int exitCode = _shell.Interpreter.Execute("while true; do x=1; done; echo no", terminal, _shell.Session!);

        Assert.Equal(ExitCode.Interrupted, exitCode);
        Assert.DoesNotContain("no", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_EndlessOutput_IsLimited()
    {
        Assert.Equal(ExitCode.Failure, _shell.Execute("seq 2000000000 | wc -l; false"));
        Assert.Contains("too long", _shell.Error, StringComparison.Ordinal);
    }

    private void Prints(string expected, string line, string ignore = "")
    {
        _shell.Execute(line);

        Assert.Empty(_shell.Error);
        string output = _shell.Output;
        foreach (string name in ignore.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            output = output.Replace(name + "\n", "", StringComparison.Ordinal);
        }

        Assert.Equal(expected, output);
    }
}
