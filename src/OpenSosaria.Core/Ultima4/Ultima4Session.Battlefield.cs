namespace OpenSosaria.Core;

/// <summary>
/// The creatures and characters on the 11 by 11 cells of a battlefield. The cells themselves are in
/// <see cref="Ultima4Session.View"/>, as in the program.
/// </summary>
internal sealed class Ultima4Battlefield
{
    internal const int Creatures = 16, Members = 8, FileLength = 192, CellsAt = 64;
    /// <summary>The column and row of a character who has left.</summary>
    internal const byte Away = 0x80;

    /// <summary>Columns and rows of the creatures (9470, 9480) and of the characters (9490, 9498).</summary>
    internal byte[] X { get; } = new byte[Creatures];
    internal byte[] Y { get; } = new byte[Creatures];
    internal byte[] MemberX { get; } = new byte[Members];
    internal byte[] MemberY { get; } = new byte[Members];
    /// <summary>Where each creature was before (9530, 9540).</summary>
    internal byte[] PreviousX { get; } = new byte[Creatures];
    internal byte[] PreviousY { get; } = new byte[Creatures];
    internal byte[] HitPoints { get; } = new byte[Creatures];
    /// <summary>What a creature is, zero for none (9560), and its picture now (9570).</summary>
    internal byte[] Tile { get; } = new byte[Creatures];
    internal byte[] Shown { get; } = new byte[Creatures];
    /// <summary>Creatures that sleep (9580).</summary>
    internal bool[] Asleep { get; } = new bool[Creatures];
    /// <summary>What a character is drawn as, zero when gone (9590), and the picture now (944a).</summary>
    internal byte[] MemberTile { get; } = new byte[Members];
    internal byte[] MemberShown { get; } = new byte[Members];
}

/// <summary>Drawing and setting up a battlefield. See docs/re/ultima4/battle.md.</summary>
public sealed partial class Ultima4Session
{
    private enum Ground { Grass, Bridge, Brick, Dungeon, Hills, Forest, Brush, Marsh, Sea, ShipByShore, Shore, ShipByShip, ShoreByShip }

    private const int NoMember = -1, MarkShown = 4, MarkHidden = -9;

    internal Ultima4Battlefield Battlefield { get; } = new();
    /// <summary>The object that is fought (96f8) and the kind of creature on the battlefield (9452).</summary>
    internal byte Attacker { get; set; }
    internal byte Enemy { get; set; }
    /// <summary>Where the fight is in the world (9772, 9140) and the tile there (946c).</summary>
    internal (byte X, byte Y) FightPlace { get; set; }
    internal byte FightGround { get; set; }
    /// <summary>The scene the fight or camp began in (95cc).</summary>
    internal Ultima4Scene SceneBefore { get; set; }
    /// <summary>The character whose turn it is, or who casts (959a).</summary>
    internal int Active { get; set; }
    /// <summary>The marked cell (80a, 95ac), or none, and the mark's blinking (95c8).</summary>
    private (int Row, int Column)? activeMark;
    private int markPhase;
    /// <summary>The unused end of the battlefield file last read, which <see cref="CellOrBeyond"/> can meet.</summary>
    private readonly byte[] fieldTail = new byte[Ultima4Battlefield.FileLength - Ultima4Battlefield.CellsAt - ViewSize * ViewSize];

    // Routine 3c54
    partial void RedrawBattle()
    {
        // How seldom pictures change on this machine (166a).
        ReadOnlySpan<byte> pace = [0, 1, 3, 3, 7, 7, 7, 7];
        var mask = Speed < pace.Length ? pace[Speed] : 0xF;
        var field = Battlefield;
        FlowTiles();
        View.CopyTo(Shown, 0);
        if (Scene != Ultima4Scene.Shrine)
        {
            for (var i = Ultima4Battlefield.Creatures - 1; i >= 0; i--)
            {
                var tile = field.Tile[i];
                if (tile == 0)
                    continue;
                if (!field.Asleep[i])
                    AnimateCreature(i, tile);
                Shown[CellIndex(field.X[i], field.Y[i])] = field.Shown[i];
            }
            for (var i = Party.Size - 1; i >= 0; i--)
            {
                if (field.MemberTile[i] == 0)
                    continue;
                if (field.MemberTile[i] == Ultima4Tiles.Body)
                    field.MemberShown[i] = Ultima4Tiles.Body;
                else if ((Random.Next() & mask) == 0)
                    field.MemberShown[i] ^= 1;
                Shown[CellIndex(field.MemberX[i], field.MemberY[i])] = field.MemberShown[i];
            }
        }
        ShowView();

        void AnimateCreature(int i, byte tile)
        {
            if (tile >= Ultima4Creatures.Rat)
            {
                var hides = tile == Ultima4Creatures.Mimic && field.Shown[i] == Ultima4Tiles.Chest;
                if (!hides && (Random.Next() & mask) != 0 && (Random.Next() & mask) == 0)
                    field.Shown[i] = (byte)(field.Shown[i] + 1 & 3 | tile);
            }
            else if (tile == Ultima4Tiles.Body)
                field.Shown[i] = tile;
            else
            {
                var flicker = Random.NextFlicker(tile < Ultima4Tiles.Body);
                field.Shown[i] ^= (byte)(flicker & Random.Next() & 1);
            }
        }
    }

