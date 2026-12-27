using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Lua;

/// <summary>
/// Runs scripts for the shell, each in a process of its own: a script may call itself until the stack of a text console
/// would be used up, and nothing in the kernel notices that. The other processes have four times as much.
/// </summary>
internal static class LuaRunner
{
    /// <summary>Runs a script to its end.</summary>
    /// <returns>The exit code: that of <c>os.exit</c>, or 1 after an error.</returns>
    public static int Run(SystemRuntime runtime, CommandContext context, LuaAccess access, string text, string name, IReadOnlyList<string> arguments, string caller = "lua") =>
        Run(runtime, context, access, caller, (machine, _) =>
        {
            machine.Run(text, name, arguments);
            return machine.ExitCode ?? ExitCode.Success;
        });

    /// <param name="runtime">The system.</param>
    /// <param name="context">The command that runs it.</param>
    /// <param name="access">What it may reach.</param>
    /// <param name="caller">What errors and the process are called after.</param>
    /// <param name="work">What to do with the new Lua, and the terminal that may be used there. That of the context may not.</param>
    public static int Run(SystemRuntime runtime, CommandContext context, LuaAccess access, string caller, Func<LuaMachine, ShellTerminal, int> work)
    {
        var relay = new TerminalRelay(context.Terminal);
        ShellTerminal terminal = relay.Terminal;
        int exitCode = ExitCode.Failure;
        Exception? failure = null;
        runtime.Processes.Start(caller, context.Session.UserName, ProcessKind.Job, process =>
        {
            try
            {
                var limits = new LuaLimits(() => process.IsCancelled || terminal.IsInterrupted(), () => runtime.Probe.FreeMemory);
                using var machine = new LuaMachine(limits, new LuaSystem(runtime, terminal, access, context.Frame));
                exitCode = work(machine, terminal);
            }
            catch (LuaFailedException exception)
            {
                terminal.Error.WriteLine($"{caller}: {exception.Message}");
            }
            catch (LuaStoppedException exception)
            {
                if (process.IsCancelled || terminal.IsInterrupted())
                {
                    exitCode = ExitCode.Interrupted;
                }
                else
                {
                    terminal.Error.WriteLine($"{caller}: {exception.Message}");
                }
            }
#pragma warning disable CA1031 // It is thrown again where somebody waits for it.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                failure = exception;
            }
            finally
            {
                // After files the script has left open are written: its Lua is closed by now.
                relay.Finish();
            }
        });
        relay.Serve();
        terminal.ThrowIfInterrupted();
        return failure is null ? exitCode : throw new InvalidOperationException(failure.Message, failure);
    }
}
