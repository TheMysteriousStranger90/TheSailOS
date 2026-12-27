using System.Globalization;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Web;

/// <summary>The downloads of each user, in <c>~/.downloads</c>.</summary>
internal sealed class DownloadList(FileService files) : UserList<Download>(files, ".downloads")
{
    /// <summary>The number is a part of the name of a file, and users can write what they like into the list.</summary>
    public static bool IsId(string text) => text.Length == 16 && text.All(char.IsAsciiHexDigitUpper);

    protected override IEnumerable<string> Format(Download item) =>
    [
        item.Id,
        item.State.ToString(),
        item.Address.AbsoluteUri,
        item.Target.Value,
        item.Total?.ToString(CultureInfo.InvariantCulture) ?? "",
        OneLine(item.Version ?? ""),
        item.Checksum ?? "",
        item.IsChecked ? "checked" : "",
        OneLine(item.Error ?? ""),
    ];

    protected override Download? Parse(string[] fields)
    {
        if (fields is not [var id, var state, var address, var target, var total, var version, var checksum, var isChecked, var error]
            || !IsId(id)
            || !Enum.TryParse(state, out DownloadState parsedState)
            || !WebAddress.TryParse(address, out Uri? parsedAddress)
            || TryParsePath(target) is not { } parsedTarget)
        {
            return null;
        }

        long? parsedTotal = long.TryParse(total, NumberStyles.None, CultureInfo.InvariantCulture, out long number) ? number : null;
        return new Download(id, parsedAddress, parsedTarget)
        {
            // What was running when the power went off waits for the user.
            State = parsedState is DownloadState.Done or DownloadState.Failed ? parsedState : DownloadState.Paused,
            Total = parsedTotal,
            Received = parsedState == DownloadState.Done ? parsedTotal ?? 0 : 0,
            Version = version.Length > 0 ? version : null,
            Checksum = checksum.Length > 0 ? checksum : null,
            IsChecked = isChecked.Length > 0,
            Error = error.Length > 0 ? error : null,
        };
    }

    private static SailPath? TryParsePath(string text)
    {
        try
        {
            return SailPath.Parse(text);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
