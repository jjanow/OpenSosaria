namespace OpenSosaria.Core;

/// <summary>The cells around the party, the view and what moves in it. See docs/re/ultima4/program-map.md, "The view".</summary>
public sealed partial class Ultima4Session
{
    internal const int MapSize = 32, ViewSize = 11, ViewCentre = 60;
    private const int Block = 16, WorldBlock = 32, WorldBlocks = 8;
    private const byte Unseen = 0x7E, Outside = 4;
    private static readonly byte[] FlowingTiles = [0, 1, 2, 0x4C, 0x44, 0x46, 0x47, 0x45];
    private readonly byte[] britannia;

    /// <summary>The 32 by 32 cells of the towne, or of Britannia around the party (8742). A dungeon's cells use the first 512.</summary>
    internal byte[] Cells { get; } = new byte[MapSize * MapSize];
    /// <summary>Which sixteenth of Britannia the cells start at (95a5, 95a6), and the party's place in them (959c, 959d).</summary>
    internal (byte X, byte Y) Origin { get; set; }
    internal (byte X, byte Y) Local { get; set; }
    /// <summary>The view as shown: what is out of sight is black (96f9).</summary>
    public byte[] Shown { get; } = new byte[ViewSize * ViewSize];
    /// <summary>Whether walls hide what is behind them (9440). They do not from the balloon.</summary>
    internal bool HasLineOfSight { get; set; }
    /// <summary>The tiles under and beside the party (9444, 95aa, 95c3, 959e, 95c2).</summary>
    internal byte Under { get; set; }
    internal byte NorthTile { get; private set; }
    internal byte SouthTile { get; private set; }
    internal byte EastTile { get; private set; }
    internal byte WestTile { get; private set; }
    /// <summary>A tile drawn over the view, for something in flight (95ae at 95b0, 95b1). Zero for none.</summary>
    internal byte Effect { get; set; }
    internal (byte X, byte Y) EffectAt { get; set; }
    /// <summary>The open moongate's place and picture (9445, 9448, 9141).</summary>
    internal (byte X, byte Y) MoonGate { get; private set; }
    internal byte MoonGateTile { get; private set; }

    private int flowWait, windWait, moonWait, balloonWait;
    private byte moonStep, trammelStep, feluccaStep;

    /// <summary>
    /// How far the moons are (1664 to 1666). The program starts them at zero, so that those of a saved game begin anew.
    /// </summary>
    internal (byte Step, byte Trammel, byte Felucca) MoonSteps
    {
        get => (moonStep, trammelStep, feluccaStep);
        set => (moonStep, trammelStep, feluccaStep) = value;
    }

    /// <summary>Loads the cells around the party from Britannia (routine 26b6).</summary>
    internal void LoadSurroundings()
    {
        var inside = Party.Location >= Ultima4Places.FirstDungeon;
        var (originX, localX) = Split(inside ? Party.OtherX : Party.X);
        var (originY, localY) = Split(inside ? Party.OtherY : Party.Y);
        (Origin, Local) = ((originX, originY), (localX, localY));
        LoadCells();

        static (byte Origin, byte Local) Split(byte place) => (place & 15) < 8 ?
            ((byte)((place >> 4) - 1 & 15), (byte)((place & 15) + Block)) : ((byte)(place >> 4), (byte)(place & 15));
    }

    /// <summary>Loads the four sixteenths that start at <see cref="Origin"/>.</summary>
    private void LoadCells()
    {
        for (var row = 0; row < MapSize; row++)
            for (var column = 0; column < MapSize; column++)
                Cells[row * MapSize + column] = Britannia((byte)(Origin.X * Block + column), (byte)(Origin.Y * Block + row));
    }

    /// <summary>
    /// Puts the moongate where the saved phases say, as the program's start does. The moons go on from those phases, which
    /// the program forgets to do.
    /// </summary>
    internal void PrepareMoonGate()
    {
        MoonGate = (rules.MoonGate(Party.Trammel).X, rules.MoonGate(Party.Felucca).Y);
        if (PlaysAsProgram)
            return;
        var (trammel, felucca) = (Party.Trammel & MoonPhases - 1, Party.Felucca & MoonPhases - 1);
        // Felucca is three times as fast, so its phase tells how far Trammel is in its own. Phases that never meet start whole.
        (trammelStep, feluccaStep) = ((byte)(trammel * PhaseSteps), (byte)(felucca * PhaseSteps));
        for (var step = 0; step < GateCloses; step += TrammelPace)
        {
            var steps = trammel * PhaseSteps + step;
            if ((steps * FeluccaPace / PhaseSteps & MoonPhases - 1) != felucca)
                continue;
            (trammelStep, feluccaStep) = ((byte)steps, (byte)(steps * FeluccaPace));
            break;
        }
        MoonGate = rules.MoonGate(trammel);
        if ((trammelStep & PhaseSteps - 1) != 0)
            MoonGateTile = Ultima4WorldTiles.OpenGate;
    }

