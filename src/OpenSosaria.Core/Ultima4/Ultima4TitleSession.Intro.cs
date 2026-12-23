namespace OpenSosaria.Core;

/// <summary>The introduction and the menu. See docs/re/ultima4/title.md.</summary>
public sealed partial class Ultima4TitleSession
{
    private const int ViewWidth = 19, ViewTiles = 5 * ViewWidth, Actors = 32, FirstActor = 1;
    private const int ScreenColumns = 40, FigureWidth = 6, FigureRows = 32, RightFigureColumn = 34;
    private const ushort ReturnKey = 0x1372, NewGameKey = 0x1769, JourneyKey = 0x246A;
    private static readonly byte[] FlowingTiles = [0, 1, 2, 0x4C, 0x44, 0x46, 0x47, 0x45];
    private readonly byte[] actorShown = new byte[Actors], actorTile = new byte[Actors], actorColumn = new byte[Actors], actorRow = new byte[Actors];
    private readonly byte[] viewTiles = new byte[ViewTiles];
    private int leftFigure, rightFigure, figureWait, flowWait = 1, scriptPlace, scriptRest;
    private bool hasFigures, moveFiguresNow;

    // 0eaa, from where the pictures are loaded
    private async Task RunTitle()
    {
        LoadPicture(TitleSheet);
        await ShowIntro();
        hasFigures = true;
        await ShowView();
        ShowMenu();
        while (true)
        {
            var key = await ReadKey(Ultima4TitleInput.Menu);
            if ((byte)key is >= (byte)'A' and <= (byte)'Z')
                key += 'a' - 'A';
            if ((byte)key is > (byte)' ' and < 0x80)
                Report(new Ultima4TextEvent(row, column, ((char)(byte)key).ToString()));
            switch (key)
            {
                case ReturnKey:
                    await ShowView();
                    ShowMenu();
                    break;
                case NewGameKey:
                    Mark(Ultima4TitleMoment.MenuLeft);
                    if (await RunNewGame())
                        return;
                    await ShowScreen();
                    Mark(Ultima4TitleMoment.ViewStarts);
                    break;
                case JourneyKey:
                    Mark(Ultima4TitleMoment.MenuLeft);
                    Outcome = Ultima4TitleOutcome.Journey;
                    return;
                default:
                    Refuse();
                    break;
            }
        }
    }

    private void LoadPicture(string file)
    {
        Report(new Ultima4TitlePictureEvent(file));
        Spend(PictureTime);
    }

    private void Copy(string file, int width, int rows, int fromColumn, int fromRow, int toRow, int toColumn)
    {
        Report(new Ultima4TitleCopyEvent(file, width, rows, fromColumn, fromRow, toColumn, toRow));
        Spend(4 * rows * (width * ByteTime + RowTime));
    }

    private void Point(int atRow, int atColumn, int colour)
    {
        Report(new Ultima4TitlePointEvent(atRow, atColumn, colour));
        Spend(PointTime);
    }

    /// <summary>The signature, two pixels for each of its points (02d1).</summary>
    private async Task Sign(bool slowly)
    {
        const int baseRow = 0xBF, baseColumn = 0x14, colour = 3, pause = 440;
        var points = rules.Table("signature").ToArray();
        for (var i = 0; i + 1 < points.Length && points[i] != 0; i += 2)
        {
            Point(baseRow - points[i + 1], points[i] + baseColumn, colour);
            Point(baseRow - points[i + 1], points[i] + baseColumn + 1, colour);
            if (slowly)
                await ShortPause(pause);
        }
        if (slowly)
            await PauseSeconds(1);
    }

    private const int LineRow = 0x1F, LineStart = 0x56, LineEnd = 0xEE, LineColour = 2;

