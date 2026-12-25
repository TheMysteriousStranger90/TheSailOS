using System.Text;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Users;

/// <summary>
/// Takes over the accounts and file permissions of TheSailOS 0.0.4. The old files move to
/// <c>/System/Imported</c>, where only administrators can read them.
/// </summary>
internal static class LegacyImport
{
    private const string LegacyDrive = @"0:\";
    private static readonly SailPath s_users = SailPath.Parse("/System/Users/usersthesail.dat");
    private static readonly SailPath s_permissions = SailPath.Parse("/System/permissions.dat");
    private static readonly SailPath s_archive = SailPath.Parse("/System/Imported");

    public static bool IsLegacyVolume(DiskStore store) => store.FileExists(s_users);

    /// <returns>How many accounts were imported.</returns>
    public static int Run(DiskStore store, UserDirectory users, PermissionCatalog catalog)
    {
        // The file is moved away last, so an import that was interrupted continues at the next start.
        if (!store.FileExists(s_users))
        {
            return 0;
        }

        foreach (string line in ReadLines(store, s_users))
        {
            // name:SHA-256:type:expired:ticks
            string[] fields = line.Split(':');
            if (fields.Length < 3
                || UserNames.FindProblem(fields[0]) is not null
                || users.Find(fields[0]) is not null
                || PasswordHasher.FromLegacyHash(fields[1]) is not { } hash)
            {
                continue;
            }

            users.Add(new UserAccount
            {
                Name = fields[0],
                PasswordHash = hash,
                Groups = fields[2] == "Administrator" ? [Identity.UsersGroup, Identity.AdministratorsGroup] : [Identity.UsersGroup],
                PasswordChanged = DateTimeOffset.UnixEpoch,

                // The old system accepted four characters and shipped with admin/admin.
                MustChangePassword = true,
            });
        }

        if (store.FileExists(s_permissions))
        {
            foreach (string line in ReadLines(store, s_permissions))
            {
                ImportPermission(line, store, users, catalog);
            }
        }

        Archive(store, s_users);
        Archive(store, s_permissions);
        return users.Accounts.Count;
    }

    private static void ImportPermission(string line, DiskStore store, UserDirectory users, PermissionCatalog catalog)
    {
        // 0:\Home\anna\a.txt|anna|True|False
        string[] fields = line.Split('|');
        if (fields.Length != 4
            || !fields[0].StartsWith(LegacyDrive, StringComparison.Ordinal)
            || users.Find(fields[1]) is not { } owner
            || !bool.TryParse(fields[2], out bool canRead)
            || !bool.TryParse(fields[3], out bool canWrite))
        {
            return;
        }

        try
        {
            SailPath path = SailPath.Parse("/" + fields[0][LegacyDrive.Length..].Replace('\\', '/'));
            if (store.FileExists(path))
            {
                Access access = (canRead ? Access.Read : Access.None) | (canWrite ? Access.Write : Access.None);
                catalog.Set(path, new Ownership(owner.Name, Identity.UsersGroup, new PermissionSet(access, Access.None, Access.None)), isDirectory: false);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or UnauthorizedAccessException)
        {
            // A path the new rules do not allow. Without a record the file inherits, which is never more open.
        }
    }

    private static void Archive(DiskStore store, SailPath file)
    {
        if (store.FileExists(file))
        {
            store.CreateDirectory(s_archive);
            store.Move(file, s_archive.Combine(file.Name));
        }
    }

    private static string[] ReadLines(DiskStore store, SailPath file) =>
        Encoding.UTF8.GetString(store.ReadAllBytes(file)).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
}
