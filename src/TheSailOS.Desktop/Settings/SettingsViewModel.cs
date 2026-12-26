using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Settings;

/// <summary>The settings: sections on the left, the lines of one of them on the right, and a search over all lines.</summary>
public sealed partial class SettingsViewModel : ObservableObject, IRefreshable, IDisposable
{
    private const int MaximumResults = 12;

    private Task _lastChange = Task.CompletedTask;

    public SettingsViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        Desktop = desktop;
        Creating = SettingsCatalog.All[0];
        Sections = [.. SettingsCatalog.All.Select(definition =>
        {
            Creating = definition;
            return definition.Create(this);
        })];
        PersonalSections = [.. Sections.Where(section => section.Definition.IsPersonal)];
        ComputerSections = [.. Sections.Where(section => !section.Definition.IsPersonal)];
        Selected = Sections[0];
        Selected.OnShown();
        L.PropertyChanged += OnLanguageChanged;
    }

    /// <summary>Raised when the search has led to a line that the view should bring into sight.</summary>
    public event Action<SettingRow>? RowFound;

    public DesktopViewModel Desktop { get; }

    public Localizer L => Desktop.L;

    public IReadOnlyList<SettingsSection> Sections { get; }

    public IReadOnlyList<SettingsSection> PersonalSections { get; }

    public IReadOnlyList<SettingsSection> ComputerSections { get; }

    [ObservableProperty]
    public partial SettingsSection Selected { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearching))]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNothingFound))]
    public partial IReadOnlyList<MenuEntry> Results { get; private set; } = [];

    public bool IsSearching => !string.IsNullOrWhiteSpace(Query);

    public bool IsNothingFound => IsSearching && Results.Count == 0;

    /// <summary>What went wrong with the last change.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>An administrator has allowed changes of the system.</summary>
    public bool IsUnlocked => Desktop.Root.GrantedBy is not null;

    public bool IsNoticeVisible => Selected.HasSystemRows;

    public string NoticeText => IsUnlocked ? L.Current.Settings.Unlocked : L.Current.Settings.SystemNotice;

    public void Dispose()
    {
        L.PropertyChanged -= OnLanguageChanged;
        Desktop.Root.EndGrant();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsUnlocked));
        OnPropertyChanged(nameof(IsNoticeVisible));
        OnPropertyChanged(nameof(NoticeText));
        Selected.Refresh();
    }

    /// <param name="section">The id of a section.</param>
    /// <param name="found">The line the user was looking for.</param>
    public void Show(string section, SettingRow? found = null)
    {
        Message = null;
        foreach (SettingRow row in Selected.Rows)
        {
            row.IsFound = false;
        }

        SettingsSection next = Sections.First(candidate => candidate.Id == section);
        if (next != Selected)
        {
            SettingsSection old = Selected;
            Selected = next;
            old.RefreshTitle();
            next.RefreshTitle();
            next.OnShown();
            Desktop.Context.Host.Log($"settings section={section}");
        }

        Refresh();
        if (found is not null)
        {
            found.IsFound = true;
            RowFound?.Invoke(found);
        }
    }

    /// <summary>The entry of the section that is just being made; its constructor takes it from here.</summary>
    internal SectionDefinition Creating { get; private set; }

    internal void ShowMessage(string message) => Message = message;

    /// <summary>For a form, which shows it itself.</summary>
    internal string TakeMessage()
    {
        string message = Message ?? L.Current.Settings.NotSaved;
        Message = null;
        return message;
    }

    /// <summary>Changes something on a thread of its own, one change after the other, and shows what went wrong.</summary>
    /// <returns>Whether it has worked.</returns>
    internal async Task<bool> RunAsync(Action work)
    {
        Task before = _lastChange;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _lastChange = done.Task;
        await before;
        try
        {
            await Desktop.Context.RunAsync("settings", () =>
            {
                work();
                return true;
            });
            Message = null;
            return true;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or TimeoutException)
        {
            Message = exception.Message;
            return false;
        }
        finally
        {
            done.SetResult();
            Refresh();
        }
    }

    /// <summary>Changes the system for everybody, if an administrator has allowed it.</summary>
    /// <param name="work">Gets the name of the administrator, for the event log.</param>
    internal async Task<bool> RunSystemAsync(Action<string> work)
    {
        if (Desktop.Root.GrantedBy is not { } administrator)
        {
            Refresh();
            return false;
        }

        Desktop.Root.ExtendGrant();
        bool isDone = await RunAsync(() => work(administrator));
        Desktop.Context.Host.Log(isDone ? "settings changed the system" : "settings change failed");
        return isDone;
    }

    [RelayCommand]
    private async Task ToggleLockAsync()
    {
        if (IsUnlocked)
        {
            Desktop.Root.EndGrant();
        }
        else
        {
            await Desktop.Root.GrantAsync(L.Current.Settings.UnlockAction);
        }

        Refresh();
    }

    /// <summary>Enter in the search field.</summary>
    [RelayCommand]
    private void ShowFirst()
    {
        if (Results.Count > 0)
        {
            Results[0].RunCommand.Execute(null);
        }
    }

    partial void OnQueryChanged(string value)
    {
        if (!IsSearching)
        {
            Results = [];
            return;
        }

        IEnumerable<MenuEntry> sections = Sections.Select(section => new MenuEntry(
            "found-" + section.Id,
            section.Icon,
            section.Title,
            "",
            [.. Enum.GetValues<InterfaceLanguage>().Select(language => section.Definition.Title(TextSet.For(language).Settings))],
            () => Show(section.Id)));
        IEnumerable<MenuEntry> rows = Sections.SelectMany(section => section.Rows
            .Where(row => row.IsSearchable)
            .Select((row, i) => new MenuEntry($"found-{section.Id}-{i}", section.Icon, row.Title, section.Title, row.Keywords, () => Show(section.Id, row))));
        Results = [.. MenuSearch.Find([.. sections, .. rows], value).Take(MaximumResults)];
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs change)
    {
        foreach (SettingsSection section in Sections)
        {
            section.RefreshTitle();
        }

        Refresh();
    }
}