    // 068c
    private async Task ShowIntro()
    {
        const int linePause = 320, slidePause = 5000, framePause = 4000, viewPause = 680, dissolveSteps = 0x39, dissolveSkip = 0x38;
        await PauseSeconds(1);
        await Sign(slowly: true);
        Copy(TitleSheet, 4, 4, 0x13, 0x11, 0x11, 0x13);
        await PauseSeconds(1);
        for (var x = LineStart; x < LineEnd; x++)
        {
            Point(LineRow, x, LineColour);
            await ShortPause(linePause);
        }
        for (var i = 1; i < 10; i++)
        {
            Copy(TitleSheet, 0x15, i, 9, 0x15, 0x1E - i, 9);
            await ShortPause(slidePause);
        }
        await PauseSeconds(1);
        if (!HasKey())
        {
            for (var i = 1; i <= 5; i++)
            {
                Copy(TitleSheet, 0x0F, i, 0x0E, 5 - i, 0x21, 0x0E);
                await ShortPause(slidePause);
            }
            await PauseSeconds(1);
            for (var i = 0; i < dissolveSteps; i++)
            {
                if (HasKey())
                    i = dissolveSkip;
                Dissolve(i);
                if (Speed > 4)
                    Dissolve(i);
                await Turn();
            }
            await PauseSeconds(1);
        }
        else
        {
            Copy(TitleSheet, 0x1E, 0x2D, 5, 0x22, 0x22, 5);
            Copy(TitleSheet, 0x0F, 5, 0x0E, 0, 0x21, 0x0E);
        }
        // The frame of the view opens from its middle.
        for (var i = 1; i <= 6; i++)
        {
            Copy(TitleSheet, 0x21, i, 3, 0x51, 0x56 - i, 3);
            Copy(TitleSheet, 0x21, i, 3, 0x5D - i, 0x56, 3);
            await ShortPause(framePause);
        }
        // The view unrolls to both sides. It is drawn into the picture, which is copied.
        for (var i = 1; i <= 0x14; i++)
        {
            if (HasKey())
                i = 0x14;
            AnimateActors();
            DrawIntoPicture();
            if (Speed > 4)
                DrawIntoPicture();
            Copy(TitleSheet, i * 2, 0x60, 0x14 - i, 0x60, 0x60, 0x14 - i);
            await ShortPause(viewPause);
            AnimateActors();
            DrawIntoPicture();
        }
        LoadPicture(FigureSheet);
        // The two figures rise.
        for (var i = 1; i <= FigureRows; i++)
        {
            if (HasKey())
                i = FigureRows;
            ShowFigures(i);
            await PlayViewTurn();
            await PlayViewTurn();
        }

        void Dissolve(int level)
        {
            Report(new Ultima4TitleDissolveEvent(TitleSheet, 0x1E, 0x2D, 5, 0x22, 5, 0x22, level));
            Spend(0x1E * 0x2D * DissolveByteTime);
        }

        void DrawIntoPicture()
        {
            Report(new Ultima4TitleViewEvent(rules.Table("view-ground").ToArray(), TitleSheet));
            Spend(ViewTiles * HiddenTileTime);
        }
    }

    /// <summary>The whole screen at once, after a new game that was given up (0bca).</summary>
    private async Task ShowScreen()
    {
        Report(new Ultima4TitleClearEvent(0, 200));
        LoadPicture(TitleSheet);
        await Sign(slowly: false);
        Copy(TitleSheet, 4, 4, 0x13, 0x11, 0x11, 0x13);
        for (var x = LineStart; x < LineEnd; x++)
            Point(LineRow, x, LineColour);
        Copy(TitleSheet, 0x15, 9, 9, 0x15, 0x15, 9);
        Copy(TitleSheet, 0x1E, 0x2D, 5, 0x22, 0x22, 5);
        Copy(TitleSheet, 0x0F, 5, 0x0E, 0, 0x21, 0x0E);
        Copy(TitleSheet, 0x21, 6, 3, 0x51, 0x50, 3);
        Copy(TitleSheet, 0x21, 6, 3, 0x57, 0x56, 3);
        Copy(TitleSheet, ScreenColumns, 0x60, 0, 0x60, 0x60, 0);
        LoadPicture(FigureSheet);
        ShowFigures(FigureRows);
        hasFigures = true;
        ShowMenu();
    }

    // 0b45
    private void ShowMenu()
    {
        ClearMenu();
        PrintAt(14, 2, "intro");
        PrintAt(16, 15, "options");
        PrintAt(17, 11, "return-to-view");
        PrintAt(18, 11, "journey-onward");
        PrintAt(19, 11, "new-game");
        PrintAt(21, 3, "conversion");
        PrintAt(22, 5, "copyright");
        (row, column) = (16, 24);
        hasPointer = true;
    }

    private void ClearMenu() => Report(new Ultima4TitleClearEvent(0x68, 0xB8, InsideFrame: true));

