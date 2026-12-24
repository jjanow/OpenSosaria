namespace OpenSosaria.Core;

/// <summary>
/// The show under the title: four scenes of 4 rows by 19 tiles, played by a script in MISCMAPS.DAT, until a key ends it
/// (FONT_e684).
/// </summary>
public sealed partial class Ultima5Session
{
    private const int ShowLength = 2000, ShowScript = 0x200, ShowRows = 4, ShowColumns = 19, ShowTop = 7, SceneLength = 0x80;
    /// <summary>Rows of the map's memory that hold what lies under the figures, and the figures' own tiles (6708, 6688).</summary>
    private const int GroundRows = 8, FigureRows = 4;
    /// <summary>A cell that a gate is drawn in, a figure that is just appearing, and what a gate stands and leaves on.</summary>
    private const byte LeftAlone = 0xFE, Appearing = 0x16, OpenGate = 0xDC, Grass = 5;
    private byte[] show = [];
    /// <summary>The columns shown while a scene opens from its middle, whether it opened on the last turn, and the scene.</summary>
    private int showLeft, showRight, showScene, showBeat;
    private bool showRests;

    /// <summary>The steps of the show's script, by their numbers in it.</summary>
    private enum ShowStep
    {
        Place, Remove, Move, Wait, RaiseGate, SinkGate, Scene, Appear, Vanish, Restart, SetGround, Shoot, RemoveAll, MoveAndWait, Repeat, EndRepeat
    }

    private byte Script(int position) => position < show.Length ? show[position] : byte.MaxValue;

    internal async Task RunShow()
    {
        (goingSteps, going) = (0, null);
        (showLeft, showRight, showRests) = (9, 9, false);
        ClearMenuTitle(199);
        if (State.Location != HoldsShow)
            show = files.Read("MISCMAPS.DAT").AsSpan(rules.FilePlace("title-show")).ToArray();
        State.Location = HoldsShow;
        int gateColumn = 0, gateRow = 0, repeats = 0, repeatFrom = 0;
        for (var position = ShowScript; position < ShowLength; position++)
        {
            var step = Script(position);
            var isOver = false;
            switch ((ShowStep)step)
            {
                case ShowStep.Place:
                    var figure = NextFigure();
                    figure.Tile = figure.Shown = Next();
                    figure.X = Next();
                    figure.Y = Next();
                    figure.Animation = 0;
                    break;
                case ShowStep.Remove:
                    figure = NextFigure();
                    figure.Tile = figure.Shown = figure.Animation = 0;
                    UncoverGround(figure);
                    break;
                case ShowStep.Move:
                    MoveFigure();
                    break;
                case ShowStep.MoveAndWait:
                    MoveFigure();
                    isOver = await PlayShow(7);
                    break;
                case ShowStep.Wait:
                    isOver = await PlayShow(Next());
                    break;
                case ShowStep.RaiseGate:
                    (gateColumn, gateRow) = (Next(), Next());
                    SetGround(gateColumn, gateRow, LeftAlone);
                    for (var height = 1; height < 16 && !isOver; height++)
                        isOver = await ShowGate(height);
                    if (isOver)
                        break;
                    SetGround(gateColumn, gateRow, OpenGate);
                    isOver = await PlayShow(2);
                    break;
                case ShowStep.SinkGate:
                    SetGround(gateColumn, gateRow, LeftAlone);
                    for (var height = 15; height > 0 && !isOver; height--)
                        isOver = await ShowGate(height);
                    if (isOver)
                        break;
                    SetGround(gateColumn, gateRow, Grass);
                    isOver = await PlayShow(2);
                    break;
                case ShowStep.Scene:
                    ChooseScene(Next());
                    break;
                case ShowStep.Appear or ShowStep.Vanish:
                    figure = NextFigure();
                    var tile = figure.Tile;
                    if (HasTownsLayout)
                    {
                        going = (figure.X, figure.Y, (ShowStep)step == ShowStep.Appear ? ObjectTiles | tile : Ground(figure.X, figure.Y));
                        break;
                    }
                    figure.Tile = figure.Shown = Appearing;
                    isOver = await DissolveInShow(figure, (ShowStep)step == ShowStep.Appear ? ObjectTiles | tile : Ground(figure.X, figure.Y));
                    if (!isOver)
                        figure.Tile = figure.Shown = tile;
                    break;
                case ShowStep.Restart:
                    position = ShowScript - 1;
                    break;
                case ShowStep.SetGround:
                    tile = Next();
                    SetGround(Next(), Next(), tile);
                    break;
                case ShowStep.Shoot:
                    isOver = await Shoot();
                    if (isOver)
                        break;
                    position++;
                    figure = NextFigure();
                    // The FM Towns edition places it by the game's view (253d4), so it flashes a cell above the figure.
                    DrawTile(figure.Y + ShowTop - (HasTownsLayout ? 1 : 0), figure.X, 0);
                    Noise(4000, 1200, 1);
                    isOver = await PlayShow(3);
                    break;
                case ShowStep.RemoveAll:
                    for (var i = 0; i < Ultima5Object.Count; i++)
                        State.Object(i).Tile = State.Object(i).Shown = State.Object(i).Animation = 0;
                    break;
                case ShowStep.Repeat:
                    repeats = Next();
                    repeatFrom = position;
                    break;
                case ShowStep.EndRepeat:
                    if (--repeats != 0)
                        position = repeatFrom;
                    break;
            }
            if (isOver || await LookForKey() != 0)
                return;

            byte Next() => Script(++position);
            Ultima5Object NextFigure() => State.Object(Next());
            void MoveFigure()
            {
                var moved = NextFigure();
                var (x, y) = rules.ShowStep(Next());
                UncoverGround(moved);
                moved.X += (byte)x;
                moved.Y += (byte)y;
            }
        }

        Task<bool> ShowGate(int height)
        {
            Draw(Ultima5Drawing.Flow, height, gateColumn, gateRow + ShowTop, 1);
            return PlayShow(1);
        }
    }

