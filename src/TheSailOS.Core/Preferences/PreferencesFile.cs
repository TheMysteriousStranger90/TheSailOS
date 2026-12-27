using System.Text;
using TheSailOS.Core.History;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Preferences;

/// <summary>Keeps the preferences in <c>~/.desktop</c> with the rights of the user.</summary>
public sealed class PreferencesFile(FileService files)
{
    public const string Path = "~/.desktop";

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

    /// <summary>Brings back the preferences of an earlier moment. Whoever had changed nothing yet had no file: then the defaults come back.</summary>
    /// <returns>How many files have changed.</returns>
    /// <exception cref="IOException">They were not kept, or the volume is full.</exception>
    public int Restore(ShellSession session, TimeMachine machine, int moment, DesktopPreferences defaults)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(machine);

        try
        {
            return machine.Restore(session.Identity, session.Resolve(Path), moment);
        }
        catch (FileNotFoundException)
        {
            // The desktop follows only steps that go back in time.
            files.InOneStep(session.Identity, StepKind.Restore, 0, () => Save(session, defaults));
            return 1;
        }
    }
}
