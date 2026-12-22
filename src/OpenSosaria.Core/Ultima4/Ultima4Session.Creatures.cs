namespace OpenSosaria.Core;

/// <summary>
/// Creatures outdoors and people in townes: their steps, shots and arrival. See docs/re/ultima4/creatures.md.
/// </summary>
public sealed partial class Ultima4Session
{
    // How somebody in a towne behaves (8c02). What lies between wanders about.
    private const byte StandsStill = 0, Follows = 0x80, Attacks = 0xFF;
    private const int ShotRange = 3, Spawns = 4;

    /// <summary>Whirlpools and twisters take whatever is on their cell (routine 7918).</summary>
    private async Task SweepWhirlpools()
    {
        if (Scene != Ultima4Scene.Outdoors)
            return;
        for (var i = Spawns - 1; i >= 0; i--)
            if (Objects.Tile[i] == Ultima4WorldTiles.Whirlpool)
                await MeetWhirlpool(i);
            else if (Objects.Tile[i] == Ultima4WorldTiles.Twister)
                await MeetTwister(i);
    }

    private bool IsAtParty(int index) => (Objects.X[index], Objects.Y[index]) == (Party.X, Party.Y);

    /// <summary>A whirlpool carries the party to the sea by Cove (routine 786f).</summary>
    private async Task MeetWhirlpool(int index)
    {
        if (IsAtParty(index))
        {
            Redraw();
            (EffectAt, Effect) = ((5, 5), Ultima4WorldTiles.Whirlpool);
            ShowView();
            (Party.X, Party.Y) = (0x7F, 0x4E);
            Sound(Cue.Whirlpool);
            await DamageParty();
            Party.Transport = Ultima4WorldTiles.ShipWest;
            Effect = 0;
            LoadSurroundings();
        }
        Swallow(index, Cue.Whirlpool);
    }

    /// <summary>A twister strikes four times (routine 78d1).</summary>
    private async Task MeetTwister(int index)
    {
        const int strokes = 4;
        if (IsAtParty(index))
        {
            Redraw();
            Sound(Cue.Twister);
            for (var i = 0; i < strokes; i++)
                await DamageParty();
            Effect = 0;
        }
        Swallow(index, Cue.Twister);
    }

    /// <summary>Removes every other object on the cell of one (routine 7821).</summary>
    private void Swallow(int index, byte cue)
    {
        for (var i = Ultima4Objects.Count - 1; i >= 0; i--)
            if (i != index && Objects.Tile[i] != 0 && Objects.X[i] == Objects.X[index] && Objects.Y[i] == Objects.Y[index])
            {
                PutOffObject(i);
                Redraw();
                Sound(cue);
            }
    }

    /// <summary>Everybody else's turn (routine 5834).</summary>
    private async Task MoveCreatures()
    {
        if (Scene == Ultima4Scene.Building)
            await MovePeople();
        else if (Scene == Ultima4Scene.Outdoors)
            await MoveOutdoorCreatures();
    }

    /// <summary>A step of -1, 0 or 1 by chance. Zero is rare.</summary>
    private int RandomStep() => Math.Sign((sbyte)Random.Next());

    /// <summary>How far away the party is from an object, the short way round the world (routine 535b).</summary>
    private (int X, int Y) DistanceFrom(int index) =>
        ((sbyte)(byte)(Party.X - Objects.X[index]), (sbyte)(byte)(Party.Y - Objects.Y[index]));

    private async Task AttackParty(int index)
    {
        Redraw();
        await Say("attacked-by");
        await Print(NameOf(Objects.Tile[index]));
        NewLine();
        await MeetInFight(index);
    }

    // Routine 5293
    private async Task MovePeople()
    {
        const int tries = 2;
        for (var i = Ultima4Objects.Count - 1; i >= 0; i--)
        {
            var behaviour = Objects.Behaviour[i];
            if (Objects.Tile[i] == 0 || behaviour == StandsStill)
                continue;
            if (behaviour < Follows)
            {
                if ((Random.Next() & 1) == 0)
                    continue;
                var across = RandomStep();
                WalkPerson(tries, across, RandomStep(), i);
                continue;
            }
            var (x, y) = DistanceFrom(i);
            if (Math.Abs(x) + Math.Abs(y) > 1)
                WalkPerson(tries, Math.Sign(x), Math.Sign(y), i);
            else if (behaviour == Attacks)
                await AttackParty(i);
        }
    }

