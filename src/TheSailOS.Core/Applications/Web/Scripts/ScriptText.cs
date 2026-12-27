using System.Runtime.CompilerServices;
using Acornima.Ast;
using Jint;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// Reads scripts. The engine is recursive, and a stack of the kernel has no guard page: a script that is nested too deeply
/// would not end the script but the system. So it is refused before it runs.
/// </summary>
internal static class ScriptText
{
    /// <summary>A sum of a thousand numbers is a thousand deep. In the kernel 3000 were too much.</summary>
    private const int MaximumDepth = 900;

    /// <summary>Leaves less of the stack to the reading, so that running what was read has enough.</summary>
    private const int Reserve = 128 * 1024;

    private static readonly TimeSpan s_mostForExpression = TimeSpan.FromSeconds(1);

    public static ScriptParsingOptions Options { get; } = new() { RegexTimeout = s_mostForExpression };

    /// <exception cref="ScriptPreparationException">It is no script, or none for this system.</exception>
    public static Prepared<Script> Read(string text, string source)
    {
        Prepared<Script> script = ReadWithLessStack(() => Engine.PrepareScript(text, source, strict: false, new ScriptPreparationOptions { ParsingOptions = Options }));
        Check(script.Program);
        return script;
    }

    /// <exception cref="ScriptPreparationException">It is no script, or none for this system.</exception>
    public static Prepared<Module> ReadModule(string text, string source)
    {
        Prepared<Module> module = ReadWithLessStack(() => Engine.PrepareModule(text, source, new ModulePreparationOptions { ParsingOptions = new ModuleParsingOptions { RegexTimeout = s_mostForExpression } }));
        Check(module.Program);
        return module;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T ReadWithLessStack<T>(Func<T> read)
    {
        Span<byte> reserve = stackalloc byte[Reserve];
        reserve[^1] = 1;
        T result = read();
        GC.KeepAlive(reserve[^1]);
        return result;
    }

    private static void Check(Node? program)
    {
        var waiting = new Stack<(Node Node, int Depth)>();
        waiting.Push((program!, 1));
        while (waiting.TryPop(out var next))
        {
            if (next.Depth > MaximumDepth)
            {
                throw new ScriptPreparationException("The script is nested too deeply.", null);
            }

            if (next.Node is BigIntLiteral)
            {
                // One line can calculate with such numbers for hours, and nothing could stop it.
                throw new ScriptPreparationException("Numbers of any length are not supported.", null);
            }

            foreach (Node? child in next.Node.ChildNodes)
            {
                if (child is not null)
                {
                    waiting.Push((child, next.Depth + 1));
                }
            }
        }
    }
}
