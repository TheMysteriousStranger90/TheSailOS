using System.Runtime.CompilerServices;

namespace TheSailOS.Core.Shell.Syntax;

/// <summary>
/// Turns text into a tree. The language is a small part of the Unix shell: commands, pipes, redirections,
/// <c>&amp;&amp; || ; &amp;</c>, <c>if</c>, <c>for</c>, <c>while</c>, variables and substitutions.
/// This half knows the grammar; <c>ShellParser.Words.cs</c> reads words.
/// </summary>
internal sealed partial class ShellParser
{
    /// <summary>Deeper nesting is refused: a thread of the kernel has no guard at the end of its stack.</summary>
    private const int MaximumDepth = 40;

    private static readonly string[] s_closingWords = ["then", "elif", "else", "fi", "do", "done"];

    private readonly string _text;
    private int _position;
    private int _depth;

    private ShellParser(string text) => _text = text;

    /// <exception cref="ShellSyntaxException">The text is not valid, or not finished yet.</exception>
    public static ListNode Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var parser = new ShellParser(text.Replace("\r\n", "\n", StringComparison.Ordinal));
        ListNode list = parser.ParseList();
        return parser.IsAtEnd ? list : throw parser.Unexpected();
    }

    private ListNode ParseList()
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (++_depth > MaximumDepth)
        {
            throw Error("The commands are nested too deeply.");
        }

        var items = new List<ListItem>();
        SkipSeparators();
        while (!IsAtEnd && Current != ')' && !(PeekKeyword() is { } word && s_closingWords.Contains(word)))
        {
            int start = _position;
            ShellNode node = ParseConditional();
            string text = _text[start.._position].Trim();

            bool isBackground = TryTake('&');
            items.Add(new ListItem(node, isBackground, text));
            if (!isBackground && !IsAtEnd && Current is not (';' or '\n' or ')'))
            {
                throw Unexpected();
            }

            if (!isBackground && !IsAtEnd && Current == ';')
            {
                _position++;
            }

            SkipSeparators();
        }

        _depth--;
        return new ListNode(items);
    }

    private ShellNode ParseConditional()
    {
        ShellNode node = ParsePipeline();
        while (true)
        {
            bool isAnd = TryTake("&&");
            if (!isAnd && !TryTake("||"))
            {
                return node;
            }

            SkipLineEnds();
            node = new ConditionalNode(node, ParsePipeline(), isAnd);
        }
    }

    private ShellNode ParsePipeline()
    {
        var stages = new List<ShellNode> { ParseStage() };
        while (!Matches("||") && TryTake('|'))
        {
            SkipLineEnds();
            stages.Add(ParseStage());
        }

        return stages.Count == 1 ? stages[0] : new PipelineNode(stages);
    }

    private ShellNode ParseStage()
    {
        SkipSpaces();
        if (IsAtEnd)
        {
            throw Incomplete("A command is missing at the end.");
        }

        var redirections = new List<Redirection>();
        ShellNode node = PeekKeyword() switch
        {
            "if" => ParseIf(),
            "for" => ParseFor(),
            "while" => ParseWhile(),
            _ => ParseCommand(redirections),
        };

        while (TryParseRedirection() is { } redirection)
        {
            redirections.Add(redirection);
        }

        return redirections.Count == 0 ? node : new RedirectedNode(node, redirections);
    }

    private CommandNode ParseCommand(List<Redirection> redirections)
    {
        var assignments = new List<Assignment>();
        var words = new List<ShellWord>();

        while (true)
        {
            if (TryParseRedirection() is { } redirection)
            {
                redirections.Add(redirection);
            }
            else if (words.Count == 0 && TryTakeAssignmentName() is { } name)
            {
                // In "name= command" the next word is not the value.
                bool hasValue = !IsAtEnd && !EndsWord(Current);
                assignments.Add(new Assignment(name, hasValue ? TryParseWord()! : new ShellWord([])));
            }
            else if (TryParseWord() is { } word)
            {
                words.Add(word);
            }
            else
            {
                break;
            }
        }

        return assignments.Count + words.Count + redirections.Count > 0
            ? new CommandNode(assignments, words)
            : throw Unexpected();
    }

    private IfNode ParseIf()
    {
        var branches = new List<IfBranch>();
        Expect("if");
        do
        {
            ListNode condition = ParseList();
            Expect("then");
            branches.Add(new IfBranch(Require(condition), Require(ParseList())));
        }
        while (TryTakeKeyword("elif"));

        ListNode? otherwise = TryTakeKeyword("else") ? Require(ParseList()) : null;
        Expect("fi");
        return new IfNode(branches, otherwise);
    }

    private ForNode ParseFor()
    {
        Expect("for");
        if (TryParseWord()?.PlainText is not { } name || !IsName(name))
        {
            throw IsAtEnd ? Incomplete("for needs a variable name.") : Error("for needs a variable name.");
        }

        Expect("in");
        var words = new List<ShellWord>();
        while (TryParseWord() is { } word)
        {
            words.Add(word);
        }

        return new ForNode(name, words, ParseLoopBody());
    }

    private WhileNode ParseWhile()
    {
        Expect("while");
        return new WhileNode(Require(ParseList()), ParseLoopBody());
    }

    private ListNode ParseLoopBody()
    {
        SkipSeparators();
        Expect("do");
        ListNode body = Require(ParseList());
        Expect("done");
        return body;
    }

    private ListNode Require(ListNode list) =>
        list.Items.Count > 0 ? list : throw (IsAtEnd ? Incomplete("A command is missing.") : Error("A command is missing."));

    private void Expect(string keyword)
    {
        if (!TryTakeKeyword(keyword))
        {
            throw IsAtEnd ? Incomplete($"'{keyword}' is missing.") : Error($"'{keyword}' is missing.");
        }
    }

    private bool TryTakeKeyword(string keyword)
    {
        if (PeekKeyword() != keyword)
        {
            return false;
        }

        _position += keyword.Length;
        return true;
    }

    private Redirection? TryParseRedirection()
    {
        SkipSpaces();
        if (TryTake("2>&1"))
        {
            return new Redirection(RedirectionKind.ErrorToOutput, new ShellWord([]));
        }

        RedirectionKind kind;
        if (TryTake("2>>"))
        {
            kind = RedirectionKind.AppendError;
        }
        else if (TryTake("2>"))
        {
            kind = RedirectionKind.Error;
        }
        else if (TryTake(">>"))
        {
            kind = RedirectionKind.AppendOutput;
        }
        else if (TryTake('>'))
        {
            kind = RedirectionKind.Output;
        }
        else if (TryTake('<'))
        {
            kind = RedirectionKind.Input;
        }
        else
        {
            return null;
        }

        return new Redirection(kind, TryParseWord() ?? throw (IsAtEnd ? Incomplete("A file name is missing.") : Unexpected()));
    }
}