    private const int MoonPhases = 8, PhaseSteps = 32, TrammelPace = 2, FeluccaPace = 3, GateCloses = PhaseSteps - TrammelPace;

    /// <summary>A cell of WORLD.MAP, which is stored in 64 blocks of 32 by 32.</summary>
    internal byte Britannia(byte x, byte y) => britannia[
        (y / WorldBlock * WorldBlocks + x / WorldBlock) * WorldBlock * WorldBlock + y % WorldBlock * WorldBlock + x % WorldBlock];

    // Routine 3dc8, scene 1
    private void RedrawOutdoors()
    {
        if (Party.Transport == Ultima4Places.Balloon && Party.Lit != 0)
            DriftBalloon();
        TurnWind();
        AnimateObjects();
        MoveMoons();
        for (var row = 0; row < ViewSize; row++)
            for (var column = 0; column < ViewSize; column++)
                View[row * ViewSize + column] = Cells[(Local.Y - 5 + row) * MapSize + Local.X - 5 + column];
        CompleteView();
    }

    // Routine 3b83
    private void RedrawBuilding()
    {
        AnimateObjects();
        for (var row = 0; row < ViewSize; row++)
            for (var column = 0; column < ViewSize; column++)
            {
                var (x, y) = (Party.X - 5 + column, Party.Y - 5 + row);
                View[row * ViewSize + column] = x is < 0 or >= MapSize || y is < 0 or >= MapSize ? Outside : Cells[y * MapSize + x];
            }
        CompleteView();
        TurnWind();
    }

    /// <summary>Blows the balloon on with the wind (routine 3c08).</summary>
    private void DriftBalloon()
    {
        if (balloonWait-- != 0)
            return;
        balloonWait = Speed;
        Party.Moves++;
        BlowBalloon();
    }

    partial void BlowBalloon();

    /// <summary>Animates the objects of the place (routine 3605).</summary>
    private void AnimateObjects()
    {
        // The program looks up how rarely a slow machine animates; a fast one nearly always does.
        ReadOnlySpan<byte> chances = [0, 0xC0, 0x60, 0x3C, 0x24, 0x14, 0x0C, 0x08];
        var chance = Speed < chances.Length ? chances[Speed] : 0xFF;
        for (var i = 0; i < Ultima4Objects.Count; i++)
        {
            var tile = Objects.Tile[i];
            var last = tile switch
            {
                >= 0x84 and <= 0x8E => 0x8E,
                >= 0x20 and <= 0x2E => 0x2E,
                >= 0x50 and <= 0x5E => 0x5E,
                _ => 0
            };
            if (last != 0)
            {
                if ((Random.NextFlicker(tile < last) & 1) != 0 && Random.NextFlicker(false) < chance)
                    Objects.Shown[i] = (byte)((Objects.Shown[i] & 1 | tile) ^ 1);
            }
            else if (tile >= 0x90)
            {
                if (Random.NextFlicker(false) < chance)
                    Objects.Shown[i] = (byte)(Objects.Shown[i] + 1 & 3 | tile);
            }
            else if (tile != 0x80)
                Objects.Shown[i] = tile;
        }
        FlowTiles();
    }

    /// <summary>Moves water, fields and fires on (routine 34ea).</summary>
    private void FlowTiles()
    {
        if (flowWait-- != 0)
            return;
        flowWait = Speed - 1;
        foreach (var tile in FlowingTiles)
            Report(new Ultima4FlowTileEvent(tile));
    }

    /// <summary>Turns the wind now and then and writes it below the view (routine 35c7).</summary>
    private void TurnWind()
    {
        if (windWait-- == 0)
        {
            windWait = Speed - 1;
            if ((Random.Next() & 0xFC) == 0)
                Wind = (Random.Next() & 2) + Wind - 1 & 3;
        }
        PutDirection("wind", Wind);
    }

    /// <summary>A direction in the frame below the view, and a dungeon's level above it (routine 353d).</summary>
    private void PutDirection(string label, int direction)
    {
        var (row, column) = (Row, Column);
        (Row, Column) = (23, 7);
        foreach (var letter in text[label] + text["frame-direction", direction])
            Put(letter);
        if (Scene == Ultima4Scene.Dungeon)
        {
            (Row, Column) = (0, 11);
            Put('L');
            Put((char)('1' + Party.Level));
        }
        (Row, Column) = (row, column);
    }

