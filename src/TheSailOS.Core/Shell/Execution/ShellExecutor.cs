using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using TheSailOS.Core.Shell.Syntax;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Execution;

/// <summary>
/// Runs a parsed script. The stages of a pipeline run one after another, each into a buffer: the file system
/// allows one thread at a time anyway. <c>ShellExecutor.Words.cs</c> turns words into arguments.
/// </summary>
internal sealed partial class ShellExecutor(
    CommandInterpreter interpreter, CommandRegistry registry, FileService files, ShellSession session, ShellFrame frame)
{
    /// <summary>Takes everything and is always empty. It is no file: scripts write what nobody needs there.</summary>
    private const string NullDevice = "/dev/null";

    /// <summary>The aliases being replaced right now, so that <c>alias ls='ls -a'</c> does not go on forever.</summary>
    private readonly HashSet<string> _activeAliases = new(StringComparer.OrdinalIgnoreCase);

    public int Run(ShellNode node, ShellTerminal terminal)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();

        return node switch
        {
            ListNode list => RunList(list, terminal),
            ConditionalNode conditional => RunConditional(conditional, terminal),
            PipelineNode pipeline => RunPipeline(pipeline, terminal),
            RedirectedNode redirected => RunRedirected(redirected, terminal),
            IfNode choice => RunIf(choice, terminal),
            ForNode loop => RunFor(loop, terminal),
            WhileNode loop => RunWhile(loop, terminal),
            CommandNode command => session.LastExitCode = RunCommand(command, terminal),
            _ => throw new InvalidOperationException($"{node.GetType().Name} cannot be run."),
        };
    }

    private int RunList(ListNode list, ShellTerminal terminal)
    {
        int exitCode = ExitCode.Success;
        foreach (ListItem item in list.Items)
        {
            if (item.IsBackground)
            {
                ShellJob job = session.Jobs.Start(item.Text, session, interpreter, item.Node, frame);
                (terminal.IsInteractive ? terminal.Output : terminal.Error).WriteLine($"[{job.Id}] {job.Text}");
                session.LastExitCode = exitCode = ExitCode.Success;
            }
            else
            {
                exitCode = Run(item.Node, terminal);
            }

            if (ShouldStop())
            {
                break;
            }
        }

        return exitCode;
    }

    private int RunConditional(ConditionalNode conditional, ShellTerminal terminal)
    {
        int exitCode = Run(conditional.Left, terminal);
        return !ShouldStop() && exitCode == ExitCode.Success == conditional.RunsAfterSuccess
            ? Run(conditional.Right, terminal)
            : exitCode;
    }

    private int RunPipeline(PipelineNode pipeline, ShellTerminal terminal)
    {
        TextReader? input = terminal.Input;
        for (int i = 0; i < pipeline.Stages.Count - 1; i++)
        {
            using var buffer = new OutputBuffer();
            Run(pipeline.Stages[i], terminal with { Input = input, Output = buffer, IsInteractive = false });
            if (ShouldStop())
            {
                return session.LastExitCode;
            }

            input = new StringReader(buffer.ToString());
        }

        return Run(pipeline.Stages[^1], terminal with { Input = input });
    }

    private int RunIf(IfNode choice, ShellTerminal terminal)
    {
        foreach (IfBranch branch in choice.Branches)
        {
            int exitCode = Run(branch.Condition, terminal);
            if (ShouldStop())
            {
                return exitCode;
            }

            if (exitCode == ExitCode.Success)
            {
                return Run(branch.Body, terminal);
            }
        }

        return choice.Otherwise is null ? session.LastExitCode = ExitCode.Success : Run(choice.Otherwise, terminal);
    }

    private int RunFor(ForNode loop, ShellTerminal terminal)
    {
        if (!TryPrepare(() => ExpandAll(loop.Words, terminal), terminal, out List<string>? values, out int exitCode))
        {
            return session.LastExitCode = exitCode;
        }

        frame.LoopDepth++;
        foreach (string value in values)
        {
            session.Variables[loop.Variable] = value;
            exitCode = Run(loop.Body, terminal);
            if (LeavesLoop())
            {
                break;
            }
        }

        frame.LoopDepth--;
        return exitCode;
    }

    private int RunWhile(WhileNode loop, ShellTerminal terminal)
    {
        int exitCode = ExitCode.Success;
        frame.LoopDepth++;
        while (Run(loop.Condition, terminal) == ExitCode.Success && !LeavesLoop())
        {
            exitCode = Run(loop.Body, terminal);
            if (LeavesLoop())
            {
                break;
            }
        }

        frame.LoopDepth--;
        return session.LastExitCode = exitCode;
    }

    private int RunRedirected(RedirectedNode redirected, ShellTerminal terminal)
    {
        var writers = new List<(SailPath Path, OutputBuffer Buffer, bool IsAppending)>();
        if (!TryPrepare(() => Redirect(redirected.Redirections, terminal, writers), terminal, out ShellTerminal? target, out int exitCode))
        {
            return session.LastExitCode = exitCode;
        }

        exitCode = Run(redirected.Node, target);

        // The files are written at the end, so "sort list > list" reads the old contents.
        foreach ((SailPath path, OutputBuffer buffer, bool isAppending) in writers)
        {
            bool isWritten = TryPrepare(
                () =>
                {
                    byte[] contents = Encoding.UTF8.GetBytes(buffer.ToString());
                    if (isAppending)
                    {
                        files.Append(session.Identity, path, contents);
                    }
                    else
                    {
                        files.WriteAllBytes(session.Identity, path, contents);
                    }

                    return path;
                },
                terminal,
                out _,
                out int failure);
            if (!isWritten)
            {
                session.LastExitCode = exitCode = failure;
            }
        }

        return exitCode;
    }

    private ShellTerminal Redirect(
        IReadOnlyList<Redirection> redirections, ShellTerminal terminal, List<(SailPath Path, OutputBuffer Buffer, bool IsAppending)> writers)
    {
        foreach (Redirection redirection in redirections)
        {
            if (redirection.Kind == RedirectionKind.ErrorToOutput)
            {
                terminal = terminal with { Error = terminal.Output };
                continue;
            }

            List<string> names = ExpandAll([redirection.Target], terminal);
            SailPath path = names is [var name]
                ? session.Resolve(name)
                : throw new ShellException($"A redirection needs one file, not {names.Count}.");
            if (path.Value == NullDevice)
            {
                terminal = redirection.Kind switch
                {
                    RedirectionKind.Input => terminal with { Input = TextReader.Null },
                    RedirectionKind.Error or RedirectionKind.AppendError => terminal with { Error = TextWriter.Null },
                    _ => terminal with { Output = TextWriter.Null, IsInteractive = false },
                };
                continue;
            }

            if (redirection.Kind == RedirectionKind.Input)
            {
                string text = Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, path));
                terminal = terminal with { Input = new StringReader(text) };
                continue;
            }

            // Fails before the command runs, not after.
            files.RequireWritable(session.Identity, path);
            var buffer = new OutputBuffer();
            bool isError = redirection.Kind is RedirectionKind.Error or RedirectionKind.AppendError;
            writers.Add((path, buffer, redirection.Kind is RedirectionKind.AppendOutput or RedirectionKind.AppendError));
            terminal = isError
                ? terminal with { Error = buffer }
                : terminal with { Output = buffer, IsInteractive = false };
        }

        return terminal;
    }

    private int RunCommand(CommandNode node, ShellTerminal terminal)
    {
        terminal.ThrowIfInterrupted();
        if (ReplaceAlias(node) is { } alias)
        {
            string name = node.Words[0].PlainText!;
            _activeAliases.Add(name);
            try
            {
                return Run(alias, terminal);
            }
            finally
            {
                _activeAliases.Remove(name);
            }
        }

        if (!TryPrepare(() => ExpandAll(node.Words, terminal), terminal, out List<string>? words, out int exitCode)
            || !TryPrepare(() => ExpandAssignments(node.Assignments, terminal), terminal, out List<(string Name, string Value)>? assignments, out exitCode))
        {
            return exitCode;
        }

        if (words.Count == 0)
        {
            Assign(assignments);
            return ExitCode.Success;
        }

        // "name=value command" sets the variable for this command only.
        var previous = assignments.Select(assignment => (assignment.Name, Value: session.Variables.GetValueOrDefault(assignment.Name))).ToList();
        Assign(assignments);
        exitCode = Start(words, terminal);
        foreach ((string name, string? value) in previous)
        {
            if (value is null)
            {
                session.Variables.Remove(name);
            }
            else
            {
                session.Variables[name] = value;
            }
        }

        return exitCode;
    }

    private int Start(List<string> words, ShellTerminal terminal)
    {
        string name = words[0];
        TextWriter error = terminal.Error;
        if (!registry.TryGet(name, out IShellCommand? command) && (command = interpreter.FindOther?.Invoke(session, name)) is null)
        {
            if (name.Contains('/', StringComparison.Ordinal) || name.EndsWith(".sail", StringComparison.OrdinalIgnoreCase))
            {
                return TryPrepare(() => new Box(interpreter.RunScript(name, [.. words.Skip(1)], terminal, session, frame, mustBeExecutable: true)), terminal, out Box? result, out int failure)
                    ? result.Value
                    : failure;
            }

            string? similar = registry.FindSimilar(name);
            error.WriteLine(similar is null
                ? $"Unknown command: {name}. Type 'help' for the list."
                : $"Unknown command: {name}. Did you mean '{similar}'?");
            return ExitCode.CommandNotFound;
        }

        if (command.RequiresAdministrator && !session.Identity.IsAdministrator)
        {
            error.WriteLine($"{command.Name}: only an administrator can do this");
            return ExitCode.Denied;
        }

        if (command.RequiresPresence && session.IsAway && !session.Identity.IsAdministrator)
        {
            error.WriteLine($"{command.Name}: only an administrator can do this from somewhere else");
            return ExitCode.Denied;
        }

        if (command.RequiresScreen && (!terminal.IsInteractive || terminal.Screen is null))
        {
            error.WriteLine($"{command.Name}: needs the screen, so it cannot run in a pipe, a redirection or the background");
            return ExitCode.Failure;
        }

        var context = new CommandContext([.. words.Skip(1)], terminal, session, frame);
        int exitCode = Execute(command, context);
        if (exitCode == ExitCode.InvalidUsage)
        {
            error.WriteLine($"Usage: {command.Usage}");
            frame.MayContainPassword |= command.AsksForPassword && words.Count > 1;
        }

        return exitCode;
    }

    private static int Execute(IShellCommand command, CommandContext context)
    {
        try
        {
            return command.Execute(context);
        }
        catch (UnauthorizedAccessException exception)
        {
            context.Error.WriteLine($"{command.Name}: {exception.Message}");
            return ExitCode.Denied;
        }
#pragma warning disable CA1031 // The outermost boundary: a failing command must not take the kernel down.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            context.Error.WriteLine($"{command.Name}: {exception.Message}");
            return ExitCode.Failure;
        }
    }

    /// <summary>Does something the shell itself is responsible for and reports the expected failures.</summary>
    private static bool TryPrepare<T>(Func<T> action, ShellTerminal terminal, [NotNullWhen(true)] out T? result, out int exitCode)
        where T : class
    {
        try
        {
            result = action();
            exitCode = ExitCode.Success;
            return true;
        }
        catch (Exception exception) when (exception is ShellException or IOException or ArgumentException or UnauthorizedAccessException or InvalidDataException)
        {
            terminal.Error.WriteLine(exception.Message);
            result = null;
            exitCode = exception is UnauthorizedAccessException ? ExitCode.Denied : ExitCode.Failure;
            return false;
        }
    }

    /// <summary>Puts the text of an alias in the place of the first word.</summary>
    private ShellNode? ReplaceAlias(CommandNode node)
    {
        if (node.Words.Count == 0
            || node.Words[0].PlainText is not { } name
            || _activeAliases.Contains(name)
            || !session.Aliases.TryGetValue(name, out string? text))
        {
            return null;
        }

        return Append(ShellParser.Parse(text), node.Assignments, [.. node.Words.Skip(1)]);
    }

    /// <summary>Adds arguments to the last command, as if they had been typed after the text of the alias.</summary>
    private static ShellNode Append(ShellNode node, IReadOnlyList<Assignment> assignments, IReadOnlyList<ShellWord> words) => node switch
    {
        CommandNode command => new CommandNode([.. assignments, .. command.Assignments], [.. command.Words, .. words]),
        ListNode list => new ListNode([.. list.Items.SkipLast(1), list.Items[^1] with { Node = Append(list.Items[^1].Node, assignments, words) }]),
        ConditionalNode conditional => conditional with { Right = Append(conditional.Right, assignments, words) },
        PipelineNode pipeline => new PipelineNode([.. pipeline.Stages.SkipLast(1), Append(pipeline.Stages[^1], assignments, words)]),
        RedirectedNode redirected => redirected with { Node = Append(redirected.Node, assignments, words) },
        _ => node,
    };

    private void Assign(List<(string Name, string Value)> assignments)
    {
        foreach ((string name, string value) in assignments)
        {
            session.Variables[name] = value;
        }
    }

    private bool ShouldStop()
    {
        if (!session.IsActive)
        {
            frame.Flow = ShellFlow.Exit;
        }

        return frame.Flow != ShellFlow.Next;
    }

    /// <summary>Handles <c>break</c> and <c>continue</c> for the loop that just ran a command.</summary>
    private bool LeavesLoop()
    {
        if (!ShouldStop())
        {
            return false;
        }

        ShellFlow flow = frame.Flow;
        if (flow != ShellFlow.Exit)
        {
            frame.Flow = ShellFlow.Next;
        }

        return flow != ShellFlow.Continue;
    }

    private sealed record Box(int Value);
}
