using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Planning;

/// <summary>The alarms of each user, in <c>~/.alarms</c>.</summary>
public sealed class AlarmBook(FileService files) : UserList<Alarm>(files, ".alarms")
{
    protected override IEnumerable<string> Format(Alarm item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return
        [
            item.Time.ToString("HH:mm", CultureInfo.InvariantCulture),
            ((int)item.Days).ToString(CultureInfo.InvariantCulture),
            item.IsOn ? "on" : "off",
            OneLine(item.Text),
        ];
    }

    protected override Alarm? Parse(string[] fields) =>
        fields is [var time, var days, var state, var text]
            && TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly parsed)
            && int.TryParse(days, NumberStyles.None, CultureInfo.InvariantCulture, out int mask) && mask <= (int)AlarmDays.EveryDay
            ? new Alarm(parsed, (AlarmDays)mask, text, state == "on")
            : null;
}