    /// <summary>Moves the moons, opens and closes the moongates and writes the phases (routine 3a80).</summary>
    private void MoveMoons()
    {
        const int gateTile = 0x40;
        if (moonWait-- == 0)
        {
            moonWait = Speed >> 1;
            moonStep += 0x40;
            if (moonStep == 0)
            {
                trammelStep += TrammelPace;
                feluccaStep += TrammelPace * FeluccaPace;
            }
            (Party.Trammel, Party.Felucca) = ((ushort)(trammelStep >> 5), (ushort)(feluccaStep >> 5));
            var step = trammelStep & PhaseSteps - 1;
            if (step is 0 or GateCloses)
            {
                MoonGate = rules.MoonGate(trammelStep >> 5);
                MoonGateTile = (byte)((step == 0 ? moonStep >> 6 : moonStep >> 6 ^ 3) + gateTile);
            }
        }
        var (row, column) = (Row, Column);
        (Row, Column) = (0, 11);
        Put(Phase(trammelStep));
        Put(Phase(feluccaStep));
        (Row, Column) = (row, column);

        static char Phase(byte step) => (char)(((step >> 5) - 1 & 7) + 0x14);
    }

    /// <summary>Adds the objects, the moongate and the party, and hides what is out of sight (routine 39ba).</summary>
    private void CompleteView()
    {
        for (var i = Ultima4Objects.Count - 1; i >= 0; i--)
            if (Objects.Shown[i] != 0)
                Place(Objects.X[i], Objects.Y[i], Objects.Shown[i]);
        if (MoonGateTile != 0)
            Place(MoonGate.X, MoonGate.Y, MoonGateTile);
        Under = View[ViewCentre];
        (NorthTile, SouthTile) = (View[ViewCentre - ViewSize], View[ViewCentre + ViewSize]);
        (EastTile, WestTile) = (View[ViewCentre + 1], View[ViewCentre - 1]);
        View[ViewCentre] = (byte)Party.Transport;
        if (HasLineOfSight)
            FindVisible();
        else
            View.CopyTo(Shown, 0);
        ObserveView();
        ShowView();

        void Place(byte x, byte y, byte tile)
        {
            var (column, row) = ((byte)(x - Party.X + 5), (byte)(y - Party.Y + 5));
            if (column < ViewSize && row < ViewSize)
                View[row * ViewSize + column] = tile;
        }
    }

    // Routine 36c7
    private void ShowView()
    {
        var tiles = (byte[])Shown.Clone();
        if (Effect != 0)
            tiles[EffectAt.Y * ViewSize + EffectAt.X] = Effect;
        Report(new Ultima4ViewEvent(tiles)
        {
            IsFight = Scene >= Ultima4Scene.Combat,
            IsUnderground = Party.Location is >= Ultima4Places.FirstDungeon and <= Ultima4Places.LastDungeon
        });
        ShowActiveMark();
    }

    /// <summary>Marks the character whose turn it is in a fight.</summary>
    partial void ShowActiveMark();

    // Routine 38bb
    private void FindVisible()
    {
        Array.Fill(Shown, Unseen);
        Shown[ViewCentre] = View[ViewCentre];
        ReadOnlySpan<(int Row, int Column, int Down, int Across)> starts =
            [(4, 5, -1, 0), (6, 5, 1, 0), (5, 4, 0, -1), (5, 6, 0, 1), (6, 6, 1, 1), (4, 6, -1, 1), (6, 4, 1, -1), (4, 4, -1, -1)];
        foreach (var (row, column, down, across) in starts)
            Look(row, column, down, across);

        // Routine 376f
        void Look(int row, int column, int down, int across)
        {
            if (row is < 0 or >= ViewSize || column is < 0 or >= ViewSize || Shown[row * ViewSize + column] != Unseen)
                return;
            var tile = Shown[row * ViewSize + column] = View[row * ViewSize + column];
            if (tile is 6 or 8 or Unseen or 0x49 or 0x7F)
                return;
            row += down;
            column += across;
            Look(row, column, down, across);
            if ((down & across) != 0)
            {
                Look(row - down, column, down, across);
                Look(row, column - across, down, across);
                return;
            }
            Look(row - across, column + down, down - (down == 0 ? across : 0), across + (across == 0 ? down : 0));
            Look(row + across, column - down, down + (down == 0 ? across : 0), across - (across == 0 ? down : 0));
        }
    }
}

/// <summary>Numbers of places and craft that several rules compare with.</summary>
internal static class Ultima4Places
{
    internal const int Castle = 1, Lycaeum = 2, SerpentsHold = 4, FirstTowne = 5, Buccaneers = 13, FirstDungeon = 17, Hythloth = 23, LastDungeon = 24,
        FirstShrine = 25, SpiritualityShrine = 31;
    internal const byte OnFoot = 0x1F, Balloon = 0x18;
}

public sealed partial class Ultima4Rules
{
    /// <summary>Where the moongate stands for a phase of Trammel (0814, 081c).</summary>
    internal (byte X, byte Y) MoonGate(int phase) => (Table("moon-gate-x")[phase], Table("moon-gate-y")[phase]);
}
