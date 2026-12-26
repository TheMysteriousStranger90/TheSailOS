namespace TheSailOS.Core.Applications.Highlighting;

/// <summary>Finds the parts of a text that get a colour, line by line.</summary>
public abstract class Highlighter
{
    /// <summary>The state before the first line.</summary>
    public const int Start = 0;

    private static readonly CodeHighlighter s_shell = new(new LanguageRules
    {
        Keywords = ["if", "then", "elif", "else", "fi", "for", "in", "while", "do", "done", "true", "false", "break", "continue", "exit", "set", "unset", "alias", "source", "run", "test", "echo"],
        LineComment = "#",
        Quotes = "\"'",
        VariableMark = '$',
    });

    private static readonly CodeHighlighter s_csharp = new(new LanguageRules
    {
        Keywords =
        [
            "abstract", "as", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal",
            "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "field", "finally", "fixed", "float", "for", "foreach",
            "get", "if", "implicit", "in", "init", "int", "interface", "internal", "is", "lock", "long", "nameof", "namespace", "new", "not", "null", "object",
            "operator", "or", "out", "override", "params", "partial", "private", "protected", "public", "readonly", "record", "ref", "required", "return",
            "sbyte", "sealed", "set", "short", "sizeof", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong",
            "unchecked", "unsafe", "ushort", "using", "var", "virtual", "void", "volatile", "when", "where", "while", "with", "yield",
        ],
        LineComment = "//",
        BlockComment = ("/*", "*/"),
        Quotes = "\"'",
    });

    private static readonly CodeHighlighter s_script = new(new LanguageRules
    {
        Keywords =
        [
            "async", "await", "break", "case", "catch", "class", "const", "continue", "default", "delete", "do", "else", "export", "extends", "false", "finally",
            "for", "function", "if", "import", "in", "instanceof", "let", "new", "null", "of", "return", "static", "super", "switch", "this", "throw", "true",
            "try", "typeof", "undefined", "var", "void", "while", "yield",
        ],
        LineComment = "//",
        BlockComment = ("/*", "*/"),
        Quotes = "\"'`",
    });

    private static readonly CodeHighlighter s_python = new(new LanguageRules
    {
        Keywords =
        [
            "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif", "else", "except", "finally",
            "for", "from", "global", "if", "import", "in", "is", "lambda", "nonlocal", "not", "or", "pass", "raise", "return", "try", "while", "with", "yield",
        ],
        LineComment = "#",
        Quotes = "\"'",
    });

    private static readonly CodeHighlighter s_lua = new(new LanguageRules
    {
        Keywords =
        [
            "and", "break", "do", "else", "elseif", "end", "false", "for", "function", "goto", "if", "in", "local", "nil", "not", "or", "repeat", "return",
            "then", "true", "until", "while",
        ],
        LineComment = "--",
        BlockComment = ("--[[", "]]"),
        Quotes = "\"'",
    });

    private static readonly CodeHighlighter s_json = new(new LanguageRules { Keywords = ["true", "false", "null"], Quotes = "\"", ColonMakesName = true });

    private static readonly CodeHighlighter s_css = new(new LanguageRules { Keywords = [], BlockComment = ("/*", "*/"), Quotes = "\"'", ColonMakesName = true });

    /// <summary>The one for a file, or <see langword="null"/> if its lines have no colours.</summary>
    public static Highlighter? ForFile(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Path.GetExtension(name).ToUpperInvariant() switch
        {
            ".SAIL" or ".SH" or ".PROFILE" => s_shell,
            ".CS" => s_csharp,
            ".JS" or ".TS" => s_script,
            ".PY" => s_python,
            ".LUA" => s_lua,
            ".JSON" => s_json,
            ".CSS" => s_css,
            ".XML" or ".AXAML" or ".XAML" or ".HTML" or ".HTM" or ".SVG" or ".CSPROJ" or ".PROPS" or ".SLNX" => MarkupHighlighter.Instance,
            ".MD" => MarkdownHighlighter.Instance,
            ".INI" or ".CONF" or ".CFG" or ".DESKTOP" or ".ALIASES" or ".TOML" or ".YML" or ".YAML" => SettingsHighlighter.Instance,
            _ => null,
        };
    }

    /// <param name="line">One line without its end.</param>
    /// <param name="state">What the line before has left open.</param>
    /// <param name="tokens">Gets the parts, from left to right.</param>
    /// <returns>The state for the next line.</returns>
    public abstract int Highlight(string line, int state, ICollection<Token> tokens);
}
