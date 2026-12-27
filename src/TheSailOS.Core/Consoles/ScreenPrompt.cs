using System.Text;
using TheSailOS.Core.Input;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Editing;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Consoles;

/// <summary>Asks questions on a screen. Ctrl+C cancels the command that asked.</summary>
/// <param name="screen">Where it asks.</param>
/// <param name="keyboard">The keyboard of this machine, or <see langword="null"/> if somebody types on another one.</param>
public sealed class ScreenPrompt(ILineScreen screen, KeyboardService? keyboard) : IUserPrompt
{
    private readonly LineEditor _editor = new(screen);

    public string ReadLine(string label) =>
        _editor.ReadLine(() => WriteLabel(label), []) ?? throw new OperationCanceledException();

    public string ReadSecret(string label)
    {
        // Nobody sees what they type, so they have to know that it is not in English letters.
        WriteLabel(keyboard is null || keyboard.Current == KeyboardLayouts.English ? label : $"[{keyboard.Current.Code}] {label}");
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

    private void WriteLabel(string label) => screen.Write(label, ConsoleColor.Gray);
}