    private static int CellIndex(int x, int y) => y * ViewSize + x;
    private static bool IsOnField(byte x, byte y) => x < ViewSize && y < ViewSize;

    // The end of routine 36c7
    partial void ShowActiveMark()
    {
        if (activeMark is not { } mark)
            return;
        var before = markPhase;
        markPhase -= Math.Sign(before);
        if (markPhase == 0)
            markPhase = before < 0 ? MarkShown : MarkHidden;
        if (markPhase > 0)
            Report(new Ultima4ActiveMarkEvent(mark.Row, mark.Column));
    }

    // Routine 1135, in a fight
    partial void MemberFell(int member) =>
        Battlefield.MemberTile[member] = Battlefield.MemberShown[member] = Ultima4Tiles.Body;

    /// <summary>A character's picture on the battlefield (routine 0acf).</summary>
    private byte PictureOf(int member) => Party.Members[member] is var character && character.Status == Ultima4Character.Asleep ?
        Ultima4Tiles.Body : (byte)((int)character.Profession * 2 + Ultima4Tiles.FirstPerson);

    private void ShowMemberAs(int member, byte tile) => Battlefield.MemberTile[member] = Battlefield.MemberShown[member] = tile;

    /// <summary>Takes all creatures but Lord British off the field, for Mondain's skull (in routine 05ce).</summary>
    private void DestroyFoes()
    {
        for (var i = Ultima4Battlefield.Creatures - 1; i >= 0; i--)
            if (Battlefield.Tile[i] != Ultima4Tiles.LordBritish)
                Battlefield.Tile[i] = Battlefield.Shown[i] = 0;
    }

    /// <summary>Reads the places of the fighters and the cells of a battlefield file.</summary>
    private void LoadBattlefield(string file)
    {
        ReadOnlySpan<byte> bytes = files.Read(file);
        if (bytes.Length < Ultima4Battlefield.FileLength)
            throw new InvalidDataException($"{file} must contain {Ultima4Battlefield.FileLength} bytes; found {bytes.Length}.");
        bytes[..16].CopyTo(Battlefield.X);
        bytes[16..32].CopyTo(Battlefield.Y);
        bytes[32..40].CopyTo(Battlefield.MemberX);
        bytes[40..48].CopyTo(Battlefield.MemberY);
        bytes.Slice(Ultima4Battlefield.CellsAt, View.Length).CopyTo(View);
        bytes[(Ultima4Battlefield.CellsAt + View.Length)..Ultima4Battlefield.FileLength].CopyTo(fieldTail);
    }

    /// <summary>The ground of a fight outdoors or in a towne (routine 7c65).</summary>
    private Ground ChooseGround()
    {
        var pirates = Attacker == Ultima4Creatures.Pirate;
        if (pirates)
            Enemy = Ultima4Creatures.Rogue;
        var atSea = FightGround < Ultima4Tiles.Waters;
        if (IsSailing || (Under & 0xFC) == Ultima4Tiles.Ship)
            return pirates ? Ground.ShipByShip : atSea ? Ground.Sea : Ground.ShipByShore;
        if (pirates)
            return Ground.ShoreByShip;
        if (atSea)
            return Ground.Shore;
        return Under switch
        {
            Ultima4Tiles.Marsh => Ground.Marsh,
            Ultima4Tiles.Brush => Ground.Brush,
            Ultima4Tiles.Forest => Ground.Forest,
            Ultima4Tiles.Hills => Ground.Hills,
            Ultima4Tiles.DungeonDoor => Ground.Dungeon,
            Ultima4Tiles.BrickFloor => Ground.Brick,
            Ultima4Tiles.Bridge or 0x19 or 0x1A or Ultima4Tiles.WoodFloor => Ground.Bridge,
            _ => Ground.Grass
        };
    }

