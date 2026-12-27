using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Settings;

/// <summary>A page of the settings: a list of lines, made in the constructor.</summary>
public abstract partial class SettingsSection(SettingsViewModel owner) : ObservableObject
{
    private static readonly int[] s_scales = [100, 125, 150, 175, 200];
    private static readonly int[] s_pointerSizes = [100, 150, 200, 300];
    private static readonly int[] s_notificationSeconds = [3, 6, 10, 15, 20, 30];

    public SectionDefinition Definition { get; } = owner.Creating;

    public string Id => Definition.Id;

    public string Icon => Definition.Icon;

    public string Title => Definition.Title(Context.Texts.Settings);

    public ObservableCollection<SettingRow> Rows { get; } = [];

    public bool IsSelected => Owner.Selected == this;

    /// <summary>Whether an administrator has to allow some of it.</summary>
    public bool HasSystemRows => Rows.Any(row => row.IsSystem);

    internal SettingsViewModel Owner => owner;

    internal DesktopContext Context => owner.Desktop.Context;

    protected DesktopViewModel Desktop => owner.Desktop;

    protected SystemRuntime Runtime => Context.Runtime;

    protected SettingsTextSet Texts => Context.Texts.Settings;

    protected DesktopPreferences Preferences => Desktop.Preferences;

    /// <summary>The user has gone to this page. The place for what takes a while.</summary>
    public virtual void OnShown()
    {
    }

    /// <summary>Called twice a second while the page can be seen, and after each change.</summary>
    public virtual void Refresh()
    {
        foreach (SettingRow row in Rows)
        {
            row.Refresh();
        }
    }

    /// <summary>For the list on the left.</summary>
    internal void RefreshTitle() => OnPropertyChanged(string.Empty);

    protected T Add<T>(T row)
        where T : SettingRow
    {
        row.Section = this;
        Rows.Add(row);
        return row;
    }

    /// <summary>Makes the lines below a heading anew if what they show has changed.</summary>
    /// <param name="heading">The line above them.</param>
    /// <param name="signature">Everything they are made from.</param>
    /// <param name="create">Makes them.</param>
    protected void Sync(HeadingRow heading, string signature, Func<IEnumerable<SettingRow>> create)
    {
        if (heading.Signature == signature)
        {
            return;
        }

        int index = Rows.IndexOf(heading) + 1;
        for (; heading.Count > 0; heading.Count--)
        {
            Rows.RemoveAt(index);
        }

        foreach (SettingRow row in create())
        {
            row.Section = this;
            row.IsSearchable = false;
            Rows.Insert(index + heading.Count++, row);
        }

        heading.Signature = signature;
    }

    protected Task Change(DesktopPreferences preferences)
    {
        Desktop.Change(preferences);
        Refresh();
        return Task.CompletedTask;
    }

    /// <summary>A switch in the preferences of the user.</summary>
    protected ToggleRow AddToggle(Func<TextSet, SettingText> text, Func<DesktopPreferences, bool> read, Func<DesktopPreferences, bool, DesktopPreferences> write) =>
        Add(new ToggleRow(text, () => read(Preferences), value => Change(write(Preferences, value))));

    protected void AddScale() => Add(new ChoiceRow(
        static texts => texts.Settings.Scale,
        [
            .. s_scales.Select(scale => new OptionViewModel(
                $"scale-{scale}", () => $"{scale} %", () => Preferences.Scale == scale, () => Change(Preferences with { Scale = scale }))),
        ]));

    protected void AddPointerSize() => Add(new ChoiceRow(
        static texts => texts.Settings.PointerSize,
        [
            .. s_pointerSizes.Select(size => new OptionViewModel(
                $"pointer-{size}", () => $"{size} %", () => Preferences.PointerSize == size, () => Change(Preferences with { PointerSize = size }))),
        ]));

    protected void AddNotificationTime() => Add(new StepperRow(
        static texts => texts.Settings.NotificationTime,
        s_notificationSeconds,
        () => Preferences.NotificationSeconds,
        seconds => Change(Preferences with { NotificationSeconds = seconds }),
        seconds => TextSet.Format(Context.Texts.Seconds, seconds)));

    protected void AddNotificationSound() => AddToggle(
        static texts => texts.Settings.NotificationSound,
        static preferences => preferences.HasNotificationSound,
        static (preferences, value) => preferences with { HasNotificationSound = value });

    /// <summary>A number of <see cref="Core.Settings.SystemSettings"/>.</summary>
    protected void AddNumber(Func<TextSet, SettingText> text, string setting, IReadOnlyList<int> values, Func<int, string> format) =>
        Add(new StepperRow(text, values, () => Runtime.System.Settings[setting], value => ChangeSetting(setting, value), format) { IsSystem = true });

    /// <summary>Lets the user choose a file.</summary>
    /// <returns>Its path, or <see langword="null"/>.</returns>
    protected async Task<string?> ChooseFileAsync(Func<FileEntry, bool> isWanted) => (await Owner.Desktop.Root.ChooseFileAsync(directory: null, isWanted))?.Value;

    /// <summary>A setting of the system that is 0 or 1.</summary>
    protected void AddSwitch(Func<TextSet, SettingText> text, string setting) =>
        Add(new ToggleRow(text, () => Runtime.System.Settings[setting] == 1, value => ChangeSetting(setting, value ? 1 : 0)) { IsSystem = true });

    protected Task ChangeSetting(string setting, int value) => Owner.RunSystemAsync(administrator =>
    {
        Runtime.System.Settings.Set(setting, value, administrator);
        Runtime.System.Log.Write(EventLevel.Info, administrator, $"Setting {setting} = {value}");
    });

    protected string FormatMinutes(int minutes) => minutes == 0 ? Texts.Never : TextSet.Format(Context.Texts.Minutes, minutes);

    protected string FormatSize(ulong bytes) => TextSet.Format(Texts.Mebibytes, bytes / (1024 * 1024));

    [RelayCommand]
    private void Select() => Owner.Show(Id);
}
