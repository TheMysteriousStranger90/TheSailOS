using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Games;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Games;

public sealed partial class DoublingViewModel : GameViewModel
{
    public DoublingViewModel(DesktopViewModel desktop)
        : base(desktop) => _ = LoadAsync();

    public DoublingGame Game { get; private set; } = new(Random.Shared);

    public override bool IsOver => Game.IsOver;

    public override string KeysText => Texts.DoublingKeys;

    public override IReadOnlyList<GameFact> Facts => [new(Texts.Points, FormatNumber(Game.Score)), new(Texts.HighestTile, FormatNumber(Game.Highest))];

    protected override string ScoreName => "2048";

    protected override int Points => Game.Score;

    protected override string OverText => Game.Highest >= DoublingGame.Goal ? Texts.YouWin : Texts.GameOver;

    public void Move(Direction direction)
    {
        if (Game.Move(direction))
        {
            NoteChange();
        }
    }

    [RelayCommand]
    public void Undo()
    {
        // When the game is over its result is written down already.
        if (!IsOver && Game.CanUndo)
        {
            Game.Undo();
            NoteChange();
        }
    }

    protected override void Reset() => Game = new DoublingGame(Random.Shared);
}
