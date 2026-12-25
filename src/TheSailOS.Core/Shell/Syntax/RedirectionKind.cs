namespace TheSailOS.Core.Shell.Syntax;

internal enum RedirectionKind
{
    /// <summary><c>&lt;</c></summary>
    Input,

    /// <summary><c>&gt;</c></summary>
    Output,

    /// <summary><c>&gt;&gt;</c></summary>
    AppendOutput,

    /// <summary><c>2&gt;</c></summary>
    Error,

    /// <summary><c>2&gt;&gt;</c></summary>
    AppendError,

    /// <summary><c>2&gt;&amp;1</c></summary>
    ErrorToOutput,
}
