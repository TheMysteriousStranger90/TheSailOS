using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Users;

/// <summary>Checks passwords and locks an account for a while after too many wrong ones, also across restarts.</summary>
public sealed class Authenticator(
    UserDirectory users, PasswordHasher hasher, SystemSettings settings, EventLog log, TimeProvider clock)
{
    private const int MaximumLockDoublings = 10;
    private const int MaximumRememberedStrangers = 100;
    private static readonly TimeSpan s_longestLock = TimeSpan.FromHours(24);

    /// <summary>Names that do not exist get the same delays and locks, so that trying them reveals nothing.</summary>
    private readonly Dictionary<string, (int Failures, DateTimeOffset LockedUntil)> _strangers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();
    private readonly Lazy<string> _decoyHash = new(() => hasher.Hash("a password nobody has"));

    public LoginResult Login(string name, string password)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(password);

        // One attempt at a time: with several consoles, guesses made at once would be counted as one.
        lock (_lock)
        {
            return Check(name, password);
        }
    }

    private LoginResult Check(string name, string password)
    {
        DateTimeOffset now = clock.GetUtcNow();
        UserAccount? account = users.Find(name);
        (int failures, DateTimeOffset lockedUntil) = account is null
            ? _strangers.GetValueOrDefault(name)
            : (account.Failures, account.LockedUntil);

        if (lockedUntil > now)
        {
            return new LoginResult(LoginStatus.Locked, LockedFor: lockedUntil - now);
        }

        bool isRight = password.Length <= PasswordPolicy.MaximumLength
            && PasswordHasher.Verify(password, account?.PasswordHash ?? _decoyHash.Value);
        if (account is null || !isRight || account.IsDisabled)
        {
            return Reject(name, account, failures + 1, now);
        }

        return Accept(account, password, now);
    }

    private static TimeSpan LockDuration(int locks, int minutes)
    {
        TimeSpan duration = TimeSpan.FromMinutes((double)minutes * (1 << Math.Min(locks - 1, MaximumLockDoublings)));
        return duration < s_longestLock ? duration : s_longestLock;
    }

    private LoginResult Accept(UserAccount account, string password, DateTimeOffset now)
    {
        bool isExpired = settings.MaximumPasswordAgeDays > 0
            && now - account.PasswordChanged > TimeSpan.FromDays(settings.MaximumPasswordAgeDays);
        UserAccount updated = account with
        {
            Failures = 0,
            LockedUntil = default,
            MustChangePassword = account.MustChangePassword || isExpired,
            PasswordHash = hasher.NeedsRehash(account.PasswordHash) ? hasher.Hash(password) : account.PasswordHash,
        };

        if (updated != account)
        {
            Remember(updated);
        }

        log.Write(EventLevel.Info, account.Name, "Password accepted");
        return new LoginResult(updated.MustChangePassword ? LoginStatus.PasswordChangeRequired : LoginStatus.Success, updated);
    }

    private void Remember(UserAccount account)
    {
        try
        {
            users.Update(account);
        }
        catch (IOException)
        {
            // On a full disk the change holds until the restart. An administrator must still get in to make space.
            log.Write(EventLevel.Error, account.Name, "The user database could not be written");
        }
    }

    private LoginResult Reject(string name, UserAccount? account, int failures, DateTimeOffset now)
    {
        bool isLocked = failures % settings.MaximumLoginFailures == 0;
        TimeSpan duration = isLocked ? LockDuration(failures / settings.MaximumLoginFailures, settings.LockMinutes) : default;
        DateTimeOffset lockedUntil = isLocked ? now + duration : default;

        if (account is not null)
        {
            Remember(account with { Failures = failures, LockedUntil = lockedUntil });
        }
        else
        {
            if (_strangers.Count >= MaximumRememberedStrangers)
            {
                _strangers.Clear();
            }

            _strangers[name] = (failures, lockedUntil);
        }

        // A stranger's name is not logged: people type passwords into the name field by mistake.
        string who = account?.Name ?? Identity.SystemName;
        string what = account is null ? "Login with an unknown name" : "Wrong password or disabled account";
        log.Write(EventLevel.Warning, who, isLocked ? $"{what}, locked for {duration.TotalMinutes:0} min" : what);
        return isLocked
            ? new LoginResult(LoginStatus.Locked, LockedFor: duration)
            : new LoginResult(LoginStatus.Rejected);
    }
}