    /// <summary>A fight with the object at an index of <see cref="Objects"/>, on the ground it calls for (routine 7dfe).</summary>
    internal Task Fight(int objectIndex)
    {
        Attacker = Objects.Tile[objectIndex];
        FightPlace = (Objects.X[objectIndex], Objects.Y[objectIndex]);
        var (left, top) = Party.Location == 0 ? (Origin.X * Block, Origin.Y * Block) : (0, 0);
        // The program does not wrap round the world here, so near its edge it looks at another cell or at other data.
        const int pastNorth = -240 * MapSize;
        var cell = (FightPlace.Y - top) * MapSize + FightPlace.X - left;
        FightGround = cell >= 0 && cell < Cells.Length ? Cells[cell] :
            cell is >= pastNorth and < pastNorth + 8 * MapSize ? rules.GroundPastNorth(cell - pastNorth) : (byte)0;
        Objects.Tile[objectIndex] = Objects.Shown[objectIndex] = Objects.Behaviour[objectIndex] = 0;
        return StartFight();
    }

    // Routine 7dbc
    private async Task StartFight()
    {
        await Print(text["battle"]);
        Enemy = Attacker;
        Array.Clear(Battlefield.Asleep);
        Array.Clear(Battlefield.PreviousX);
        Array.Clear(Battlefield.PreviousY);
        Array.Clear(Battlefield.MemberTile);
        LoadBattlefield(text["battlefield", (int)ChooseGround()]);
        await FightOnField();
    }

    /// <summary>Fights on the battlefield that is loaded, and goes back to the scene before (routine 7fd7).</summary>
    private async Task FightOnField()
    {
        if (Scene != Ultima4Scene.Camp)
        {
            SceneBefore = Scene;
            Scene = Ultima4Scene.Combat;
        }
        PlaceFighters();
        await RunFight();
        Scene = SceneBefore;
    }

    /// <summary>Decides how many creatures come, and which (routine 7e7e).</summary>
    private void PlaceFighters()
    {
        var field = Battlefield;
        Array.Clear(field.Tile);
        for (var left = NumberOfEnemies(); left >= 0; left--)
        {
            int place;
            do
                place = Random.Next() & Ultima4Battlefield.Creatures - 1;
            while (field.Tile[place] != 0);
            // The last one placed is always the leader.
            var tile = Enemy;
            if (tile > Ultima4Creatures.First && left != 0)
            {
                if ((Random.Next() & 0x1F) == 0)
                    tile = rules.Companion(rules.Companion(Enemy));
                else if ((Random.Next() & 7) == 0)
                    tile = rules.Companion(Enemy);
            }
            field.Tile[place] = field.Shown[place] = tile;
            field.HitPoints[place] = RollHitPoints(tile);
        }
        for (var i = Party.Size - 1; i >= 0; i--)
            if (Party.Members[i].IsAlive)
                ShowMemberAs(i, PictureOf(i));
            else
                field.MemberTile[i] = 0;
    }

    private byte RollHitPoints(byte tile)
    {
        var most = rules.CreatureHitPoints(tile);
        return (byte)(most >> 1 | Remainder(Random.Next(), most));
    }

    /// <summary>One less than the number of creatures. A towne sends one, and twice the party's size of guards.</summary>
    private int NumberOfEnemies()
    {
        int number;
        if (SceneBefore == Ultima4Scene.Building && Scene != Ultima4Scene.Camp)
            number = Attacker == Ultima4Tiles.Guard ? Party.Size * 2 - 1 : 0;
        else
        {
            var kind = Enemy;
            number = 0;
            if (Enemy >= Ultima4Creatures.First)
                kind = (byte)(number = Random.Next() & 7);
            if (number == 0)
            {
                // With a creature this looks at the number of a kind of person, as the program does.
                var most = rules.CreatureNumber(kind);
                number = most + Remainder(Random.Next(), most) >> 1;
            }
        }
        while (number >> 1 >= Party.Size)
            number = Remainder(Random.Next(), Party.Size * 2);
        return number;
    }
}
