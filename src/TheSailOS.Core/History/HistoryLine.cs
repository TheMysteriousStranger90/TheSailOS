using System.Globalization;
using System.Text;
using TheSailOS.Core.Security;

namespace TheSailOS.Core.History;

/// <summary>
/// A line of the file with the history: one change, or the note that everything before a step is gone. Each line begins
/// with a checksum, because a power failure may leave half of the last one.
/// </summary>
internal static class HistoryLine
{
    private const int ChecksumLength = 8;
    private const string PruneMark = "first";
    private const int FieldCount = 13;

    public static string Format(HistoryStep step, HistoryChange change) => Sign(string.Join('\t',
    [
        Number(step.Id),
        Number(step.Time.ToUnixTimeSeconds()),
        step.User,
        step.Kind.ToString(),
        Number(step.Reference),
        change.Kind.ToString(),
        change.Subject,
        change.Detail,
        change.Hash,
        Number(change.Size),
        change.Ownership?.Owner ?? "",
        change.Ownership?.Group ?? "",
        change.Ownership?.Permissions.ToString() ?? "",
    ]));

    public static string FormatPrune(int firstId) => Sign($"{PruneMark}\t{Number(firstId)}");

    /// <returns>Whether the line is complete. It has either a step with one change or the first step that is left.</returns>
    public static bool TryParse(string line, out HistoryStep? step, out int firstId)
    {
        step = null;
        firstId = 0;
        if (line.Length <= ChecksumLength || line[..ChecksumLength] != Checksum(line[ChecksumLength..]))
        {
            return false;
        }

        string[] fields = line[ChecksumLength..].Split('\t');
        if (fields is [PruneMark, var first])
        {
            return int.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out firstId);
        }

        if (fields.Length != FieldCount
            || !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            || !long.TryParse(fields[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long seconds)
            || !Enum.TryParse(fields[3], out StepKind stepKind)
            || !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out int reference)
            || !Enum.TryParse(fields[5], out ChangeKind kind)
            || !long.TryParse(fields[9], NumberStyles.None, CultureInfo.InvariantCulture, out long size))
        {
            return false;
        }

        var change = new HistoryChange(kind, fields[6])
        {
            Detail = fields[7],
            Hash = fields[8],
            Size = size,
            Ownership = PermissionSet.TryParse(fields[12], out PermissionSet permissions) ? new Ownership(fields[10], fields[11], permissions) : null,
        };
        step = new HistoryStep(id, DateTimeOffset.FromUnixTimeSeconds(seconds), fields[2], stepKind, reference, [change]);
        return true;
    }

    private static string Sign(string text) => Checksum(text) + text + "\n";

    private static string Checksum(string text) => Convert.ToHexString(Sha256.Compute(Encoding.UTF8.GetBytes(text)).AsSpan(0, ChecksumLength / 2));

    private static string Number(long number) => number.ToString(CultureInfo.InvariantCulture);
}
