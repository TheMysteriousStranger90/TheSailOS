namespace TheSailOS.Core.Users;

/// <summary>Why a name or a password is not accepted. The desktop translates it, the shell uses <see cref="AccountProblemText"/>.</summary>
public enum AccountProblem
{
    NameLength,
    NameCharacters,
    NameReserved,
    PasswordTooShort,
    PasswordTooLong,
    PasswordIsName,
    PasswordTooEasy,
    PasswordUnchanged,
    PasswordsDiffer,
}
