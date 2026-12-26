using System.Globalization;
using TheSailOS.Core.History;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Users;

/// <summary>
/// The accounts of the system, kept in <c>/System/users.db</c>, and their home directories. Background jobs
/// use it too, so every member holds the lock of the disk.
/// </summary>
public sealed class UserDirectory
{
    internal static readonly SailPath DatabasePath = SailPath.Parse("/System/users.db");
    private static readonly SailPath s_home = SailPath.Parse("/Home");
    private static readonly string[] s_homeFolders = ["Documents", "Downloads"];

    private readonly DiskStore _store;
    private readonly PermissionCatalog _catalog;
    private readonly PasswordHasher _hasher;
    private readonly PasswordPolicy _policy;
    private readonly TimeProvider _clock;
    private readonly FileHistory? _history;
    private readonly RecordFile _file;
    private readonly SortedDictionary<string, UserAccount> _accounts = new(StringComparer.OrdinalIgnoreCase);

    /// <exception cref="InvalidDataException">The database is damaged. It is never treated as empty: that would let anyone create the first administrator.</exception>
    public UserDirectory(DiskStore store, PermissionCatalog catalog, PasswordHasher hasher, PasswordPolicy policy, TimeProvider clock, FileHistory? history = null)
    {
        _store = store;
        _catalog = catalog;
        _hasher = hasher;
        _policy = policy;
        _clock = clock;
        _history = history;
        _file = new RecordFile(store, DatabasePath, "users 1");

        foreach (string[] fields in _file.Load() ?? [])
        {
            UserAccount account = Deserialize(fields);
            _accounts.Add(account.Name, account);
        }
    }

    public IReadOnlyCollection<UserAccount> Accounts
    {
        get
        {
            lock (_store.SyncRoot)
            {
                return [.. _accounts.Values];
            }
        }
    }

    public static SailPath HomeOf(string name) => s_home.Combine(name);

    public UserAccount? Find(string name)
    {
        lock (_store.SyncRoot)
        {
            return _accounts.GetValueOrDefault(name);
        }
    }

    public UserAccount Get(string name) => Find(name) ?? throw new ArgumentException($"There is no user '{name}'.");

    public UserAccount Create(string name, string password, bool isAdministrator, bool mustChangePassword = false) =>
        Create(name, () => HashNew(name, password), isAdministrator, mustChangePassword);

    private UserAccount Create(string name, Func<string> hash, bool isAdministrator, bool mustChangePassword)
    {
        lock (_store.SyncRoot)
        {
            UserNames.Validate(name);
            if (Find(name) is not null)
            {
                throw new ArgumentException($"The user '{name}' already exists.");
            }

            // A directory left by someone else must not be handed to a new user.
            if (_store.Exists(HomeOf(name)))
            {
                throw new ArgumentException($"{HomeOf(name)} already exists. Move or delete it first.");
            }

            var account = new UserAccount
            {
                Name = name,
                PasswordHash = hash(),
                Groups = isAdministrator ? [Identity.UsersGroup, Identity.AdministratorsGroup] : [Identity.UsersGroup],
                PasswordChanged = _clock.GetUtcNow(),
                MustChangePassword = mustChangePassword,
            };
            Add(account);
            return account;
        }
    }

    /// <summary>
    /// Creates the administrator of a new system. Of several consoles that try, only the first succeeds.
    /// <see cref="DefaultAccount"/> is the only one whose password may be against the rules.
    /// </summary>
    public UserAccount CreateFirstAdministrator(string name, string password)
    {
        lock (_store.SyncRoot)
        {
            return _accounts.Count == 0
                ? Create(name, () => DefaultAccount.Is(name, password) ? _hasher.Hash(password) : HashNew(name, password), isAdministrator: true, mustChangePassword: false)
                : throw new InvalidOperationException("The first user was already created on another console.");
        }
    }

    /// <summary>Deletes the account and its home directory. Files elsewhere go to <paramref name="heir"/>.</summary>
    public void Delete(string name, string heir)
    {
        lock (_store.SyncRoot)
        {
            UserAccount account = Get(name);
            RequireAnotherAdministrator(account, "deleted");

            _accounts.Remove(account.Name);
            Save();

            if (_store.DirectoryExists(account.HomeDirectory))
            {
                _store.DeleteDirectory(account.HomeDirectory);
            }

            _catalog.Remove(account.HomeDirectory);
            _catalog.ReplaceOwner(account.Name, heir);
            _history?.DeleteUser(account.Name, heir, account.HomeDirectory);
        }
    }

