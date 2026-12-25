using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Users;

namespace TheSailOS.Kernel;

internal sealed class ConsolePrompt : IUserPrompt
{
    public string ReadLine(string label)
    {
        WriteLabel(label);
        return Console.ReadLine() ?? "";
    }

    public string ReadSecret(string label)
    {
        WriteLabel(label);
        var secret = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    Console.WriteLine();
                    return secret.ToString();

                case ConsoleKey.Backspace when secret.Length > 0:
                    secret.Length--;
                    Console.Write("\b \b");
                    break;

                // One more than allowed, so that a password that is too long is refused and not cut.
                case not ConsoleKey.Backspace when !char.IsControl(key.KeyChar) && secret.Length <= PasswordPolicy.MaximumLength:
                    secret.Append(key.KeyChar);
                    Console.Write('*');
                    break;
            }
        }
    }

    private static void WriteLabel(string label)
    {
        Console.ForegroundColor = ConsoleColor.Gray;
        Console.Write(label);
        Console.ForegroundColor = ConsoleColor.White;
    }
}