    /// <summary>
    /// A person's step, along one axis at a time (routine 51a7). Only when the step along the row is the last choice does
    /// it try others.
    /// </summary>
    private void WalkPerson(int tries, int x, int y, int index)
    {
        while (true)
        {
            var (fromX, fromY) = (Objects.X[index], Objects.Y[index]);
            var acrossFirst = (Random.Next() & 1) != 0 && x != 0;
            var (toX, toY) = !acrossFirst && y != 0 ? (fromX, (byte)(fromY + y)) : ((byte)(fromX + x), fromY);
            if (toX < MapSize && toY < MapSize && CanStand(CellAt(toX, toY), toX, toY, index))
            {
                MoveObject(index, toX, toY);
                return;
            }
            if (acrossFirst || y != 0 || Objects.Behaviour[index] == Follows || tries < 0)
                return;
            tries--;
            x = RandomStep();
            y = RandomStep();
        }
    }

    private void MoveObject(int index, byte x, byte y)
    {
        (Objects.PreviousX[index], Objects.PreviousY[index]) = (Objects.X[index], Objects.Y[index]);
        (Objects.X[index], Objects.Y[index]) = (x, y);
    }

    /// <summary>
    /// The number of a loaded cell by its place in the world. The program doesn't wrap round the world here, so near its
    /// edge it looks at another cell or past the map.
    /// </summary>
    private int UnwrappedCell(byte x, byte y) => (y - Origin.Y * Block) * MapSize + x - Origin.X * Block;

    /// <summary>What a pirate finds there. Below the map the program has the object table; zero stands for what is above.</summary>
    private byte PirateCell(byte x, byte y)
    {
        var at = UnwrappedCell(x, y);
        return at < 0 ? (byte)0 : at < Cells.Length ? Cells[at] : at < Cells.Length + MapSize ? Objects.Shown[at - Cells.Length] : (byte)0;
    }

    /// <summary>Whether a creature is still in the loaded cells, without the wrap round the world (routine 56d3).</summary>
    private bool IsLoaded(int index) =>
        (uint)(Objects.X[index] - Origin.X * Block) < MapSize && (uint)(Objects.Y[index] - Origin.Y * Block) < MapSize;

    /// <summary>Whether somebody can go to a cell this turn (routine 4e94).</summary>
    private bool CanStand(byte tile, byte x, byte y, int index)
    {
        var self = Objects.Tile[index];
        if (IsSlowed(tile))
            return false;
        if (self is not (Ultima4WorldTiles.Whirlpool or Ultima4WorldTiles.Twister))
        {
            for (var i = Ultima4Objects.Count - 1; i >= 0; i--)
                if (Objects.Tile[i] is not (0 or Ultima4WorldTiles.Chest) && Objects.X[i] == x && Objects.Y[i] == y)
                    return false;
            if ((x, y) == (Party.X, Party.Y))
                return false;
        }
        // They seldom go straight back.
        if (self != Ultima4WorldTiles.PirateShip && (Objects.PreviousX[index], Objects.PreviousY[index]) == (x, y) &&
            (Random.Next() & 3) == 0)
            return false;
        return self switch
        {
            < Ultima4WorldTiles.FirstCreature => IsWalkable(tile),
            Ultima4WorldTiles.PirateShip => tile <= Ultima4WorldTiles.Water,
            < Ultima4WorldTiles.Twister => tile <= Ultima4WorldTiles.Shallows,
            Ultima4WorldTiles.Twister or Ultima4WorldTiles.Bat or Ultima4WorldTiles.Insects or Ultima4WorldTiles.Daemon or
                Ultima4WorldTiles.Dragon or Ultima4WorldTiles.Balron => tile <= Ultima4WorldTiles.Shallows || IsWalkable(tile),
            Ultima4WorldTiles.Zorn or Ultima4WorldTiles.Ghost =>
                tile > Ultima4WorldTiles.Shallows && tile != Ultima4WorldTiles.EnergyField,
            _ => IsWalkable(tile)
        };
    }

