using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>The map of Britannia and the Underworld around the party, and the ways between the two. See docs/re/ultima5/outdoors.md.</summary>
public sealed partial class Ultima5Session
{
    private const int PartSide = 16, PartLength = PartSide * PartSide, PartsAcross = 16;
    private const byte Underworld = 0xFF;

    /// <summary>
    /// Loads the four parts of the map around the party (MAINOUT_81d0), so that at least half a part lies on each side of it.
    /// </summary>
    internal void LoadBritannia()
    {
        ClearSky();
        PassTime(0);
        SightChanged = 1;
        (State.NeedsPrompt, State.ViewShown, SailsAreUp) = (1, 1, 0);
        State.CornerX = Corner(State.X);
        State.CornerY = Corner(State.Y);
        LoadParts(1, 0);
        LoadParts(-1, 0);
        PassTime(0);
        FindLight();
        SetWind(-1);
        ShowSky();
        PlaceTreasures();

        static byte Corner(byte place) => (byte)(place - PartSide / 2 & 0xF0);
    }

    /// <summary>The party goes a step. Near the edge of the loaded parts the map moves on by one (MAINOUT_8524).</summary>
    internal void MoveOutdoors(int rows, int columns)
    {
        const int margin = 5;
        State.X += (byte)columns;
        State.Y += (byte)rows;
        SightChanged = 1;
        if (IsInside(State.X - State.CornerX) && IsInside(State.Y - State.CornerY))
            return;
        KeepParts(rows, columns);
        State.CornerX += (byte)(columns * PartSide);
        State.CornerY += (byte)(rows * PartSide);
        LoadParts(rows, columns);
        FindLight();

        static bool IsInside(int place) => (place & Ultima5State.MapSide - 1) is >= margin and < Ultima5State.MapSide - margin;
    }

    /// <summary>The two parts that stay in the loaded map change places (OUTSUBS_a558).</summary>
    private void KeepParts(int rows, int columns)
    {
        for (var kept = 0; kept < 2; kept++)
        {
            var (row, column) = rows != 0 ? (rows > 0 ? 0 : 1, kept) : (kept, columns > 0 ? 0 : 1);
            Part(row + rows, column + columns).CopyTo(Part(row, column));
        }
    }

    private Span<byte> Part(int row, int column) => State.Cells.AsSpan((row * 2 + column) * PartLength, PartLength);

    /// <summary>Loads the two parts on one side of the map, and finds the lighthouse (OUTSUBS_a444).</summary>
    private void LoadParts(int rows, int columns)
    {
        for (var row = 0; row < 2; row++)
            for (var column = 0; column < 2; column++)
                if (rows == row * 2 - 1 || columns == column * 2 - 1)
                    LoadPart(Part(row, column), (State.CornerY / PartSide + row) % PartsAcross * PartsAcross + (State.CornerX / PartSide + column) % PartsAcross);
        var lighthouse = State.Cells.AsSpan().IndexOf(Lighthouse);
        State.Lamps[0] = lighthouse < 0 ? (-1, -1) : (lighthouse % PartSide + lighthouse / PartLength % 2 * PartSide,
            lighthouse / PartSide % PartSide + lighthouse / PartLength / 2 * PartSide);
    }

    /// <summary>
    /// One part (OUTSUBS_a328). Britannia's file leaves out those that are all deep water. Entrances to dungeons are shut until their word of
    /// power is said, and shrines may lie in ruins. The program compares the parts of the southern half wrongly, so there
    /// shrines always look whole.
    /// </summary>
    private void LoadPart(Span<byte> cells, int part)
    {
        const byte allWater = 0xFF;
        const int southernHalf = 0x80;
        if (State.IsUnderground)
            files.Read("UNDER.DAT").AsSpan(part * PartLength, PartLength).CopyTo(cells);
        else if (rules.BritanniaParts[part] is not allWater and var stored)
            files.Read("BRIT.DAT").AsSpan(stored * PartLength, PartLength).CopyTo(cells);
        else
        {
            cells.Fill(DeepWater);
            return;
        }
        var dungeon = rules.DungeonParts.IndexOf((byte)part);
        var shrine = part < southernHalf || !rules.PlaysAsProgram ? rules.ShrineParts.IndexOf((byte)part) : -1;
        foreach (ref var cell in cells)
            if (cell is >= Cave and <= Ultima5Ground.Dungeon && (dungeon < 0 || State.DungeonOpen(dungeon) == 0))
                cell = ClosedDungeon;
            else if (cell == Shrine && shrine >= 0 && State.ShrineRuined(shrine) >= 0x80)
                cell = RuinedShrine;
    }

