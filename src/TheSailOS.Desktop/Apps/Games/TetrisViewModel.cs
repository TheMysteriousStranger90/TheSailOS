using TheSailOS.Core.Games;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Games;

public sealed class TetrisViewModel : GameViewModel
{
    private TimeSpan _waited;

    public TetrisViewModel(DesktopViewModel desktop)
        : base(desktop) => _ = LoadAsync();

    public TetrisGame Game { get; private set; } = new(Random.Shared);

    public override bool HasClock => true;

    public override bool IsOver => Game.IsOver;

    public override string KeysText => Texts.TetrisKeys;

    public override IReadOnlyList<GameFact> Facts =>
    [
        new(Texts.Points, FormatNumber(Game.Score)), new(Texts.RowsText, FormatNumber(Game.Lines)), new(Texts.GameLevel, FormatNumber(Game.Level)),
    ];

    protected override string ScoreName => "tetris";

    protected override int Points => Game.Score;

    public void Move(int columns) => Do(() => Game.Move(columns));

    public void Rotate() => Do(() => Game.Rotate());

    public void Fall() => Do(() => Game.Fall());

    public void Drop() => Do(Game.Drop);

    public override void Tick(TimeSpan time)
    {
        _waited += time;
        if (IsRunning && _waited >= Game.FallInterval)
        {
            _waited = TimeSpan.Zero;
            Game.Fall();
            NoteChange();
        }
    }

    protected override void Reset()
    {
        Game = new TetrisGame(Random.Shared);
        _waited = TimeSpan.Zero;
    }

    private void Do(Action action)
    {
        if (IsRunning)
        {
            action();
            NoteChange();
        }
    }
}
