namespace OpenSosaria.Core;

/// <summary>The party's steps in Britannia and its townes. See docs/re/ultima4/movement.md.</summary>
public sealed partial class Ultima4Session
{
    private const int West = 0, North = 1, East = 2, South = 3;
    private const byte FullMoon = 4, GateSound = 0xA0;

    private async Task GoNorth()
    {
        if (Scene == Ultima4Scene.Dungeon)
        {
            await StepInDungeon("dungeon-advance", 1);
            return;
        }
        if (IsSailing)
            await Sail(North, 0, -1, NorthTile);
        else
            await March(North, 0, -1);
    }

    private async Task GoSouth()
    {
        if (Scene == Ultima4Scene.Dungeon)
        {
            await StepInDungeon("dungeon-retreat", -1);
            return;
        }
        if (IsSailing)
        {
            await Sail(South, 0, 1, SouthTile);
            return;
        }
        if (await March(South, 0, 1) && Party.X is > 0xE4 and < 0xEA && Party.Y is > 0xD3 and < 0xD9)
            RaiseDaemons();
    }

    private async Task GoEast()
    {
        if (Scene == Ultima4Scene.Dungeon)
        {
            await TurnInDungeon("dungeon-right", 1);
            return;
        }
        if (IsSailing)
        {
            if (await Sail(East, 1, 0, EastTile))
                RaisePirates();
            return;
        }
        if (Party.Transport == Ultima4WorldTiles.HorseWest)
            Party.Transport = Ultima4WorldTiles.HorseEast;
        await March(East, 1, 0);
    }

    private async Task GoWest()
    {
        if (Scene == Ultima4Scene.Dungeon)
        {
            await TurnInDungeon("dungeon-left", -1);
            return;
        }
        if (IsSailing)
        {
            await Sail(West, -1, 0, WestTile);
            return;
        }
        if (Party.Transport == Ultima4WorldTiles.HorseEast)
            Party.Transport = Ultima4WorldTiles.HorseWest;
        await March(West, -1, 0);
    }

    /// <summary>Turns the ship, or sails on when it already heads that way. True when it moved.</summary>
    private async Task<bool> Sail(int direction, int x, int y, byte tile)
    {
        var heading = Ultima4WorldTiles.ShipWest + direction;
        if (Party.Transport != heading)
        {
            Party.Transport = (ushort)heading;
            await Print(text["turn", direction]);
            return false;
        }
        await Print(text["sail", direction]);
        if (!IsDeep(tile))
            await BlockStep();
        else if (!WindAllows(direction))
            await Say("slow-progress");
        else
        {
            Scroll(x, y);
            return true;
        }
        return false;
    }

    private Ultima4Occasion StepOccasion => IsRiding ? Ultima4Occasion.Ride : Ultima4Occasion.AsCue;

    /// <summary>A step on foot or horseback, two at a gallop. False when in a balloon.</summary>
    private async Task<bool> March(int direction, int x, int y)
    {
        if (Party.Transport == Ultima4Places.Balloon)
        {
            await RefuseDriftOnly();
            return false;
        }
        Sound(Cue.Step, occasion: StepOccasion);
        await Print(text["go", direction]);
        if (await Step(direction, x, y) && gallops)
        {
            Redraw();
            Sound(Cue.Step, occasion: StepOccasion);
            await Step(direction, x, y);
        }
        return true;
    }

    /// <summary>
    /// One step (routines 2b19, 2c25, 2d44, 2e4f). False when it was blocked or led to another place, so that no second
    /// one follows.
    /// </summary>
    private async Task<bool> Step(int direction, int x, int y)
    {
        var tile = direction switch { West => WestTile, North => NorthTile, East => EastTile, _ => SouthTile };
        // The castle of Britannia is entered from the south only, and left that way.
        var blocked = direction == North ?
            Under == Ultima4WorldTiles.CastleGate || tile != Ultima4WorldTiles.CastleGate && !IsWalkable(tile) : !IsWalkable(tile);
        if (blocked)
        {
            await BlockStep();
            if (tile == Ultima4Tiles.EnergyField && !PlaysAsProgram)
                await DamageParty();
            return false;
        }
        if (IsSlowed(tile))
        {
            await Say("slow-progress");
            return true;
        }
        Sound(Cue.Step, occasion: StepOccasion);
        if (Scene == Ultima4Scene.Outdoors)
        {
            Scroll(x, y);
            if (direction == East)
                RaisePirates();
            return !await PassMoonGate(tile);
        }
        (Party.X, Party.Y) = ((byte)(Party.X + x), (byte)(Party.Y + y));
        Local = (Party.X, Party.Y);
        if (Party.X < MapSize && Party.Y < MapSize)
            return true;
        await LeavePlace();
        return false;
    }

