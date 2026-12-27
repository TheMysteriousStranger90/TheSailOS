using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Time;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class ClockSection : SettingsSection
{
    /// <summary>The differences to UTC that are used somewhere, in minutes and without summer time.</summary>
    private static readonly int[] s_zones =
    [
        -720, -660, -600, -570, -540, -480, -420, -360, -300, -240, -210, -180, -120, -60, 0, 60, 120, 180, 210, 240, 270, 300, 330, 345, 360,
        390, 420, 480, 525, 540, 570, 600, 630, 660, 720, 765, 780, 840,
    ];

    public ClockSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new InfoRow(static texts => texts.Settings.Now, () =>
        {
            DateTimeOffset now = Runtime.Clock.GetLocalNow();
            return $"{Context.Texts.FormatDate(now)} {now.ToString("yyyy, HH:mm:ss", CultureInfo.InvariantCulture)}";
        }));
        AddToggle(
            static texts => texts.Settings.Uses12Hours,
            static preferences => preferences.Uses12Hours,
            static (preferences, value) => preferences with { Uses12Hours = value });
        AddToggle(
            static texts => texts.Settings.ShowsSeconds,
            static preferences => preferences.ShowsSeconds,
            static (preferences, value) => preferences with { ShowsSeconds = value });
        AddToggle(
            static texts => texts.Settings.ShowsDate,
            static preferences => preferences.ShowsDate,
            static (preferences, value) => preferences with { ShowsDate = value });
        Add(new ToggleRow(static texts => texts.Settings.AutomaticTime, () => Runtime.Services.IsRunning(Runtime.Time.Name), SwitchServiceAsync) { IsSystem = true });
        Add(new InfoRow(static texts => texts.Settings.LastTimeCheck, () => Runtime.Time.LastSuccess is { } last
            ? TimeZoneInfo.ConvertTime(last, Runtime.Clock.LocalTimeZone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            : Texts.Never));
        AddNumber(static texts => texts.Settings.Zone, "time.zone-minutes", s_zones, FormatZone);
        AddSwitch(static texts => texts.Settings.Summer, "time.summer");
        AddSwitch(static texts => texts.Settings.AutomaticZone, "time.zone-automatic");
        Add(new FormRow(static texts => texts.Settings.SetClock, () => Texts.Set, SetAsync, new FieldViewModel("clock", () => Texts.DateAndTime))
        {
            IsSystem = true,
        });
    }

    private static string FormatZone(int minutes) => string.Create(
        CultureInfo.InvariantCulture, $"UTC{(minutes < 0 ? '−' : '+')}{Math.Abs(minutes) / 60:00}:{Math.Abs(minutes) % 60:00}");

    /// <summary>Also for the next start, or the clock would be changed again then.</summary>
    private Task<bool> SwitchServiceAsync(bool isOn) => Owner.RunSystemAsync(administrator =>
    {
        string name = Runtime.Time.Name;
        Runtime.Services.SetEnabled(name, isOn);
        if (isOn != Runtime.Services.IsRunning(name))
        {
            if (isOn)
            {
                Runtime.Services.Start(name);
            }
            else
            {
                Runtime.Services.Stop(name);
            }
        }

        Runtime.System.Log.Write(EventLevel.Info, administrator, $"Automatic time turned {(isOn ? "on" : "off")}");
    });

    private async Task<string?> SetAsync(IReadOnlyList<string> fields)
    {
        if (!TimeInput.TryParse(fields[0], out DateTime local))
        {
            return Texts.TimeInvalid;
        }

        bool isDone = await Owner.RunSystemAsync(administrator =>
        {
            Runtime.Clock.Set(local);
            Runtime.System.Log.Write(EventLevel.Info, administrator, "The clock was set");
        });
        return isDone ? null : Owner.TakeMessage();
    }
}