    /// <summary>The Amulet and the shards lie in the Underworld until the party has them (OUTSUBS_a7f6).</summary>
    private void PlaceTreasures()
    {
        const int amuletObject = 28, firstShardObject = 29;
        const byte amuletX = 0x69, amuletY = 0xE1, amuletKind = 0xF3;
        if (State.Floor == 0)
            return;
        if (State.Amulet == 0)
            SetObject(amuletObject, Amulet, Amulet, amuletX, amuletY, Underworld, amuletKind);
        for (var index = 0; index < Shadowlords; index++)
            if (State.Shard(index) == 0 && ShadowlordPlace(index) < 0x80)
                SetObject(firstShardObject + index, Shard, Shard, rules.ShardColumns[index], rules.ShardRows[index], Underworld, rules.ShardKinds[index]);
    }

    /// <summary>The objects of this world go to its file.</summary>
    private void StoreObjects() => files.Write(ObjectsFile(), State.Objects);
    private void FetchObjects() => files.Read(ObjectsFile()).AsSpan(0, State.Objects.Length).CopyTo(State.Objects);

    /// <summary>
    /// The party goes down a waterfall (OUTSUBS_a6e8). One of them leads to the Underworld.
    /// </summary>
    private void FallDownWater()
    {
        const byte lastFallX = 0x36, lastFallY = 0x8A;
        PrintText("falls");
        MoveOutdoors(1, 0);
        Watch(1);
        MoveOutdoors(1, 0);
        Cue(Ultima5Cue.WaterFalls);
        Slide(2500, 800, 1, 300);
        var vehicle = State.Vehicle;
        State.Vehicle = 0;
        Watch(1);
        for (var index = 0; index < State.PartyCount; index++)
        {
            var character = State.Character(index);
            if (character.Status != Ultima5Character.Dead && TrapDamage() >= character.Dexterity)
                Hurt(index, 1);
        }
        Watch(2);
        State.Vehicle = vehicle;
        if (State.X != lastFallX || State.Y != lastFallY)
            return;
        PrintText("falls-below");
        files.Write("BRIT.OOL", State.Objects);
        State.Floor = Underworld;
        FetchObjects();
        StoreObjects();
        LoadBritannia();
    }

    /// <summary>Goes to where a moonstone is buried (routine 47f4). A stone that the party carries leads nowhere.</summary>
    internal int TravelToGate(int stone)
    {
        if (StoneLocation(stone) == None)
            return 0;
        if (State.IsOutdoors)
            StoreObjects();
        var before = State.Location;
        (State.Location, State.X, State.Y, State.Floor) = (StoneLocation(stone), StoneX(stone), StoneY(stone), StoneFloor(stone));
        if (State.IsInPlace && before is > 0 and < FirstDungeon)
            EnterPlace(1);
        else if (State.IsOutdoors && before == 0)
        {
            FetchObjects();
            LoadBritannia();
        }
        // The song of Britannia, wherever the gate leads.
        PlayMusic(Ultima5Music.Britannia);
        return 1;
    }

    /// <summary>
    /// The party stands in a moongate and sinks into it (routine 48a8). Before noon it goes where Trammel's phase leads, later where
    /// Felucca's does.
    /// </summary>
    /// <returns>1 in the first ten minutes after midnight, when the gate leads to a shrine.</returns>
    internal int EnterGate()
    {
        const byte highest = 15, noon = 12;
        if (State.Cell(State.Y, State.X) != Moongate)
            return 0;
        Watch(1);
        Sweep(2, 2000, 30000, 1, 0x170C);
        var vehicle = State.Vehicle;
        State.Vehicle = Blank;
        DissolveTile(ViewMiddle, ViewMiddle, Moongate);
        State.Vehicle = 0;
        Watch(1);
        for (State.GateHeight = highest; State.GateHeight != 0; State.GateHeight--)
        {
            Draw(Ultima5Drawing.Flow, State.GateHeight, ViewMiddle, ViewMiddle, 1);
            Pause(2);
        }
        State.Cell(State.Y, State.X) = Grass;
        SightChanged |= 2;
        DrawTile(ViewMiddle, ViewMiddle, Grass);
        var isMidnight = State.Hour == 0 && State.Minute < 10;
        if (!isMidnight)
            TravelToGate((State.Hour < noon ? State.Trammel : State.Felucca) - '0');
        State.Vehicle = vehicle;
        return isMidnight ? 1 : 0;
    }
}