    private async Task BlockStep()
    {
        await Say("blocked");
        Sound(Refused, occasion: Ultima4Occasion.Blocked);
        Drain();
    }

    /// <summary>Whether a tile is on the list of those that can be walked on (routine 2999).</summary>
    private bool IsWalkable(byte tile) => rules.Walkable.Contains(tile);

    /// <summary>
    /// Whether hard ground holds up this step (routine 29ef): one in eight in the swamp, one in four in brush and
    /// forest, every second one in hills and fire.
    /// </summary>
    private bool IsSlowed(byte tile) => tile switch
    {
        3 => (Random.Next() & 7) == 0,
        5 or 6 => (Random.Next() & 3) == 0,
        7 or Ultima4WorldTiles.Fire => (Random.Next() & 1) != 0,
        _ => false
    };

    /// <summary>Water a ship can sail on, or a whirlpool or twister over it (routine 2a38).</summary>
    private static bool IsDeep(byte tile) => tile is < Ultima4WorldTiles.Shallows or (>= Ultima4WorldTiles.Whirlpool and < 0x90);

    /// <summary>
    /// Whether the wind lets a ship go on this turn (routine 2a5a). Into the wind it moves every fourth turn, before it
    /// three turns of four, and across it always.
    /// </summary>
    private bool WindAllows(int direction)
    {
        var moment = Party.Moves & 3;
        return direction == Wind ? moment == 0 : (direction + 2 & 3) != Wind || moment != 0;
    }

    /// <summary>Moves the party over Britannia and the 32 by 32 cells with it (routines 2839 to 2941).</summary>
    private void Scroll(int x, int y)
    {
        const int first = 5, last = 0x1A;
        (Party.X, Party.Y) = ((byte)(Party.X + x), (byte)(Party.Y + y));
        var (localX, originX) = Shift(Local.X + x, Origin.X);
        var (localY, originY) = Shift(Local.Y + y, Origin.Y);
        var moved = (originX, originY) != Origin;
        (Local, Origin) = ((localX, localY), (originX, originY));
        if (moved)
            LoadCells();

        static (byte Local, byte Origin) Shift(int local, byte origin) => local switch
        {
            < first => ((byte)(local + Block), (byte)(origin - 1 & 15)),
            > last => ((byte)(local - Block), (byte)(origin + 1 & 15)),
            _ => ((byte)local, origin)
        };
    }

    partial void BlowBalloon()
    {
        var (x, y) = Wind switch { West => (1, 0), North => (0, 1), East => (-1, 0), _ => (0, -1) };
        Scroll(x, y);
    }

    /// <summary>
    /// Steps into an open moongate (routine 2a91). It leads to the gate of Felucca's phase, or with both moons full to
    /// the shrine of Spirituality.
    /// </summary>
    private async Task<bool> PassMoonGate(byte tile)
    {
        if (tile != Ultima4WorldTiles.OpenGate)
            return false;
        Redraw();
        if (Party.Trammel == FullMoon && Party.Felucca == FullMoon)
        {
            InvertView();
            Party.Location = Ultima4Places.SpiritualityShrine;
            Sound(Cue.Magic, GateSound);
            await EnterShrine();
            return true;
        }
        (Party.X, Party.Y) = rules.MoonGate(Party.Felucca);
        InvertView();
        Sound(Cue.Magic, GateSound);
        InvertView();
        LoadSurroundings();
        Redraw();
        InvertView();
        Sound(Cue.Magic, GateSound);
        InvertView();
        return true;
    }

