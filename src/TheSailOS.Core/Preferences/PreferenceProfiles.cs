using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Preferences;

/// <summary>Sets of preferences a user has given a name, for example one for work and one for the evening.</summary>
public sealed class PreferenceProfiles(FileService files)
{
    public const int MaximumNameLength = 24;
    private const string Directory = "~/.desktop-profiles";

    /// <summary>A name becomes a file name, so it must not lead anywhere else.</summary>
    public static bool IsValidName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Length is > 0 and <= MaximumNameLength
            && name == name.Trim()
            && name.All(character => char.IsLetterOrDigit(character) || character is ' ' or '-' or '_');
    }

    public IReadOnlyList<string> List(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            return
            [
                .. files.List(session.Identity, session.Resolve(Directory))
                    .Where(entry => !entry.IsDirectory && IsValidName(entry.Name))
                    .Select(entry => entry.Name)
                    .Order(StringComparer.OrdinalIgnoreCase),
            ];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nobody has saved one yet.
            return [];
        }
    }

    /// <exception cref="ArgumentException">The name cannot be used.</exception>
    public void Save(ShellSession session, string name, DesktopPreferences preferences)
    {
        SailPath file = Resolve(session, name);
        SailPath directory = session.Resolve(Directory);
        if (!files.List(session.Identity, session.Account.HomeDirectory).Any(entry => entry.Name.Equals(directory.Name, StringComparison.OrdinalIgnoreCase)))
        {
            files.CreateDirectory(session.Identity, directory);
        }

        files.WriteAllBytes(session.Identity, file, Encoding.UTF8.GetBytes(PreferencesText.Format(preferences)));
    }

    /// <param name="session">The user.</param>
    /// <param name="name">The name of the profile.</param>
    /// <param name="defaults">For what an older profile does not know.</param>
    public DesktopPreferences Load(ShellSession session, string name, DesktopPreferences defaults) =>
        PreferencesText.Parse(Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, Resolve(session, name))), defaults);

    public void Delete(ShellSession session, string name) => files.Delete(session.Identity, Resolve(session, name));

    private static SailPath Resolve(ShellSession session, string name)
    {
        ArgumentNullException.ThrowIfNull(session);
        return IsValidName(name)
            ? session.Resolve(Directory).Combine(name)
            : throw new ArgumentException($"A profile name has 1 to {MaximumNameLength} letters, digits, spaces, - and _.");
    }
}
