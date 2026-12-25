using TheSailOS.Core.Security;

namespace TheSailOS.Core.Users;

/// <summary>Rules for names of users and groups. They are used in paths and database fields.</summary>
public static class UserNames
{
    private const int MinimumLength = 3;
    private const int MaximumLength = 20;

    /// <returns>What is wrong with the name, or <see langword="null"/>.</returns>
    public static string? FindProblem(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (name.Length is < MinimumLength or > MaximumLength)
        {
            return $"A name has {MinimumLength} to {MaximumLength} characters.";
        }

        if (!char.IsAsciiLetter(name[0]) || !name.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            return "A name starts with a letter and contains only letters, digits, - and _.";
        }

        return name.Equals(Identity.SystemName, StringComparison.OrdinalIgnoreCase) ? $"The name '{name}' is reserved." : null;
    }

    public static void Validate(string name)
    {
        if (FindProblem(name) is { } problem)
        {
            throw new ArgumentException(problem);
        }
    }
}
