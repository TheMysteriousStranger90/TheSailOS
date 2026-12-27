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
        "00000000", "iloveyou", "adminadmin", "admin123", "administrator", DefaultAccount.Password, "thesailos", "sailsail", "letmein1",
    ];

    /// <returns>What is wrong with the password, or <see langword="null"/>.</returns>
    public string? FindProblem(string userName, string password) =>
        Check(userName, password) is { } problem ? AccountProblemText.Describe(problem, settings.MinimumPasswordLength) : null;

    /// <returns>What is wrong with the password, or <see langword="null"/>.</returns>
    public AccountProblem? Check(string userName, string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (password.Length < settings.MinimumPasswordLength)
        {
            return AccountProblem.PasswordTooShort;
        }

        if (password.Length > MaximumLength)
        {
            return AccountProblem.PasswordTooLong;
        }

        if (password.Equals(userName, StringComparison.OrdinalIgnoreCase))
        {
            return AccountProblem.PasswordIsName;
        }

        return s_obvious.Contains(password, StringComparer.OrdinalIgnoreCase) || password.Distinct().Count() < 3
            ? AccountProblem.PasswordTooEasy
            : null;
    }
}
