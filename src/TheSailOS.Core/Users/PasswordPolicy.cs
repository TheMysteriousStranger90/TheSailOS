using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Users;

/// <summary>Length matters most, so there are no rules about digits or symbols, only a list of obvious choices.</summary>
public sealed class PasswordPolicy(SystemSettings settings)
{
    /// <summary>Limits the work a single login attempt can cause.</summary>
    public const int MaximumLength = 128;

    private static readonly string[] s_obvious =
    [
        "password", "passw0rd", "12345678", "123456789", "1234567890", "qwertyui", "qwerty123", "11111111",
        "00000000", "iloveyou", "adminadmin", "admin123", "administrator", "thesailos", "sailsail", "letmein1",
    ];

    /// <returns>What is wrong with the password, or <see langword="null"/>.</returns>
    public string? FindProblem(string userName, string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (password.Length < settings.MinimumPasswordLength)
        {
            return $"The password needs at least {settings.MinimumPasswordLength} characters.";
        }

        if (password.Length > MaximumLength)
        {
            return $"The password can have at most {MaximumLength} characters.";
        }

        if (password.Equals(userName, StringComparison.OrdinalIgnoreCase))
        {
            return "The password must differ from the user name.";
        }

        return s_obvious.Contains(password, StringComparer.OrdinalIgnoreCase) || password.Distinct().Count() < 3
            ? "The password is too easy to guess."
            : null;
    }
}
