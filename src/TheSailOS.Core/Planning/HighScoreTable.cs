using System.Globalization;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Planning;

/// <summary>The best results of each user, in <c>~/.scores</c>.</summary>
public sealed class HighScoreTable(FileService files, TimeProvider clock) : UserList<HighScore>(files, ".scores")
{
    public const int Places = 5;

    /// <summary>In these games less is better.</summary>
    private const string TimedGames = "minesweeper";

    /// <summary>The best results of a game, the best first.</summary>
    public IReadOnlyList<HighScore> GetBest(ShellSession session, string game) => Rank(Load(session), game);

    /// <summary>Writes a result down if it is among the best.</summary>
    /// <returns>Its place from 1, or <see langword="null"/>.</returns>
    public int? Add(ShellSession session, string game, int points)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (points <= 0)
        {
            return null;
        }

        var added = new HighScore(game, points, DateOnly.FromDateTime(clock.GetLocalNow().DateTime));
        IReadOnlyList<HighScore> best = Rank([.. Load(session), added], game);
        int place = best.ToList().FindIndex(score => ReferenceEquals(score, added));
        if (place < 0)
        {
            return null;
        }

        Change(session, scores => [.. scores.Where(score => score.Game != game), .. best]);
        return place + 1;
    }

    protected override IEnumerable<string> Format(HighScore item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return [item.Game, item.Points.ToString(CultureInfo.InvariantCulture), item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)];
    }

    protected override HighScore? Parse(string[] fields) =>
        fields is [var game, var points, var date]
            && int.TryParse(points, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
            && DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day)
            ? new HighScore(game, parsed, day)
            : null;

    private static IReadOnlyList<HighScore> Rank(IEnumerable<HighScore> scores, string game)
    {
        IEnumerable<HighScore> own = scores.Where(score => score.Game == game);
        return [.. (game.StartsWith(TimedGames, StringComparison.Ordinal) ? own.OrderBy(score => score.Points) : own.OrderByDescending(score => score.Points)).Take(Places)];
    }
}
