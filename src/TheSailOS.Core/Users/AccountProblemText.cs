namespace TheSailOS.Core.Users;

internal static class AccountProblemText
{
    public static string Describe(AccountProblem problem, int minimumPasswordLength) => problem switch
    {
        AccountProblem.NameLength => $"A name has {UserNames.MinimumLength} to {UserNames.MaximumLength} characters.",
        AccountProblem.NameCharacters => "A name starts with a letter and contains only letters, digits, - and _.",
        AccountProblem.NameReserved => "This name is reserved.",
        AccountProblem.PasswordTooShort => $"The password needs at least {minimumPasswordLength} characters.",
        AccountProblem.PasswordTooLong => $"The password can have at most {PasswordPolicy.MaximumLength} characters.",
        AccountProblem.PasswordIsName => "The password must differ from the user name.",
        AccountProblem.PasswordTooEasy => "The password is too easy to guess.",
        AccountProblem.PasswordUnchanged => "This is the current password. Choose another one.",
        _ => "The passwords differ.",
    };
}