    // Routine 5712
    private async Task MoveOutdoorCreatures()
    {
        const int broadside = 4, sight = 5;
        for (var i = Ultima4Objects.Creatures - 1; i >= 0; i--)
        {
            var tile = Objects.Tile[i];
            if (tile == 0)
                continue;
            if (!IsLoaded(i))
            {
                PutOffObject(i);
                continue;
            }
            var (x, y) = DistanceFrom(i);
            var isStorm = tile is Ultima4WorldTiles.Whirlpool or Ultima4WorldTiles.Twister;
            var distance = Math.Abs(x) + Math.Abs(y);
            if (!isStorm && distance <= 1)
            {
                await AttackParty(i);
                continue;
            }
            var (stepX, stepY) = (Math.Sign(x), Math.Sign(y));
            if (tile == Ultima4WorldTiles.PirateShip)
            {
                if (distance < broadside && (IsBroadside(Objects.Shown[i]) ? stepX : stepY) == 0)
                    await ShootAt(Ultima4WorldTiles.Shot, stepX, stepY, i);
                else
                    SailPirate(x, y, i);
                continue;
            }
            if (tile is Ultima4WorldTiles.SeaSerpent or Ultima4WorldTiles.LavaLizard or >= Ultima4WorldTiles.Hydra &&
                Math.Abs(x) < sight && Math.Abs(y) < sight && (Random.Next() & 1) != 0)
                await ShootAt(Ultima4WorldTiles.Hit, stepX, stepY, i);
            var tries = 2;
            if (isStorm || IsInnocent(tile) && (Random.Next() & 3) != 0)
            {
                tries = 1;
                stepX = RandomStep();
                stepY = RandomStep();
            }
            WalkCreature(tries, stepX, stepY, i);
        }
    }

    /// <summary>A creature's step (routine 5062). It tries both axes, then others by chance.</summary>
    private void WalkCreature(int tries, int x, int y, int index)
    {
        for (; ; tries--)
        {
            var (fromX, fromY) = (Objects.X[index], Objects.Y[index]);
            var (localX, localY) = ((byte)(fromX + x - Origin.X * Block), (byte)(fromY + y - Origin.Y * Block));
            if (localX >= MapSize || localY >= MapSize)
            {
                if (tries < 0)
                    return;
                x = RandomStep();
                // The program forgets the sign here: a step up becomes one down.
                y = Math.Sign(Random.Next());
                continue;
            }
            if ((Random.Next() & 1) != 0 && x != 0 && Go(x, 0) || y != 0 && Go(0, y) || Go(x, 0) || tries < 0)
                return;
            x = RandomStep();
            y = RandomStep();

            bool Go(int across, int down)
            {
                var (toX, toY) = ((byte)(fromX + across), (byte)(fromY + down));
                // A step at the edge of the cells wraps round in the program as here.
                if (!CanStand(Cells[(localY - y + down) * MapSize + localX - x + across], toX, toY, index))
                    return false;
                MoveObject(index, toX, toY);
                return true;
            }
        }
    }

    // A pirate's pictures are its heading: 0x80 west to 0x83 south.
    private static bool IsBroadside(byte shown) => (shown & 1) == 0;

    /// <summary>
    /// A pirate that already heads for the party sails on. Else it turns when the party is far, or by chance (routines
    /// 5500, 5443).
    /// </summary>
    private void SailPirate(int x, int y, int index)
    {
        const int far = 5;
        var heading = Objects.Shown[index] - Ultima4WorldTiles.PirateShip;
        var nears = heading switch { West => x < 0, North => y < 0, East => x > 0, _ => y > 0 };
        if (!nears && (Math.Abs(x) + Math.Abs(y) > far || (Random.Next() & 3) == 0))
        {
            var turn = Math.Abs(x) < Math.Abs(y) ? y < 0 ? North : South : x < 0 ? West : East;
            Objects.Shown[index] = (byte)(Ultima4WorldTiles.PirateShip + turn);
            return;
        }
        var (stepX, stepY) = heading switch { West => (-1, 0), North => (0, -1), East => (1, 0), _ => (0, 1) };
        // Routine 53af
        var (toX, toY) = ((byte)(Objects.X[index] + stepX), (byte)(Objects.Y[index] + stepY));
        if (!CanStand(PirateCell(toX, toY), toX, toY, index))
            Objects.Shown[index] = (byte)(RandomStep() + Objects.Shown[index] & 3 | Ultima4WorldTiles.PirateShip);
        else if (WindAllows(heading & 3))
            MoveObject(index, toX, toY);
    }

