using TheSailOS.Core.Security;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>The own password, and all accounts for administrators.</summary>
public sealed class UsersSection : SettingsSection
{
    private readonly HeadingRow _heading;

    public UsersSection(SettingsViewModel owner)
        : base(owner)
    {
        // The user of a live system has no password.
        if (!Context.SignIn.IsLive)
        {
            Add(new FormRow(
                static texts => texts.Settings.OwnPassword,
                () => Context.Texts.ChangePassword,
                ChangePasswordAsync,
                CreateSecret("old-password", () => Texts.CurrentPassword),
                CreateSecret("new-password", () => Context.Texts.NewPassword),
                CreateSecret("repeat-password", () => Context.Texts.RepeatPassword)));
        }

        _heading = Add(new HeadingRow(static texts => texts.Settings.Accounts));
        Add(new FormRow(static texts => texts.Settings.NewUser, () => Texts.Create, CreateAsync, CreateName("new-user"), CreateSecret("first-password", () => Texts.FirstPassword))
        {
            IsSystem = true,
        });
        Add(new FormRow(static texts => texts.Settings.ResetPassword, () => Texts.Set, ResetAsync, CreateName("reset-user"), CreateSecret("reset-password", () => Texts.FirstPassword))
        {
            IsSystem = true,
        });
        Add(new FormRow(
            static texts => texts.Settings.JoinGroup, () => Texts.Add, fields => SetMembershipAsync(fields, isMember: true),
            CreateName("join-user"), new FieldViewModel("join-group", () => Texts.Group))
        {
            IsSystem = true,
        });
        Add(new FormRow(
            static texts => texts.Settings.LeaveGroup, () => Texts.Remove, fields => SetMembershipAsync(fields, isMember: false),
            CreateName("leave-user"), new FieldViewModel("leave-group", () => Texts.Group))
        {
            IsSystem = true,
        });
    }

    public override void Refresh()
    {
        UserAccount[] accounts = [.. Runtime.System.Users.Accounts.OrderBy(account => account.Name, StringComparer.OrdinalIgnoreCase)];
        Sync(_heading, string.Join('\n', accounts.Select(Describe)), () => accounts.Select(CreateRow));
        base.Refresh();

        static string Describe(UserAccount account) => $"{account.Name} {account.IsDisabled} {account.MustChangePassword} {string.Join(',', account.Groups)}";
    }

    private static FieldViewModel CreateSecret(string id, Func<string> label) => new(id, label) { IsSecret = true };

    private FieldViewModel CreateName(string id) => new(id, () => Context.Texts.UserName);

    private ButtonRow CreateRow(UserAccount account)
    {
        string name = account.Name;
        bool isAdministrator = account.Identity.IsAdministrator;
        return new ButtonRow(
            texts => new SettingText(name, Describe(account, texts)),
            new RowButton(
                "administrator-" + name,
                () => isAdministrator ? Texts.RevokeAdministrator : Texts.MakeAdministrator,
                () => Owner.RunSystemAsync(administrator => Runtime.Accounts.SetAdministrator(administrator, name, !isAdministrator))),
            new RowButton(
                "disable-" + name,
                () => account.IsDisabled ? Texts.Enable : Texts.Disable,
                () => Owner.RunSystemAsync(administrator => Runtime.Accounts.SetDisabled(administrator, name, !account.IsDisabled))),
            new RowButton("delete-" + name, () => Texts.Delete, () => DeleteAsync(name)))
        {
            IsSystem = true,
        };
    }

    private static string Describe(UserAccount account, TextSet texts)
    {
        IEnumerable<string> groups = account.Groups.Where(group => group is not (Identity.UsersGroup or Identity.AdministratorsGroup));
        return string.Join(", ", new[]
        {
            account.Identity.IsAdministrator ? texts.Administrator : null,
            account.IsDisabled ? texts.Settings.Disabled : null,
            account.MustChangePassword ? texts.Settings.MustChangePassword : null,
            groups.Any() ? $"{texts.Settings.Group}: {string.Join(' ', groups)}" : null,
        }.OfType<string>());
    }

    private async Task DeleteAsync(string name)
    {
        if (name.Equals(Desktop.Session.UserName, StringComparison.OrdinalIgnoreCase))
        {
            Owner.ShowMessage(Texts.CannotDeleteYourself);
        }
        else if (await Desktop.Root.AskAsync(TextSet.Format(Texts.DeleteUserQuestion, name), Texts.DeleteUserWarning, Texts.Delete))
        {
            await Owner.RunSystemAsync(administrator => Runtime.Accounts.Delete(administrator, name));
        }
    }

    private async Task<string?> ChangePasswordAsync(IReadOnlyList<string> fields)
    {
        LoginResult? login = null;
        AccountProblem? problem = null;
        if (!await Owner.RunAsync(() => (login, problem) = Context.SignIn.ReplacePassword(Desktop.Session, fields[0], fields[1], fields[2])))
        {
            return Owner.TakeMessage();
        }

        return problem is { } wrong ? Describe(wrong) : login switch
        {
            { Status: LoginStatus.Locked, LockedFor: var time } => TextSet.Format(Context.Texts.LockedFor, Context.Texts.FormatDelay(time)),
            { Account: not null } => null,
            _ => Context.Texts.WrongPassword,
        };
    }

    private async Task<string?> CreateAsync(IReadOnlyList<string> fields)
    {
        AccountProblem? problem = UserNames.Check(fields[0]) ?? Runtime.System.PasswordPolicy.Check(fields[0], fields[1]);
        return problem is { } wrong ? Describe(wrong)
            : await Owner.RunSystemAsync(administrator => Runtime.Accounts.Create(administrator, fields[0], fields[1])) ? null
            : Owner.TakeMessage();
    }

    private async Task<string?> ResetAsync(IReadOnlyList<string> fields) =>
        Runtime.System.PasswordPolicy.Check(fields[0], fields[1]) is { } problem ? Describe(problem)
            : await Owner.RunSystemAsync(administrator => Runtime.Accounts.ResetPassword(administrator, fields[0], fields[1])) ? null
            : Owner.TakeMessage();

    private async Task<string?> SetMembershipAsync(IReadOnlyList<string> fields, bool isMember) =>
        UserNames.Check(fields[1]) is { } problem ? Describe(problem)
            : await Owner.RunSystemAsync(administrator => Runtime.Accounts.SetMembership(administrator, fields[0], fields[1], isMember)) ? null
            : Owner.TakeMessage();

    private string Describe(AccountProblem problem) => Context.Texts.Describe(problem, Runtime.System.Settings.MinimumPasswordLength);
}