    /// <summary>The two figures beside the title, or their upper rows while they rise.</summary>
    private void ShowFigures(int rows)
    {
        const int leftFrames = 128, rightFrames = 64;
        var frame = rules.Table("left-frames")[leftFigure];
        leftFigure = leftFigure + 1 & leftFrames - 1;
        Copy(FigureSheet, FigureWidth, rows, rules.Table("left-columns")[frame], rules.Table("frame-rows")[frame] + FigureRows - rows, 0, 0);
        frame = rules.Table("right-frames")[rightFigure];
        rightFigure = rightFigure + 1 & rightFrames - 1;
        Copy(FigureSheet, FigureWidth, rows, rules.Table("right-columns")[frame], rules.Table("frame-rows")[frame] + FigureRows - rows, 0,
            RightFigureColumn);
    }

    /// <summary>Moves the figures now and then (019a), and at every look while the view plays.</summary>
    private void MoveFigures()
    {
        const int pace = 200;
        if (moveFiguresNow)
            figureWait = 0;
        if (figureWait-- != 0)
            return;
        figureWait = pace * Speed;
        if (hasFigures)
        {
            drawingRest = FiguresRest;
            ShowFigures(FigureRows);
        }
        else
            drawingRest = PictureRest;
    }

    /// <summary>Plays the battle in the view until a key is pressed (05a4).</summary>
    private async Task ShowView()
    {
        Mark(Ultima4TitleMoment.ViewStarts);
        moveFiguresNow = true;
        hasPointer = false;
        while (!HasKey())
        {
            hasFigures = false;
            await PlayViewTurn();
            await PlayViewTurn();
            hasFigures = true;
        }
        moveFiguresNow = false;
        await ReadKey();
    }

    private async Task PlayViewTurn()
    {
        AnimateActors();
        FollowScript();
        DrawView();
        await Turn();
        for (var i = Speed >> 1; i > 0 && !HasKey(); i--)
        {
            DrawView();
            await Turn();
        }

        void DrawView()
        {
            Report(new Ultima4TitleViewEvent([.. viewTiles]));
            Spend(ViewTiles * TileTime);
        }
    }

    /// <summary>Animates who is in the view, and the water and fires (034d).</summary>
    private void AnimateActors()
    {
        const byte chance = 0xC0;
        for (var i = 0; i < Actors; i++)
        {
            var tile = actorTile[i];
            var last = tile switch
            {
                >= 0x84 and <= 0x8E => 0x8E,
                >= 0x20 and <= 0x2E => 0x2E,
                >= 0x50 and <= 0x5E => 0x5E,
                _ => 0
            };
            if (last != 0)
            {
                if (random.NextFlicker(tile < last) < chance)
                    actorShown[i] = (byte)((actorShown[i] & 1 | tile) ^ 1);
            }
            else if (tile >= 0x90)
            {
                if (random.NextFlicker(false) < chance)
                    actorShown[i] = (byte)(actorShown[i] + 1 & 3 | tile);
            }
            else if (tile != 0x80)
                actorShown[i] = tile;
        }
        if (--flowWait != 0)
            return;
        flowWait = Speed == 1 ? 1 : Speed - 1;
        foreach (var tile in FlowingTiles)
            Report(new Ultima4FlowTileEvent(tile));
        Report(new Ultima4FlickerTilesEvent());
    }

    /// <summary>
    /// Plays the view's script up to its next rest (041a). A step puts someone at a place, takes them away, or shows the
    /// scene for a number of turns. Any other starts the script again.
    /// </summary>
    private void FollowScript()
    {
        const int removes = 7, shows = 8, columnBits = 31;
        if (scriptRest != 0)
        {
            scriptRest--;
            return;
        }
        var script = rules.Table("view-script");
        while (true)
        {
            var (order, actor) = (script[scriptPlace] >> 4, script[scriptPlace] & 15);
            scriptPlace++;
            switch (order)
            {
                case < removes:
                    var pictures = rules.Table("view-pictures");
                    actorRow[actor] = (byte)order;
                    actorColumn[actor] = (byte)(script[scriptPlace] & columnBits);
                    actorShown[actor] = (byte)((script[scriptPlace] >> 5) + pictures[actor]);
                    actorTile[actor] = actor == FirstActor ? pictures[actor] : actorShown[actor];
                    scriptPlace++;
                    break;
                case removes:
                    (actorTile[actor], actorShown[actor]) = (0, 0);
                    break;
                case shows:
                    rules.Table("view-ground").CopyTo(viewTiles);
                    for (var i = 0; i < Actors; i++)
                        if (actorShown[i] != 0)
                            viewTiles[actorRow[i] * ViewWidth + actorColumn[i]] = actorShown[i];
                    scriptRest = actor;
                    return;
                default:
                    scriptPlace = 0;
                    break;
            }
        }
    }
}
