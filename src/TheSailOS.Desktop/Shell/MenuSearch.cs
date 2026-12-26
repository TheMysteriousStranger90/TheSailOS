using System.Text;
using TheSailOS.Core.Input;

namespace TheSailOS.Desktop.Shell;

/// <summary>Finds menu entries by what the user types, also in another language or in the wrong keyboard layout.</summary>
public static class MenuSearch
{
    private const int NotFound = 0;

    public static IReadOnlyList<MenuEntry> Find(IReadOnlyList<MenuEntry> entries, string query)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(query);

        string text = Normalize(query);
        if (text.Length == 0)
        {
            return entries;
        }

        // "фищге" is "about" with the Russian layout still on.
        string[] readings = [text, .. GetOtherLayouts(text)];
        return
        [
            .. entries
                .Select(entry => (Entry: entry, Score: readings.Select((reading, i) => (2 * Score(entry, reading)) - (i > 0 ? 1 : 0)).Max()))
                .Where(match => match.Score > NotFound)
                .OrderByDescending(match => match.Score)
                .Select(match => match.Entry),
        ];
    }

    private static int Score(MenuEntry entry, string text)
    {
        string title = Normalize(entry.Title);
        if (title.StartsWith(text, StringComparison.Ordinal))
        {
            return 6;
        }

        if (HasWord(title, text))
        {
            return 5;
        }

        string[] keywords = [.. entry.Keywords.Select(Normalize)];
        if (keywords.Any(keyword => keyword.StartsWith(text, StringComparison.Ordinal)))
        {
            return 4;
        }

        if (keywords.Any(keyword => HasWord(keyword, text)))
        {
            return 3;
        }

        return title.Contains(text, StringComparison.Ordinal) ? 2 : HasWord(Normalize(entry.Description), text) ? 1 : NotFound;
    }

    private static bool HasWord(string text, string start)
    {
        for (int i = text.IndexOf(start, StringComparison.Ordinal); i >= 0; i = text.IndexOf(start, i + 1, StringComparison.Ordinal))
        {
            if (i == 0 || !char.IsLetterOrDigit(text[i - 1]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Small letters, no accents and no ё, because people leave them out.</summary>
    private static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (char character in text.Trim())
        {
            result.Append(char.ToLowerInvariant(character) switch
            {
                'à' or 'á' => 'a',
                'è' or 'é' => 'e',
                'ì' or 'í' => 'i',
                'ò' or 'ó' => 'o',
                'ù' or 'ú' => 'u',
                'ё' => 'е',
                '’' => '\'',
                char other => other,
            });
        }

        return result.ToString();
    }

    /// <summary>What the same keys would have typed in the other layouts.</summary>
    private static IEnumerable<string> GetOtherLayouts(string text)
    {
        foreach (KeyboardLayoutDefinition from in KeyboardLayouts.All)
        {
            foreach (KeyboardLayoutDefinition to in KeyboardLayouts.All.Where(layout => layout != from))
            {
                string other = Normalize(string.Concat(text.Select(character => Translate(character, from, to))));
                if (other != text)
                {
                    yield return other;
                }
            }
        }
    }

    private static char Translate(char character, KeyboardLayoutDefinition from, KeyboardLayoutDefinition to)
    {
        for (int i = 0; i < from.Keys.Count; i++)
        {
            if (from.Keys[i].Normal == character)
            {
                return to.Keys[i].Normal;
            }
        }

        return character;
    }
}
