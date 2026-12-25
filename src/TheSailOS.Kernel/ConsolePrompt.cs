using System.Text;
using TheSailOS.Core.Consoles;
using TheSailOS.Core.Input;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Editing;
using TheSailOS.Core.Users;

namespace TheSailOS.Kernel;

/// <summary>Asks questions on the console. Ctrl+C cancels the command that asked.</summary>
internal sealed class ConsolePrompt(ConsoleScreen screen, KeyboardService keyboard) : IUserPrompt
{
    private readonly LineEditor _editor = new(screen);

    public string ReadLine(string label) =>
        _editor.ReadLine(() => WriteLabel(label), []) ?? throw new OperationCanceledException();

    public string ReadSecret(string label)
    {
        // Nobody sees what they type, so they have to know that it is not in English letters.
        WriteLabel(keyboard.Current == KeyboardLayouts.English ? label : $"[{keyboard.Current.Code}] {label}");
        var secret = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = screen.ReadKey();
            bool isControl = key.Modifiers.HasFlag(ConsoleModifiers.Control) && !key.Modifiers.HasFlag(ConsoleModifiers.Alt);
            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    screen.Write("\n");
                    return secret.ToString();

                case ConsoleKey.C when isControl:
                    screen.Write("\n");
                    throw new OperationCanceledException();

                case ConsoleKey.Backspace when secret.Length > 0:
                    secret.Length--;
                    screen.Write("\b \b");
                    break;

                // One more than allowed, so that a password that is too long is refused and not cut.
                case not ConsoleKey.Backspace when !isControl && !char.IsControl(key.KeyChar) && secret.Length <= PasswordPolicy.MaximumLength:
                    secret.Append(key.KeyChar);
                    screen.Write("*");
                    break;
            }
        }
    }

    private static void WriteLabel(string label)
    {
        Console.ForegroundColor = ConsoleColor.Gray;
        Console.Write(ConsoleCodePage.Encode(label));
        Console.ForegroundColor = ConsoleColor.White;
    }
}
