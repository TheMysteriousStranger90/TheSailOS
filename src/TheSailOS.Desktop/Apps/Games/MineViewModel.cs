using TheSailOS.Core.Games;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Games;

/// <summary>Minesweeper against the clock.</summary>
public sealed class MineViewModel : GameViewModel
{
    private TimeSpan _time;

    public MineViewModel(DesktopViewModel desktop)
        : base(desktop, 0, 1, 2) => _ = LoadAsync();

    public MineGame Game { get; private set; } = new(MineLevel.All[0], Random.Shared);

    /// <summary>The field that the arrow keys have chosen, or <see langword="null"/>.</summary>
    public Cell? Cursor { get; private set; }

    /// <summary>The time begins with the first field.</summary>
    public override bool HasClock => Game.IsStarted;

    public override bool IsOver => Game.IsOver;

    public override string KeysText => Texts.MinesKeys;

    public override IReadOnlyList<GameFact> Facts => [new(Texts.MinesLeft, FormatNumber(Game.MinesLeft)), new(Texts.PlayedTime, FormatTime((int)_time.TotalSeconds))];

    protected override string ScoreName => Game.Level.Name;

    protected override int Points => Game.IsWon ? Math.Max(1, (int)_time.TotalSeconds) : 0;

    protected override string OverText => Game.IsWon ? Texts.YouWin : Texts.GameOver;

    public void Open(Cell cell) => Do(() => Game.Open(cell));

    public void ToggleFlag(Cell cell) => Do(() => Game.ToggleFlag(cell));

    public void MoveCursor(int columns, int rows)
    {
        Cell old = Cursor ?? new Cell(Game.Level.Width / 2, Game.Level.Height / 2);
        Cursor = new Cell(Math.Clamp(old.Column + columns, 0, Game.Level.Width - 1), Math.Clamp(old.Row + rows, 0, Game.Level.Height - 1));
        NoteChange();
    }

    public override void Tick(TimeSpan time)
    {
        if (IsRunning)
        {
            int before = (int)_time.TotalSeconds;
            _time += time;
            if ((int)_time.TotalSeconds != before)
            {
                NoteTime();
            }
        }
    }

    protected override string FormatPoints(int points) => FormatTime(points);

    protected override void Reset()
    {
        Game = new MineGame(MineLevel.All[Level], Random.Shared);
        Cursor = null;
        _time = TimeSpan.Zero;
    }

    private void Do(Action action)
    {
        if (!IsPaused && !IsOver)
        {
            action();
            NoteChange();
        }
    }
}
