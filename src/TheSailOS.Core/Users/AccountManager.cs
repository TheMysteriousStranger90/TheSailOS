using TheSailOS.Core.Logging;
using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Security;

namespace TheSailOS.Core.Users;

/// <summary>What administrators do with accounts, on the console and on the desktop. Every change is logged.</summary>
/// <param name="system">The volume.</param>
/// <param name="tasks">The scheduled tasks, which belong to users too.</param>
public sealed class AccountManager(SailSystem system, TaskTable tasks)
{
    /// <summary>The administrator knows this password, so the user has to replace it at the first login.</summary>
    public UserAccount Create(string administrator, string name, string firstPassword)
    {
        UserAccount account = system.Users.Create(name, firstPassword, isAdministrator: false, mustChangePassword: true);
        Log(administrator, $"User {account.Name} created");
        return account;
    }

    /// <summary>Deletes the account, its home directory and its tasks. Its other files go to the administrator.</summary>
    public void Delete(string administrator, string name)
    {
        string account = system.Users.Get(name).Name;
        if (account.Equals(administrator, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("You cannot delete yourself.");
        }

        system.Users.Delete(account, heir: administrator);
        tasks.RemoveOwner(account);
        Log(administrator, $"User {account} deleted");
    }

    public void SetAdministrator(string administrator, string name, bool isAdministrator) =>
        SetMembership(administrator, name, Identity.AdministratorsGroup, isAdministrator);

    public void SetMembership(string administrator, string name, string group, bool isMember)
    {
        if (isMember)
        {
            system.Users.AddToGroup(name, group);
        }
        else
        {
            system.Users.RemoveFromGroup(name, group);
        }

        Log(administrator, $"User {name} {(isMember ? "joined" : "left")} the group {group}");
    }

    /// <summary>Enabling an account also ends its lock after wrong passwords.</summary>
    public void SetDisabled(string administrator, string name, bool isDisabled)
    {
        system.Users.SetDisabled(name, isDisabled);
        Log(administrator, $"User {name} {(isDisabled ? "disabled" : "enabled")}");
    }

    public void ResetPassword(string administrator, string name, string password)
    {
        system.Users.SetPassword(name, password, mustChange: true);
        Log(administrator, $"Password of {name} reset");
    }

    private void Log(string administrator, string message) => system.Log.Write(EventLevel.Info, administrator, message);
}