    private byte Ground(int column, int row) => State.Cells[(row + GroundRows) * Ultima5State.MapSide + column];
    private void SetGround(int column, int row, byte tile) =>
        State.Cells[(row + GroundRows) * Ultima5State.MapSide + column] = State.Cells[row * Ultima5State.MapSide + column] = tile;
    private void UncoverGround(Ultima5Object figure) => State.Cells[figure.Y * Ultima5State.MapSide + figure.X] = Ground(figure.X, figure.Y);

    /// <summary>Sets a scene. It opens from its middle over the next turns (FONT_e5f8).</summary>
    private void ChooseScene(int scene)
    {
        ShowBottomTitle(text["scene", scene]);
        for (var column = 0; column < ShowColumns; column++)
            for (var row = 0; row < ShowRows; row++)
                SetGround(column, row, Script(scene * SceneLength + row * Ultima5State.MapSide + column));
        (showLeft, showRight, showRests, showScene) = (9, 9, false, scene);
    }

    /// <summary>A number of turns of the show (FONT_e4dc). True when a key ended it.</summary>
    private async Task<bool> PlayShow(int turns)
    {
        const int thunder = 2, march = 3, beats = 8;
        do
        {
            Animate();
            DissolveMeanwhile();
            MoveFlames();
            for (var i = 0; i < Ultima5Object.Count; i++)
                if (State.Object(i) is { Tile: not 0 } figure)
                {
                    State.Cells[figure.Y * Ultima5State.MapSide + figure.X] = 0;
                    State.Cells[(figure.Y + FigureRows) * Ultima5State.MapSide + figure.X] = figure.Shown;
                }
            for (var column = showLeft; column <= showRight; column++)
                for (var row = 0; row < ShowRows; row++)
                    if (State.Cells[row * Ultima5State.MapSide + column] is not LeftAlone and var tile && !(going is var (x, y, _) && (x, y) == (column, row)))
                        ShowCell(row, column, tile);
            if (showLeft != 0 && showRests)
                (showLeft, showRight) = (showLeft - 1, showRight + 1);
            showRests = !showRests;
            if (await LookForKey() != 0)
                return true;
            if (turns != 0)
                Pause(1);
            if (showScene == thunder)
                Noise(10000, 60, 20);
            else if (showScene == march)
            {
                showBeat = (showBeat + 1) % beats;
                if (showBeat is 0 or beats / 2)
                {
                    Cue(Ultima5Cue.Clock, showBeat == 0 ? 0 : 1);
                    Tone(3, showBeat == 0 ? 3000 : 2000);
                }
            }
        }
        while (--turns != 0);
        return false;
    }

    /// <summary>One cell of the show (FONT_e482).</summary>
    private void ShowCell(int row, int column, byte tile)
    {
        if (tile != 0)
            DrawTile(row + ShowTop, column, State.Frames[tile]);
        else if (State.Cells[(row + FigureRows) * Ultima5State.MapSide + column] is not Appearing and var figure)
            DrawTile(row + ShowTop, column, ObjectTiles | figure);
    }

    /// <summary>A figure comes or goes dot by dot while the show goes on (routine 1068).</summary>
    private async Task<bool> DissolveInShow(Ultima5Object figure, int tile)
    {
        const int steps = 0x100, betweenTurns = 8;
        for (var step = 0; step < steps;)
        {
            Draw(Ultima5Drawing.Dissolve, figure.X, figure.Y + ShowTop, tile, step++, 1);
            Draw(Ultima5Drawing.Dissolve, figure.X, figure.Y + ShowTop, tile, step++, 1);
            if (step < steps && step % betweenTurns == 0 && await PlayShow(1))
                return true;
        }
        return false;
    }

    /// <summary>The figure that comes or goes while the script runs on, and how many of its 256 steps are shown (25e18). Only the FM Towns layout uses it.</summary>
    private (int X, int Y, int Tile)? going;
    private int goingSteps;

    /// <summary>
    /// A quarter of the figure at each turn (25e4c). When another one follows before it is done, that one goes on with the steps reached, and the
    /// former is there, or gone, at once.
    /// </summary>
    private void DissolveMeanwhile()
    {
        const int steps = 0x100, inTurn = steps / 4;
        if (going is not var (x, y, tile))
            return;
        goingSteps += inTurn;
        for (var step = 0; step < goingSteps; step++)
            Draw(Ultima5Drawing.Dissolve, x, y + ShowTop, tile, step, 1);
        if (goingSteps == steps)
            (goingSteps, going) = (0, null);
    }

    /// <summary>A bolt of five pieces crosses the scene.</summary>
    private async Task<bool> Shoot()
    {
        const int pieces = 5;
        for (var i = 0; i < pieces; i++)
        {
            if (await PlayShow(1))
                return true;
            int x = 128 + i * 9, y = 152 + i * 3;
            SetColour(White);
            Line(x, y, x + 9, y + 3);
            Line(x, y + 1, x + 9, y + 4);
        }
        return false;
    }
}
