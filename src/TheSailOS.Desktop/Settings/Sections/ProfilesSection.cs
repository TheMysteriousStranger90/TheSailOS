using System.Text;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>Several sets of preferences, and the way to another machine.</summary>
public sealed class ProfilesSection : SettingsSection
{
    private const string DefaultFile = "~/Documents/settings.txt";

    private readonly PreferenceProfiles _profiles;
    private readonly HeadingRow _heading;
    private IReadOnlyList<string> _names = [];

    public ProfilesSection(SettingsViewModel owner)
        : base(owner)
    {
        _profiles = new PreferenceProfiles(Runtime.System.Files);
        _heading = Add(new HeadingRow(static texts => texts.Settings.SavedProfiles));
        Add(new FormRow(static texts => texts.Settings.SaveProfile, () => Texts.Save, SaveAsync, new FieldViewModel("profile", () => Texts.Name)));
        Add(new FormRow(
            static texts => texts.Settings.Export, () => Texts.ExportButton, ExportAsync,
            new FieldViewModel("export", () => Texts.File) { Text = DefaultFile, Width = 360, IsKept = true }));
        Add(new FormRow(
            static texts => texts.Settings.Import, () => Texts.ImportButton, ImportAsync,
            new FieldViewModel("import", () => Texts.File)
            {
                Text = DefaultFile,
                Width = 360,
                IsKept = true,
                ChooseLabel = () => Context.Texts.Browse,
                Choose = () => ChooseFileAsync(static entry => FileKinds.Get(entry) == FileKind.Text),
            }));
        Add(new ButtonRow(static texts => texts.Settings.Reset, new RowButton("reset", () => Texts.ResetButton, ResetAsync)));
    }

    public override void OnShown() => _ = LoadAsync();

    public override void Refresh()
    {
        Sync(_heading, string.Join('/', _names), () => _names.Select(name => new ButtonRow(
            _ => new SettingText(name),
            new RowButton("use-" + name, () => Texts.Use, () => UseAsync(name)),
            new RowButton("delete-" + name, () => Texts.Delete, () => DeleteAsync(name)))));
        base.Refresh();
    }

    private Task<bool> LoadAsync() => Owner.RunAsync(() => _names = _profiles.List(Desktop.Session));

    private async Task<string?> SaveAsync(IReadOnlyList<string> fields)
    {
        if (!PreferenceProfiles.IsValidName(fields[0]))
        {
            return TextSet.Format(Texts.ProfileInvalid, PreferenceProfiles.MaximumNameLength);
        }

        DesktopPreferences preferences = Preferences;
        return await RunAndLoadAsync(() => _profiles.Save(Desktop.Session, fields[0], preferences)) ? null : Owner.TakeMessage();
    }

    private async Task UseAsync(string name)
    {
        DesktopPreferences? loaded = null;
        if (await Owner.RunAsync(() => loaded = _profiles.Load(Desktop.Session, name, new DesktopPreferences())))
        {
            await Change(loaded!);
        }
    }

    private Task<bool> DeleteAsync(string name) => RunAndLoadAsync(() => _profiles.Delete(Desktop.Session, name));

    private async Task<bool> RunAndLoadAsync(Action change)
    {
        bool isDone = await Owner.RunAsync(change);
        if (isDone)
        {
            await LoadAsync();
        }

        return isDone;
    }

    private async Task<string?> ExportAsync(IReadOnlyList<string> fields)
    {
        byte[] text = Encoding.UTF8.GetBytes(SettingsTransfer.Export(Preferences, Runtime.System.Settings));
        return await Owner.RunAsync(() => Runtime.System.Files.WriteAllBytes(Desktop.Session.Identity, Desktop.Session.Resolve(fields[0]), text))
            ? null
            : Owner.TakeMessage();
    }

    private async Task<string?> ImportAsync(IReadOnlyList<string> fields)
    {
        string text = "";
        if (!await Owner.RunAsync(() => text = Encoding.UTF8.GetString(
            Runtime.System.Files.ReadAllBytes(Desktop.Session.Identity, Desktop.Session.Resolve(fields[0])))))
        {
            return Owner.TakeMessage();
        }

        IReadOnlyDictionary<string, int> system;
        try
        {
            (DesktopPreferences imported, system) = SettingsTransfer.Import(text, Preferences, Runtime.System.Settings);
            await Change(imported);
        }
        catch (InvalidDataException)
        {
            return Texts.NoSettingsFile;
        }

        if (system.Count == 0)
        {
            return null;
        }

        // The own preferences are in force already; the rest concerns everybody.
        string? administrator = await Desktop.Root.ApproveAsync(TextSet.Format(Texts.ImportSystem, system.Count));
        if (administrator is null)
        {
            return Texts.ImportedOwnOnly;
        }

        return await Owner.RunAsync(() =>
        {
            // One step, so that one undo takes back all of it.
            Runtime.System.Files.InOneStep(Runtime.System.Users.Get(administrator).Identity, () =>
            {
                foreach ((string name, int value) in system)
                {
                    Runtime.System.Settings.Set(name, value, administrator);
                }
            });

            Runtime.System.Log.Write(EventLevel.Info, administrator, $"{system.Count} settings imported");
        })
            ? null
            : Owner.TakeMessage();
    }

    private async Task ResetAsync()
    {
        if (await Desktop.Root.AskAsync(Texts.ResetQuestion, Texts.ResetWarning, Texts.ResetButton))
        {
            await Change(Context.DefaultPreferences with { Language = Preferences.Language });
        }
    }
}
