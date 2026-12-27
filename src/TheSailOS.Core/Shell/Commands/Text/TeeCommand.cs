using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class TeeCommand(FileService files) : IShellCommand
{
    public string Name => "tee";

    public string Summary => "Passes text on and also saves it to files";

    public string Usage => "tee [-a append] <file...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "a", "", out CommandOptions? options)
            || options.Operands.Count == 0
            || context.Input is null)
        {
            return ExitCode.InvalidUsage;
        }

        string text = context.Input.ReadToEnd();
        byte[] contents = Encoding.UTF8.GetBytes(text);
        context.Output.Write(text);
        foreach (string name in options.Operands)
        {
            SailPath path = context.Session.Resolve(name);
            if (options.Has('a'))
            {
                files.Append(context.Session.Identity, path, contents);
            }
            else
            {
                files.WriteAllBytes(context.Session.Identity, path, contents);
            }
        }

        return ExitCode.Success;
    }
}