    /// <summary>Daemons beside the shrine of Humility, unless the horn sounds (routine 27d9).</summary>
    private void RaiseDaemons()
    {
        const byte column = 0xE7;
        if (Aura == HornAura)
            return;
        for (var i = 0; i < Ultima4Objects.Creatures; i++)
        {
            Objects.Shown[i] = Objects.Tile[i] = Ultima4WorldTiles.Daemon;
            (Objects.X[i], Objects.Y[i]) = (column, (byte)(Party.Y + 1));
        }
    }

    /// <summary>Eight pirate ships in the cove before the Abyss (routine 280a).</summary>
    private void RaisePirates()
    {
        if (Party.X != 0xDD || Party.Y != 0xE0)
            return;
        for (var i = 0; i < Ultima4Objects.Creatures; i++)
        {
            (Objects.X[i], Objects.Y[i], Objects.Shown[i]) = rules.Pirate(i);
            Objects.Tile[i] = Ultima4WorldTiles.PirateShip;
        }
    }

    private const byte LightningCell = 0xA1;

    // In a dungeon. What happens on arriving there belongs to the dungeon's own turn.

    /// <summary>Whether a dungeon cell can be entered (routine 88e8). Backwards the party finds no doors.</summary>
    private static bool CanEnterDungeonCell(byte cell, bool forward) =>
        forward && (cell & 0xF0) is 0xC0 or 0xD0 or 0xE0 || cell != LightningCell && cell < 0xC0;

    /// <summary>A step ahead or back (routines 891e, 895f).</summary>
    private async Task StepInDungeon(string name, int sign)
    {
        await Say(name);
        var (acrossX, downY) = Party.Facing switch { West => (-1, 0), North => (0, -1), East => (1, 0), _ => (0, 1) };
        var (x, y) = ((byte)(Party.X + acrossX * sign & 7), (byte)(Party.Y + downY * sign & 7));
        if (CanEnterDungeonCell(DungeonCell(x, y), sign > 0))
        {
            (Party.X, Party.Y) = (x, y);
            return;
        }
        await BlockStep();
        if (DungeonCell(x, y) == LightningCell && !PlaysAsProgram)
            await DamageParty();
    }

    /// <summary>Turns the party, which takes no turn (routines 899f, 89bd).</summary>
    private async Task TurnInDungeon(string name, int step)
    {
        await Say(name);
        Party.Facing = (ushort)(Party.Facing + step & 3);
        takesTurn = false;
    }

    /// <summary>Climbs a ladder (routine 89db). Above the first level the party is outside: the level is 0xffff.</summary>
    private async Task KlimbInDungeon()
    {
        await Say("dungeon-klimb");
        if ((Under & 0xF0) is not (0x10 or 0x30))
        {
            await RefuseWhat();
            return;
        }
        await Say("dungeon-up");
        Party.Level--;
        if (Party.Level != ushort.MaxValue)
            await PrintLevel("dungeon-to-level");
    }

    /// <summary>Goes down a ladder (routine 8a1f).</summary>
    private async Task DescendInDungeon()
    {
        await Say("dungeon-descend");
        if ((Under & 0xF0) is not (0x20 or 0x30))
        {
            await RefuseWhat();
            return;
        }
        Party.Level++;
        await PrintLevel("dungeon-down");
    }

    private async Task PrintLevel(string name)
    {
        await Say(name);
        Put((char)('1' + Party.Level));
        NewLine();
    }
}

public sealed partial class Ultima4Rules
{
    /// <summary>The tiles that can be walked on, up to the list's end (0904).</summary>
    internal ReadOnlySpan<byte> Walkable => Table("walkable") is var tiles ? tiles[..tiles.IndexOf((byte)0)] : default;

    /// <summary>Where a pirate ship waits before the Abyss, and how it heads (08ec, 08f4, 08fc).</summary>
    internal (byte X, byte Y, byte Heading) Pirate(int index) =>
        (Table("pirate-x")[index], Table("pirate-y")[index], Table("pirate-heading")[index]);
}
