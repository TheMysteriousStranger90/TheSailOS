using System.Text;
using TheSailOS.Core.History;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>What the time machine keeps, for how long, and the way to delete it.</summary>
public sealed class TimeMachineSection : SettingsSection
{
    private static readonly char[] s_separators = [',', ';'];

    private readonly FieldViewModel _patterns;
    private HistoryUsage? _usage;

    public TimeMachineSection(SettingsViewModel owner)
        : base(owner)
    {
        _patterns = new FieldViewModel("history-exclude", () => Texts.Patterns) { Width = 360, IsKept = true };
        Add(new ButtonRow(static texts => texts.Settings.OpenTimeMachine, new RowButton("open-timemachine", () => Texts.OpenButton, OpenAsync)));
        Add(new InfoRow(
            static texts => texts.Settings.HistoryNow,
            () => _usage is { } usage ? TextSet.Format(Texts.HistoryNowText, usage.Steps, ByteText.Format(usage.Bytes)) : "…"));
        AddSwitch(static texts => texts.Settings.KeepHistory, "history.enabled");
        AddNumber(static texts => texts.Settings.HistoryRoom, "history.max-mebibytes", [8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096], FormatMebibytes);
        AddNumber(static texts => texts.Settings.HistoryDays, "history.max-days", [1, 7, 14, 30, 60, 90, 180, 365, 3650], days => TextSet.Format(Texts.DaysCount, days));
        AddNumber(static texts => texts.Settings.HistoryFileSize, "history.max-file-mebibytes", [1, 2, 4, 8, 16, 32, 64], FormatMebibytes);
        AddNumber(
            static texts => texts.Settings.SnapshotInterval, "history.snapshot-hours", [0, 1, 3, 6, 12, 24, 48, 168],
            hours => hours == 0 ? Texts.Never : TextSet.Format(Texts.Hours, hours));
        Add(new FormRow(static texts => texts.Settings.HistoryExclude, () => Texts.Save, SaveAsync, _patterns));
        Add(new ButtonRow(static texts => texts.Settings.ForgetHistory, new RowButton("forget-history", () => Texts.Delete, ForgetAsync)));
    }

    private SailPath PatternsFile => Desktop.Session.Resolve("~/" + FileHistory.IgnoreFileName);

    public override void OnShown() => _ = LoadAsync();

    private async Task LoadAsync()
    {
        string patterns = "";
        await Owner.RunAsync(() =>
        {
            _usage = Runtime.System.TimeMachine.Usage;
            if (Runtime.System.Store.FileExists(PatternsFile))
            {
                patterns = Encoding.UTF8.GetString(Runtime.System.Files.ReadAllBytes(Desktop.Session.Identity, PatternsFile));
            }
        });
        _patterns.Text = string.Join(", ", patterns.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Refresh();
    }

    private Task OpenAsync()
    {
        Desktop.ShowApplication(AppCatalog.Find("timemachine")!);
        return Task.CompletedTask;
    }

    private async Task<string?> SaveAsync(IReadOnlyList<string> fields)
    {
        string text = string.Concat(fields[0].Split(s_separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(pattern => pattern + "\n"));
        return await Owner.RunAsync(() => Runtime.System.Files.WriteAllBytes(Desktop.Session.Identity, PatternsFile, Encoding.UTF8.GetBytes(text)))
            ? null
            : Owner.TakeMessage();
    }

    private async Task ForgetAsync()
    {
        if (await Desktop.Root.AskAsync(Texts.ForgetQuestion, Texts.ForgetWarning, Texts.Delete))
        {
            await Owner.RunAsync(() =>
            {
                Runtime.System.TimeMachine.Forget(Desktop.Session.Identity, Desktop.Session.Account.HomeDirectory);
                Runtime.System.Log.Write(EventLevel.Info, Desktop.Session.UserName, "Earlier versions deleted for good");
            });
            await LoadAsync();
        }
    }

    private string FormatMebibytes(int size) => TextSet.Format(Texts.Mebibytes, size);
}
