using System.Text;
using TheSailOS.Core.Lua;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Lua;

/// <summary>Runs scripts in Lua with the rights of the user, or each line that is typed.</summary>
public sealed class LuaCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "lua";

    public string Summary => "Runs a script in Lua, or what you type";

    public string Usage => "lua [script.lua [arguments...]] | lua -e <code>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IReadOnlyList<string> arguments = context.Arguments;
        if (arguments is ["-e", var code])
        {
            return LuaRunner.Run(runtime, context, new LuaAccess(context.Session, context.Session.CurrentDirectory), code, "code", []);
        }

        if (arguments is [['-', ..], ..])
        {
            return ExitCode.InvalidUsage;
        }

        if (arguments.Count > 0)
        {
            SailPath path = context.Session.Resolve(arguments[0]);
            string text = Encoding.UTF8.GetString(runtime.System.Files.ReadAllBytes(context.Session.Identity, path));
            return LuaRunner.Run(runtime, context, new LuaAccess(context.Session, path.Parent), text, path.Name, [.. arguments.Skip(1)]);
        }

        return context.Input is { } input
            ? LuaRunner.Run(runtime, context, new LuaAccess(context.Session, context.Session.CurrentDirectory), input.ReadToEnd(), "input", [])
            : RunLines(context);
    }

    private int RunLines(CommandContext context)
    {
        if (!context.Terminal.IsInteractive)
        {
            return ExitCode.InvalidUsage;
        }

        context.Output.WriteLine("Lua 5.5. An empty line ends it.");
        return LuaRunner.Run(runtime, context, new LuaAccess(context.Session, context.Session.CurrentDirectory), Name, (machine, terminal) =>
        {
            string waiting = "";
            while (machine.ExitCode is null)
            {
                string line = terminal.Prompt.ReadLine(waiting.Length == 0 ? "> " : ">> ");
                if (line.Trim().Length == 0)
                {
                    if (waiting.Length == 0)
                    {
                        break;
                    }

                    // Whoever has begun something and does not know how to end it gets out like this.
                    waiting = "";
                    continue;
                }

                waiting += line + "\n";
                try
                {
                    if (machine.RunLine(waiting) is not { } results)
                    {
                        continue;
                    }

                    if (results.Count > 0)
                    {
                        terminal.Output.WriteLine(string.Join('\t', results));
                    }
                }
                catch (LuaFailedException exception)
                {
                    terminal.Error.WriteLine(exception.Message);
                }

                waiting = "";
            }

            return machine.ExitCode ?? ExitCode.Success;
        });
    }
}
