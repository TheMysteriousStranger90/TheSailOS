using TheSailOS.Core.Input;

namespace TheSailOS.Core.Shell.Commands.Input;

public sealed class KeyboardCommand(KeyboardService keyboard) : IShellCommand
{
    public string Name => "keyboard";

    public IReadOnlyList<string> OtherNames => ["loadkeys"];

    public string Summary => "Shows or changes the keyboard layout; Alt+Shift switches it too";

    public string Usage => "keyboard [-d] [en, ru or it]   (-d: also after a restart)";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "d", "", out CommandOptions? options) || options.Operands.Count > 1)
        {
            return ExitCode.InvalidUsage;
        }

        if (options.Operands is [var code])
        {
            if (KeyboardLayouts.Find(code) is not { } layout)
            {
                context.Error.WriteLine($"{Name}: there is no layout '{code}'");
                return ExitCode.Failure;
            }

            if (options.Has('d'))
            {
                if (!context.Session.Identity.IsAdministrator)
                {
                    throw new UnauthorizedAccessException("Only an administrator can change the layout for everybody.");
                }

                keyboard.Default = layout;
            }

            keyboard.Use(layout);
        }

        foreach (KeyboardLayoutDefinition layout in KeyboardLayouts.All)
        {
            string note = layout == keyboard.Default ? "  (after a restart)" : "";
            context.Output.WriteLine($"{(layout == keyboard.Current ? '*' : ' ')} {layout.Code}  {layout.Name}{note}");
        }

        return ExitCode.Success;
    }
}