    public void Rename(string name, string newName)
    {
        lock (_store.SyncRoot)
        {
            UserAccount account = Get(name);
            UserNames.Validate(newName);
            if (Find(newName) is not null || _store.Exists(HomeOf(newName)))
            {
                throw new ArgumentException($"The name '{newName}' is already in use.");
            }

            if (_store.DirectoryExists(account.HomeDirectory))
            {
                _store.Move(account.HomeDirectory, HomeOf(newName));
                _catalog.Move(account.HomeDirectory, HomeOf(newName), isDirectory: true);
            }

            _catalog.ReplaceOwner(account.Name, newName);
            _accounts.Remove(account.Name);
            _accounts.Add(newName, account with { Name = newName });
            Save();
            _history?.RenameUser(account.Name, newName, account.HomeDirectory, HomeOf(newName));
        }
    }

    public void SetPassword(string name, string password, bool mustChange = false)
    {
        lock (_store.SyncRoot)
        {
            UserAccount account = Get(name);
            Update(account with
            {
                PasswordHash = HashNew(account.Name, password),
                PasswordChanged = _clock.GetUtcNow(),
                MustChangePassword = mustChange,
                Failures = 0,
                LockedUntil = default,
            });
        }
    }

    public void AddToGroup(string name, string group)
    {
        lock (_store.SyncRoot)
        {
            UserAccount account = Get(name);
            UserNames.Validate(group);
            if (!account.Identity.IsInGroup(group))
            {
                Update(account with { Groups = [.. account.Groups, group] });
            }
        }
    }

    public void RemoveFromGroup(string name, string group)
    {
        lock (_store.SyncRoot)
        {
            UserAccount account = Get(name);
            if (group.Equals(Identity.UsersGroup, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Everybody belongs to the group '{Identity.UsersGroup}'.");
            }

            if (group.Equals(Identity.AdministratorsGroup, StringComparison.OrdinalIgnoreCase))
            {
                RequireAnotherAdministrator(account, "removed from this group");
            }

            Update(account with { Groups = [.. account.Groups.Where(member => !member.Equals(group, StringComparison.OrdinalIgnoreCase))] });
        }
    }

    public void SetDisabled(string name, bool isDisabled)
    {
        lock (_store.SyncRoot)
        {
            UserAccount account = Get(name);
            if (isDisabled)
            {
                RequireAnotherAdministrator(account, "disabled");
            }

            Update(account with { IsDisabled = isDisabled, Failures = 0, LockedUntil = default });
        }
    }

    internal void Update(UserAccount account)
    {
        lock (_store.SyncRoot)
        {
            _accounts[account.Name] = account;
            Save();
        }
    }

    /// <summary>Adds an account that already has a hash, and gives it a private home directory.</summary>
    internal void Add(UserAccount account)
    {
        lock (_store.SyncRoot)
        {
            SailPath home = account.HomeDirectory;
            _store.CreateDirectory(home);
            foreach (string folder in s_homeFolders)
            {
                _store.CreateDirectory(home.Combine(folder));
            }

            _catalog.Set(home, new Ownership(account.Name, Identity.UsersGroup, PermissionSet.Parse("700")), isDirectory: true);
            _accounts.Add(account.Name, account);
            Save();
        }
    }

    private static UserAccount Deserialize(string[] fields)
    {
        try
        {
            return new UserAccount
            {
                Name = fields[0],
                PasswordHash = fields[1],
                Groups = fields[2].Split(',', StringSplitOptions.RemoveEmptyEntries),
                MustChangePassword = fields[3].Contains('c', StringComparison.Ordinal),
                IsDisabled = fields[3].Contains('d', StringComparison.Ordinal),
                PasswordChanged = ParseTime(fields[4]),
                Failures = int.Parse(fields[5], NumberStyles.None, CultureInfo.InvariantCulture),
                LockedUntil = ParseTime(fields[6]),
            };
        }
        catch (Exception exception) when (exception is IndexOutOfRangeException or FormatException or OverflowException or ArgumentOutOfRangeException)
        {
            throw new InvalidDataException($"{DatabasePath} is damaged.", exception);
        }

        static DateTimeOffset ParseTime(string text) =>
            DateTimeOffset.FromUnixTimeSeconds(long.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
    }

    private static string[] Serialize(UserAccount account) =>
    [
        account.Name,
        account.PasswordHash,
        string.Join(',', account.Groups),
        "-" + (account.MustChangePassword ? "c" : "") + (account.IsDisabled ? "d" : ""),
        account.PasswordChanged.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
        account.Failures.ToString(CultureInfo.InvariantCulture),
        account.LockedUntil.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
    ];

    private string HashNew(string name, string password) =>
        _policy.FindProblem(name, password) is { } problem ? throw new ArgumentException(problem) : _hasher.Hash(password);

    private void RequireAnotherAdministrator(UserAccount account, string action)
    {
        bool isLast = account.Identity.IsAdministrator
            && !Accounts.Any(other => other.Name != account.Name && other.Identity.IsAdministrator && !other.IsDisabled);
        if (isLast)
        {
            throw new ArgumentException($"'{account.Name}' is the last administrator and cannot be {action}.");
        }
    }

    private void Save() => _file.Save(_accounts.Values.Select(Serialize));
}
