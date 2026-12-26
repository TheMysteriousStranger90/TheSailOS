using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Preferences;

/// <summary>Keeps the preferences in <c>~/.desktop</c> with the rights of the user.</summary>
public sealed class PreferencesFile(FileService files)
{
    private const string Path = "~/.desktop";

    /// <param name="session">The user.</param>
    /// <param name="defaults">Used for everything the file does not say.</param>
    public DesktopPreferences Load(ShellSession session, DesktopPreferences defaults)
    {
        ArgumentNullException.ThrowIfNull(session);

        try
        {
            return UserShellFiles.Exists(files, session, Path)
                ? PreferencesText.Parse(Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, session.Resolve(Path))), defaults)
                : defaults;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return defaults;
        }
    }

    /// <exception cref="IOException">The volume is full.</exception>
    public void Save(ShellSession session, DesktopPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(session);
        files.WriteAllBytes(session.Identity, session.Resolve(Path), Encoding.UTF8.GetBytes(PreferencesText.Format(preferences)));
    }
}
