using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core;
using TheSailOS.Core.Applications;
using TheSailOS.Core.History;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Security;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Controls;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.TimeTravel;

/// <summary>Files and settings as they were at a moment, and the way to bring them back.</summary>
public sealed partial class TimeMachineViewModel : ObservableObject, IFileApp, ITitled, IRefreshable
{
    /// <summary>More would only make the timeline slow. The shell reaches the older ones.</summary>
    private const int MaximumMoments = 1000;
    private const int ContextLines = 3;

    private readonly DesktopViewModel _desktop;
    private readonly TimeMachine _machine;
    private IReadOnlyList<Moment> _moments = [];

    /// <summary>The file whose versions are shown, as it is called today.</summary>
    private SailPath? _file;
    private InterfaceLanguage _language;
    private int _revision = -1;
    private HistoryUsage? _usage;

    /// <summary>Count what was asked for. An older answer that comes late is not shown.</summary>
    private int _momentRequest;
    private int _entryRequest;
    private bool _isLoading;

    public TimeMachineViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        _machine = desktop.Context.Runtime.System.TimeMachine;
        _language = L.Language;
        Location = desktop.Session.Account.HomeDirectory;
        _ = LoadAsync();
    }

    public Localizer L => _desktop.L;

    public string? WindowTitle => _file?.Name;

    [ObservableProperty]
    public partial IReadOnlyList<TimelineMark> Marks { get; private set; } = [];

    /// <summary>The place of the needle.</summary>
    [ObservableProperty]
    public partial int SelectedIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFiles), nameof(ShowsVersions), nameof(ShowsSettings), nameof(DetailHint))]
    public partial TimeMachineMode Mode { get; private set; }

    public bool ShowsFiles => Mode == TimeMachineMode.Files;

    public bool ShowsVersions => Mode == TimeMachineMode.Versions;

    public bool ShowsSettings => Mode == TimeMachineMode.Settings;

    public string VersionsTitle => _file is null ? "" : TextSet.Format(Texts.VersionsOf, _file.Name);

    /// <summary>When the chosen moment was.</summary>
    [ObservableProperty]
    public partial string MomentText { get; private set; } = "";

    /// <summary>What was done right before it.</summary>
    [ObservableProperty]
    public partial string StepText { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationText), nameof(CanGoUp))]
    public partial SailPath Location { get; private set; }

    public string LocationText => ShortenPath(Location.Value);

    public bool CanGoUp => !Location.IsRoot;

    [ObservableProperty]
    public partial IReadOnlyList<PastEntryViewModel> Entries { get; private set; } = [];

    [ObservableProperty]
    public partial PastEntryViewModel? SelectedEntry { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AreSettingsSame), nameof(HasOwnSettings), nameof(HasSystemSettings))]
    public partial IReadOnlyList<PastSettingViewModel> Settings { get; private set; } = [];

    public bool AreSettingsSame => Settings.Count == 0;

    public bool HasOwnSettings => Settings.Any(setting => !setting.IsSystem);

    public bool HasSystemSettings => Settings.Any(setting => setting.IsSystem);

    /// <summary>The versions of the file in the order of the timeline.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<VersionRowViewModel> Versions { get; private set; } = [];

    [ObservableProperty]
    public partial VersionRowViewModel? SelectedVersion { get; set; }

    /// <summary>The comparison of the chosen file with today.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DifferenceViewModel> Differences { get; private set; } = [];

    /// <summary>Stands in the place of a comparison.</summary>
    [ObservableProperty]
    public partial string? DetailHint { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    public partial bool CanRestore { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreFolderCommand))]
    public partial bool CanRestoreFolder { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TakeBackCommand))]
    public partial bool CanTakeBack { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    /// <summary>What has happened, good or bad.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial bool IsProblem { get; private set; }

    public string UsageText => _usage is { } usage ? TextSet.Format(Texts.HistoryUse, usage.Steps, ByteText.Format(usage.Bytes)) : "";

    private AppTextSet Texts => L.Current.Apps;

    private Identity Identity => _desktop.Session.Identity;

    private SailSystem System => _desktop.Context.Runtime.System;

    private Moment? Selected => SelectedIndex >= 0 && SelectedIndex < _moments.Count ? _moments[SelectedIndex] : null;

    /// <summary>Shows the versions of a file, or a directory in the past.</summary>
    public void Open(SailPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        _ = OpenAsync(path);
    }

    /// <summary>Follows the history while something else changes it.</summary>
    public void Refresh()
    {
        if (_language != L.Language)
        {
            _language = L.Language;
            OnPropertyChanged(string.Empty);
            _ = LoadAsync();
        }
        else if (_revision != _machine.Revision && !IsBusy)
        {
            _ = LoadAsync();
        }
    }

    [RelayCommand]
    public async Task ShowFilesAsync()
    {
        _file = null;
        Mode = TimeMachineMode.Files;
        OnPropertyChanged(nameof(WindowTitle));
        await LoadAsync();
    }

    [RelayCommand]
    public async Task ShowSettingsAsync()
    {
        _file = null;
        Mode = TimeMachineMode.Settings;
        OnPropertyChanged(nameof(WindowTitle));
        await LoadAsync();
    }

    [RelayCommand]
    public void GoUp()
    {
        if (CanGoUp)
        {
            GoTo(Location.Parent);
        }
    }

    /// <summary>A double click: goes into a directory, or shows the versions of a file.</summary>
    [RelayCommand]
    public void OpenEntry()
    {
        if (SelectedEntry?.Entry is { } entry)
        {
            if (entry.IsDirectory)
            {
                GoTo(entry.Path);
            }
            else
            {
                Open(entry.Path);
            }
        }
    }

    [RelayCommand]
    public Task UndoAsync() => ChangeAsync(() =>
        _machine.Undo(Identity) is { } step ? TextSet.Format(Texts.TakenBack, Describe(step)) : Texts.NothingToUndo);

    [RelayCommand]
    public Task RedoAsync() => ChangeAsync(() =>
        _machine.Redo(Identity) is { } step ? TextSet.Format(Texts.DoneAgain, Describe(step)) : Texts.NothingToUndo);

    /// <summary>Takes back only the step at the needle.</summary>
    [RelayCommand(CanExecute = nameof(CanTakeBack))]
    public async Task TakeBackAsync()
    {
        if (Selected?.Step is not { } step)
        {
            return;
        }

        Identity identity = Identity;
        if (step.Changes.Any(change => change.Kind == ChangeKind.Setting))
        {
            if (await _desktop.Root.ApproveAsync(Texts.TakeBackSettingAction) is not { } administrator)
            {
                return;
            }

            identity = System.Users.Get(administrator).Identity;
        }

        await ChangeAsync(() => TextSet.Format(Texts.TakenBack, Describe(_machine.TakeBack(identity, step.Id))));
    }

    [RelayCommand]
    public async Task SnapshotAsync()
    {
        if (await _desktop.Root.AskTextAsync(Texts.Snapshot, Texts.SnapshotName, "", Texts.Snapshot) is { } name)
        {
            await ChangeAsync(() => Describe(_machine.Snapshot(Identity, name)), showsNow: true);
        }
    }

    /// <summary>Brings back the chosen file or directory.</summary>
    [RelayCommand(CanExecute = nameof(CanRestore))]
    public Task RestoreAsync()
    {
        if (Selected is not { } moment)
        {
            return Task.CompletedTask;
        }

        if (_file is { } file && moment.Version is { } version)
        {
            return ChangeAsync(() => FormatRestored(_machine.Restore(Identity, file, version) ? 1 : 0), showsNow: true);
        }

        return SelectedEntry?.Entry is { } entry
            ? ChangeAsync(() => FormatRestored(_machine.Restore(Identity, entry.Path, moment.Id)), showsNow: true)
            : Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanRestoreFolder))]
    public Task RestoreFolderAsync()
    {
        SailPath location = Location;
        return Selected is { } moment
            ? ChangeAsync(() => FormatRestored(_machine.Restore(Identity, location, moment.Id)), showsNow: true)
            : Task.CompletedTask;
    }

    /// <summary>The desktop notices that its file has changed and follows by itself.</summary>
    [RelayCommand]
    public Task RestoreOwnSettingsAsync() => Selected is { } moment
        ? ChangeAsync(() => FormatRestored(
            new PreferencesFile(System.Files).Restore(_desktop.Session, _machine, moment.Id, _desktop.Context.DefaultPreferences)), showsNow: true)
        : Task.CompletedTask;

    [RelayCommand]
    public async Task RestoreSystemSettingsAsync()
    {
        int count = Settings.Count(setting => setting.IsSystem);
        if (Selected is { } moment && await _desktop.Root.ApproveAsync(TextSet.Format(Texts.RestoreSystemAction, count)) is { } administrator)
        {
            await ChangeAsync(
                () =>
                {
                    int restored = _machine.RestoreSettings(System.Users.Get(administrator).Identity, moment.Id);
                    System.Log.Write(EventLevel.Info, administrator, $"{restored} settings restored");
                    return FormatRestored(restored);
                },
                showsNow: true);
        }
    }

    /// <summary>Deletes all versions of the file for good.</summary>
    [RelayCommand]
    public async Task ForgetAsync()
    {
        if (_file is { } file
            && await _desktop.Root.AskAsync(TextSet.Format(Texts.DeleteVersionsQuestion, file.Name), Texts.CannotBeUndone, Texts.DeleteVersions))
        {
            await ChangeAsync(() =>
            {
                _machine.Forget(Identity, file);
                System.Log.Write(EventLevel.Info, _desktop.Session.UserName, "Earlier versions deleted for good");
                return "";
            });
        }
    }

    partial void OnSelectedIndexChanged(int value)
    {
        if (!_isLoading)
        {
            _ = ShowMomentAsync();
        }
    }

    partial void OnSelectedVersionChanged(VersionRowViewModel? value)
    {
        // The list may choose a line by itself when it gets new ones.
        if (value is not null && !_isLoading)
        {
            SelectedIndex = value.Index;
        }
    }

    partial void OnSelectedEntryChanged(PastEntryViewModel? value) => _ = ShowEntryAsync();

    private static bool IsExpected(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or InvalidDataException;

    private static string DecodeOrNull(byte[]? contents, out bool isText)
    {
        try
        {
            isText = true;
            return contents is null ? "" : TextFiles.Decode(contents);
        }
        catch (InvalidDataException)
        {
            isText = false;
            return "";
        }
    }

    private async Task OpenAsync(SailPath path)
    {
        try
        {
            bool isDirectory = await _desktop.Context.RunAsync("timemachine", () => System.Store.DirectoryExists(path));
            if (isDirectory)
            {
                _file = null;
                Mode = TimeMachineMode.Files;
                Location = path;
            }
            else
            {
                _file = path;
                Mode = TimeMachineMode.Versions;
                Location = path.Parent;
            }

            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(VersionsTitle));
            await LoadAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            Show(exception.Message, isProblem: true);
        }
    }

    private void GoTo(SailPath location)
    {
        Location = location;
        _ = ShowMomentAsync();
    }

    /// <summary>Reads the timeline again. The needle stays where it was; at the end it stays at the end.</summary>
    private async Task LoadAsync(bool showsNow = false)
    {
        SailPath? file = _file;
        TimeMachineMode mode = Mode;
        _revision = _machine.Revision;
        try
        {
            (IReadOnlyList<Moment> moments, _usage) = await _desktop.Context.RunAsync(
                "timemachine", () => (file is null ? CreateMoments() : CreateMoments(_machine.GetVersions(Identity, file)), _machine.Usage));
            if (file != _file || mode != Mode)
            {
                return;
            }

            // Only now: somebody may have chosen another moment meanwhile.
            Moment? before = showsNow ? null : Selected;
            _isLoading = true;
            _moments = moments;
            Marks = [.. moments.Select(CreateMark)];

            // The same moment, or the version that the file had then.
            SelectedIndex = before is null ? moments.Count - 1 : moments.ToList().FindIndex(moment => moment.Id >= before.Id);
            Versions = file is null ? [] : [.. moments.Select((moment, index) => new VersionRowViewModel(
                index, FormatMoment(moment), moment.Version is { } version ? FormatVersion(version) : ""))];
            SelectedVersion = SelectedIndex < Versions.Count ? Versions[SelectedIndex] : null;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            Show(exception.Message, isProblem: true);
            return;
        }
        finally
        {
            _isLoading = false;
        }

        OnPropertyChanged(nameof(UsageText));
        await ShowMomentAsync();
        _desktop.Context.Host.Log($"timemachine mode={Mode} moments={_moments.Count}");
    }

    /// <summary>The state after each step; the last one is now.</summary>
    private IReadOnlyList<Moment> CreateMoments()
    {
        HistoryStep[] steps = [.. _machine.GetSteps(Identity).TakeLast(MaximumMoments)];
        return steps.Length == 0
            ? [new Moment(TimeMachine.Now, null, null, null)]
            :
            [
                new Moment(steps[0].Id, null, null, null),
                .. steps.SkipLast(1).Select(step => new Moment(step.Id + 1, step.Time, step, null)),
                new Moment(TimeMachine.Now, steps[^1].Time, steps[^1], null),
            ];
    }

    private static IReadOnlyList<Moment> CreateMoments(IReadOnlyList<FileVersion> versions) =>
    [
        .. versions.Take(MaximumMoments).Reverse().Select(version => new Moment(version.StepId, version.Since, null, version)),
        new Moment(TimeMachine.Now, versions.Count > 0 ? versions[0].Until : null, null, null),
    ];

    private TimelineMark CreateMark(Moment moment) => new(
        moment.Time is { } time ? FormatDay(time) : "",
        moment.Step?.Changes.Count ?? 1,
        moment.Step?.IsSnapshot == true,
        moment.Step?.IsUndone == true);

    private string FormatDay(DateTimeOffset time)
    {
        DateTimeOffset local = ToLocal(time);
        return $"{local.Day.ToString(CultureInfo.InvariantCulture)} {L.Current.Months[local.Month - 1]}";
    }

    private DateTimeOffset ToLocal(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, System.Clock.LocalTimeZone);

    private string FormatTime(DateTimeOffset time) => $"{FormatDay(time)}, {ToLocal(time).ToString("HH:mm:ss", CultureInfo.InvariantCulture)}";

    private string FormatMoment(Moment moment) => moment.IsNow ? Texts.Now : moment.Time is { } time ? FormatTime(time) : Texts.Beginning;

    private string FormatVersion(FileVersion version) =>
        version.IsLost ? $"{ByteText.Format(version.Size)}, {Texts.NotKept}" : ByteText.Format(version.Size);

    private async Task ShowMomentAsync()
    {
        if (Selected is not { } moment)
        {
            return;
        }

        int request = ++_momentRequest;
        MomentText = FormatMoment(moment);
        SelectedVersion = SelectedIndex < Versions.Count ? Versions[SelectedIndex] : null;
        StepText = moment switch
        {
            { Step: { } step } => $"{Describe(step)}{(step.IsUndone ? $" ({Texts.StepTakenBack})" : "")}{(Identity.Is(step.User) ? "" : $", {step.User}")}",
            { Version: { } version } => FormatVersion(version),
            _ => "",
        };
        CanTakeBack = moment.Step is { IsUndone: false, IsSnapshot: false };
        try
        {
            switch (Mode)
            {
                case TimeMachineMode.Files:
                    SailPath location = Location;
                    IReadOnlyList<PastEntry> entries = await _desktop.Context.RunAsync("timemachine", () => _machine.List(Identity, location, moment.Id));
                    if (request == _momentRequest)
                    {
                        string? name = SelectedEntry?.Name;

                        // Files with a dot are hidden elsewhere too, but one that has changed may be wanted.
                        Entries = [.. entries.Where(entry => entry.State != PastState.Same || !entry.Path.Name.StartsWith('.')).Select(entry => new PastEntryViewModel(entry, Texts))];
                        CanRestoreFolder = !moment.IsNow;
                        SelectedEntry = Entries.FirstOrDefault(entry => entry.Name == name);
                        await ShowEntryAsync();
                    }

                    break;

                case TimeMachineMode.Versions:
                    await ShowEntryAsync();
                    break;

                default:
                    IReadOnlyList<PastSettingViewModel> settings = await _desktop.Context.RunAsync("timemachine", () => CompareSettings(moment.Id));
                    if (request == _momentRequest)
                    {
                        Settings = settings;
                    }

                    break;
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            if (request == _momentRequest)
            {
                // For example a directory that did not exist then.
                Entries = [];
                SelectedEntry = null;
                CanRestoreFolder = false;
                Differences = [];
                DetailHint = exception.Message;
            }
        }
    }

    /// <summary>Compares the chosen file with what it is now.</summary>
    private async Task ShowEntryAsync()
    {
        int request = ++_entryRequest;
        Differences = [];
        CanRestore = false;
        if (Selected is not { } moment)
        {
            return;
        }

        PastEntry? entry = SelectedEntry?.Entry;
        if (_file is null && entry is null or { IsDirectory: true })
        {
            CanRestore = entry is not null && !moment.IsNow;
            DetailHint = Texts.ChooseFile;
            return;
        }

        if (moment.IsNow || entry is { State: PastState.Same })
        {
            DetailHint = Texts.SameAsNow;
            return;
        }

        SailPath today = _file ?? entry!.Path;
        try
        {
            (IReadOnlyList<ComparedLine>? lines, long then, long now) = await _desktop.Context.RunAsync("timemachine", () =>
            {
                byte[] old = moment.Version is { } version ? _machine.Read(Identity, version) : _machine.Read(Identity, today, moment.Id);
                byte[]? current = System.Store.FileExists(today) ? System.Files.ReadAllBytes(Identity, today) : null;
                string oldText = DecodeOrNull(old, out bool isOldText);
                string newText = DecodeOrNull(current, out bool isNewText);
                IReadOnlyList<ComparedLine>? compared = isOldText && isNewText
                    ? TextComparison.Shorten(TextComparison.Compare(oldText, newText), ContextLines)
                    : null;
                return (compared, old.LongLength, current?.LongLength ?? 0);
            });
            if (request != _entryRequest)
            {
                return;
            }

            CanRestore = true;
            Differences = [.. (lines ?? []).Select(line => new DifferenceViewModel(line, Texts))];
            DetailHint = lines is null ? TextSet.Format(Texts.NoTextToCompare, ByteText.Format(then), ByteText.Format(now))
                : lines.All(line => line.State is LineState.Same or LineState.Skipped) ? Texts.SameAsNow
                : null;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            if (request == _entryRequest)
            {
                DetailHint = exception.Message;
            }
        }
    }

    private IReadOnlyList<PastSettingViewModel> CompareSettings(int moment)
    {
        SailPath path = _desktop.Session.Resolve(PreferencesFile.Path);
        Dictionary<string, string> now = ReadPreferences(() => System.Files.ReadAllBytes(Identity, path));
        Dictionary<string, string> then = ReadPreferences(() => _machine.Read(Identity, path, moment));
        return
        [
            // What was not kept cannot be brought back.
            .. then.Count == 0 ? [] : then.Keys.Union(now.Keys)
                .Select(name => new PastSettingViewModel(name, then.GetValueOrDefault(name, ""), now.GetValueOrDefault(name, ""), IsSystem: false))
                .Where(setting => setting.Then != setting.Now),
            .. _machine.GetSettings(moment).OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => new PastSettingViewModel(
                pair.Key, Number(pair.Value), Number(System.Settings[pair.Key]), IsSystem: true)),
        ];

        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        Dictionary<string, string> ReadPreferences(Func<byte[]> read)
        {
            try
            {
                return PreferencesText.ReadValues(Encoding.UTF8.GetString(read()));
            }
            catch (FileNotFoundException)
            {
                return PreferencesText.ReadValues(PreferencesText.Format(_desktop.Context.DefaultPreferences));
            }
            catch (IOException)
            {
                return [];
            }
        }
    }

    /// <summary>Goes back in time on another thread and says what has come of it.</summary>
    /// <param name="change">Gives the message.</param>
    /// <param name="showsNow">Whether the needle goes to the end, because that is where the result is.</param>
    private async Task ChangeAsync(Func<string> change, bool showsNow = false)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            Show(await _desktop.Context.RunAsync("timemachine", change), isProblem: false);
            _desktop.Context.Host.Log("timemachine changed something");
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            Show(exception.Message, isProblem: true);
            _desktop.Context.Host.Log("timemachine failed");
        }

        await LoadAsync(showsNow);
        IsBusy = false;
    }

    private void Show(string message, bool isProblem)
    {
        IsProblem = isProblem;
        Message = message.Length > 0 ? message : null;
    }

    private string FormatRestored(int count) => count == 0 ? Texts.NothingToRestore : TextSet.Format(Texts.RestoredCount, count);

    private string Describe(HistoryStep step) => StepDescription.Create(step, Texts, ShortenPath);

    /// <summary>The home directory has a short name, as in the shell.</summary>
    private string ShortenPath(string path)
    {
        string home = _desktop.Session.Account.HomeDirectory.Value;
        return path == home ? "~" : path.StartsWith(home + "/", StringComparison.OrdinalIgnoreCase) ? "~" + path[home.Length..] : path;
    }
}