    /// <summary>A creature's or pirate's shot at the party (routine 564b).</summary>
    private async Task ShootAt(byte tile, int x, int y, int index)
    {
        if (!FlyToParty(tile, x, y, index))
        {
            Effect = 0;
            return;
        }
        Redraw();
        (EffectAt, Effect) = ((5, 5), Ultima4WorldTiles.Hit);
        ShowView();
        await DamageParty();
        Effect = 0;
        Redraw();
    }

    /// <summary>
    /// Flies up to three cells (routine 5569). It is drawn as part of the map. An object in the way is sometimes
    /// destroyed: creatures once in four times.
    /// </summary>
    private bool FlyToParty(byte tile, int x, int y, int index)
    {
        var (atX, atY) = (Objects.X[index], Objects.Y[index]);
        Sound(Cue.Shot);
        for (var step = 1; ; step++)
        {
            (atX, atY) = ((byte)(atX + x), (byte)(atY + y));
            if (step > ShotRange)
                return false;
            if ((atX, atY) == (Party.X, Party.Y))
                return true;
            var struck = FindAnyObject(atX, atY);
            if (struck >= 0)
            {
                Sound(HarmCue);
                if (struck >= Ultima4Objects.Creatures || (Random.Next() & 3) == 0)
                    PutOffObject(struck);
                return false;
            }
            var cell = UnwrappedCell(atX, atY);
            if (cell < 0 || cell >= Cells.Length)
            {
                Redraw();
                continue;
            }
            var kept = Cells[cell];
            Cells[cell] = tile;
            Redraw();
            Cells[cell] = kept;
        }
    }

    /// <summary>The last object on a cell of all 32, or -1 (routine 0a58).</summary>
    private int FindAnyObject(byte x, byte y)
    {
        for (var i = Ultima4Objects.Count - 1; i >= 0; i--)
            if (Objects.Tile[i] != 0 && Objects.X[i] == x && Objects.Y[i] == y)
                return i;
        return -1;
    }

    /// <summary>
    /// Now and then new creatures come, out of the party's sight (routine 5851). Longer games bring stronger ones.
    /// </summary>
    private void SpawnCreatures()
    {
        const int distance = 5;
        if (Scene != Ultima4Scene.Outdoors || (Random.Next() & 15) != 0)
            return;
        for (var i = Spawns - 1; i >= 0; i--)
        {
            if (Objects.Tile[i] != 0)
                continue;
            var x = Random.Next() & MapSize - 1;
            var y = Random.Next() & MapSize - 1;
            if (Math.Abs(x - Local.X) <= distance || Math.Abs(y - Local.Y) <= distance)
                continue;
            byte tile;
            switch (Cells[y * MapSize + x])
            {
                case <= Ultima4WorldTiles.Water:
                    if ((Random.Next() & 7) != 0)
                        continue;
                    tile = (byte)(Ultima4WorldTiles.PirateShip + (Random.Next() & 7) * 2);
                    // The second pair of the pirate's pictures is its other headings, not a creature.
                    if (tile == Ultima4WorldTiles.PirateShip + 2)
                        tile = Ultima4WorldTiles.PirateShip;
                    break;
                case >= Ultima4WorldTiles.Grass and < 8:
                    tile = (byte)(0xC0 + 4 * (StrongestCreature & Random.Next() & Random.Next()));
                    break;
                default:
                    continue;
            }
            (Objects.X[i], Objects.Y[i]) = ((byte)(x + Origin.X * Block), (byte)(y + Origin.Y * Block));
            Objects.Shown[i] = Objects.Tile[i] = tile;
        }
    }

    // A mask over the sixteen kinds from orc to balron.
    private int StrongestCreature => Party.Moves switch { < 10000 => 3, < 30000 => 7, _ => 15 };
}
