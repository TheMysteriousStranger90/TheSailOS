using System.Text;

namespace TheSailOS.Core.Storage;

/// <summary>
/// A small text database: a header, one record per line with tab-separated fields, and an end mark that
/// tells a complete file from a damaged one.
/// </summary>
/// <param name="store">The disk.</param>
/// <param name="path">Where the file is.</param>
/// <param name="kind">Names the format and its version in the header.</param>
internal sealed class RecordFile(DiskStore store, SailPath path, string kind)
{
    private const string EndMark = "end";

    private string Header => $"TheSailOS {kind}";

    /// <returns>The records, or <see langword="null"/> when there is no file yet.</returns>
    /// <exception cref="InvalidDataException">The file is not complete or has another format.</exception>
    public IReadOnlyList<string[]>? Load()
    {
        if (!store.FileExists(path))
        {
            return null;
        }

        string[] lines = Encoding.UTF8.GetString(store.ReadAllBytes(path)).Split('\n');
        bool isComplete = lines.Length >= 3 && lines[0] == Header && lines[^2] == EndMark && lines[^1].Length == 0;
        return isComplete
            ? [.. lines[1..^2].Select(line => line.Split('\t'))]
            : throw new InvalidDataException($"{path} is damaged.");
    }

    public void Save(IEnumerable<string[]> records)
    {
        var text = new StringBuilder().Append(Header).Append('\n');
        foreach (string[] fields in records)
        {
            if (fields.Any(field => field.Any(char.IsControl)))
            {
                throw new ArgumentException("A field cannot contain control characters.", nameof(records));
            }

            text.AppendJoin('\t', fields).Append('\n');
        }

        text.Append(EndMark).Append('\n');
        store.WriteAllBytes(path, Encoding.UTF8.GetBytes(text.ToString()));
    }
}
