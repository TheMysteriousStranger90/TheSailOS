using TheSailOS.Core.Security;

namespace TheSailOS.Core.Users;

/// <summary>Rules for names of users and groups. They are used in paths and database fields.</summary>
public static class UserNames
{
    internal const int MinimumLength = 3;
    internal const int MaximumLength = 20;

    /// <returns>What is wrong with the name, or <see langword="null"/>.</returns>
    public static string? FindProblem(string name) =>
        Check(name) is { } problem ? AccountProblemText.Describe(problem, minimumPasswordLength: 0) : null;

    /// <returns>What is wrong with the name, or <see langword="null"/>.</returns>
    public static AccountProblem? Check(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (name.Length is < MinimumLength or > MaximumLength)
        {
            return AccountProblem.NameLength;
        }

        if (!char.IsAsciiLetter(name[0]) || !name.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            return AccountProblem.NameCharacters;
        }

        return name.Equals(Identity.SystemName, StringComparison.OrdinalIgnoreCase) ? AccountProblem.NameReserved : null;
    }

    public static void Validate(string name)
    {
        if (FindProblem(name) is { } problem)
        {
            throw new ArgumentException(problem);
        }
    }
}
