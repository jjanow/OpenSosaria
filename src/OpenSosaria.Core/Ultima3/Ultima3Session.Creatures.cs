namespace OpenSosaria.Core;

/// <summary>Creatures outside combat: movement, dragon fire, broadsides and arrivals. See world-turns.md.</summary>
public sealed partial class Ultima3Session
{
    private const byte Anything = 0xFF, HalfByte = 0x80, SignificantFlags = 6, MapMask = Ultima3Map.Width - 1;
    // Raw creature tiles.
    private const byte PirateShip = 0x3C, Guard = 0x48, LordBritish = 0x4C, Dragon = 0x74;
    private enum CreatureMode { Stays, Wanders, Follows, Attacks }

    /// <summary>Moves every creature from the last slot down. True if one reached the party and combat was fought.</summary>
    private async Task<bool> CreaturePass()
    {
        for (var slot = Ultima3Map.CreatureCount - 1; slot >= 0; slot--)
        {
            if (map.CreatureTiles[slot] == 0)
                continue;
            byte x, y;
            var mode = Place == Ultima3Place.Sosaria ? CreatureMode.Attacks :
                (CreatureMode)(map.CreatureFlags[slot] >> SignificantFlags);
            switch (mode)
            {
                case CreatureMode.Stays:
                    continue;
                case CreatureMode.Wanders:
                    if (Random.Next(Anything) < HalfByte)
                        continue;
                    // Nothing wanders into the first column or row, where a towne ends.
                    x = Stride(map.CreatureX[slot], DirectionOf(Random.Next(Anything)));
                    if (x == 0)
                        continue;
                    y = Stride(map.CreatureY[slot], DirectionOf(Random.Next(Anything)));
                    if (y == 0)
                        continue;
                    break;
                default:
                    x = Stride(map.CreatureX[slot], TowardsParty(X, map.CreatureX[slot]));
                    y = Stride(map.CreatureY[slot], TowardsParty(Y, map.CreatureY[slot]));
                    if (mode == CreatureMode.Attacks && (x, y) == (X, Y))
                    {
                        await StartCombat(slot);
                        return true;
                    }
                    break;
            }
            MoveCreature(slot, x, y);
        }
        return false;
    }

    /// <summary>Tries the diagonal, then the row change alone, then the column change alone.</summary>
    private void MoveCreature(int slot, byte x, byte y)
    {
        var (fromX, fromY) = (map.CreatureX[slot], map.CreatureY[slot]);
        var free = CanStand(slot, x, y);
        if (!free)
        {
            var column = x;
            (x, free) = (fromX, CanStand(slot, fromX, y));
            if (!free)
                (x, y, free) = (column, fromY, CanStand(slot, column, fromY));
        }
        var canFire = map.CreatureTiles[slot] is Dragon or PirateShip;
        if (free)
        {
            if ((x, y) == (X, Y))
                return;
            map[fromX, fromY] = map.CreatureGrounds[slot];
            (map.CreatureX[slot], map.CreatureY[slot]) = (x, y);
            map.CreatureGrounds[slot] = map[x, y];
            map[x, y] = map.CreatureTiles[slot];
        }
        if (canFire)
            FireAtParty(slot);
    }

    private bool CanStand(int slot, byte x, byte y)
    {
        const byte firstSwimmer = 0x2C, firstWalker = 0x40;
        var cell = map[x, y];
        var ground = map.CreatureTiles[slot] switch
        {
            Grass => cell == Grass,
            >= firstSwimmer and < firstWalker => cell == Water,
            _ => cell is Grass or Brush or Forest or Floor
        };
        return ground && map.FindCreature(x, y) < 0;
    }

    /// <summary>In Sosaria the shorter way round the edge counts.</summary>
    private int TowardsParty(byte party, byte creature) => DirectionOf((byte)(party - creature));

    private int DirectionOf(byte distance) =>
        Math.Sign(Place == Ultima3Place.Sosaria ? (sbyte)(distance << 2) : (sbyte)distance);

    private static byte Stride(byte from, int direction) => (byte)(from + direction & MapMask);

    /// <summary>
    /// Half the time, sends a shot up to three cells towards the party. It must start inside the view and hits only
    /// when a step lands on the party.
    /// </summary>
    private void FireAtParty(int slot)
    {
        const int range = 3;
        if (Random.Next(Anything) >= HalfByte)
            return;
        var (directionX, directionY) = (TowardsParty(X, map.CreatureX[slot]), TowardsParty(Y, map.CreatureY[slot]));
        var row = (byte)(ViewMiddle - Y + map.CreatureY[slot]);
        var column = (byte)(ViewMiddle - X + map.CreatureX[slot]);
        if (row >= ViewSize || column >= ViewSize)
            return;
        DrawView();
        Sound(Shot);
        for (var step = 0; step < range; step++)
        {
            row = (byte)(row + directionY);
            column = (byte)(column + directionX);
            var cell = row * ViewSize + column;
            if (row >= ViewSize || column >= ViewSize || view[cell] is MountainTile or WallTile or VoidTile)
                return;
            var tile = view[cell];
            view[cell] = Explosion;
            ShowView();
            view[cell] = tile;
            if (cell == ViewCentre)
            {
                BlastParty();
                return;
            }
        }
    }

    /// <summary>Seven turns in 135 bring one creature to a random cell of its own ground.</summary>
    private void SpawnCreature()
    {
        const byte spawnRange = 0x87;
        if (Place != Ultima3Place.Sosaria || Random.Next(spawnRange) < HalfByte)
            return;
        var slot = map.CreatureTiles.IndexOf((byte)0);
        if (slot < 0)
            return;
        var kind = Random.Next(rules.SpawnKinds);
        kind &= Random.Next(rules.SpawnKinds);
        var (tile, ground) = rules.Spawn(kind);
        // The slot keeps what was tried even when the place turns out to be wrong; only its tile is cleared.
        map.CreatureGrounds[slot] = ground;
        var x = Random.Next(Ultima3Map.Width);
        if (x == X)
            return;
        var y = Random.Next(Ultima3Map.Width);
        if (y == Y)
            return;
        (map.CreatureX[slot], map.CreatureY[slot]) = (x, y);
        map.CreatureFlags[slot] = Ultima3Map.Hostile;
        if (map[x, y] != ground)
            return;
        map.CreatureTiles[slot] = tile;
        map[x, y] = tile;
    }

    /// <summary>A trap, a shot or a fire: everyone who can act takes up to 77, and more on deeper levels.</summary>
    private void BlastParty()
    {
        const byte damageBits = 0x77;
        for (var i = 0; i < Party.Size; i++)
        {
            var member = Party.Members[i];
            if (!member.IsActive)
                continue;
            FlashHit(i);
            Damage(member, (byte)(Random.Next(Anything) & damageBits));
            Damage(member, (byte)((Level + 1) * 8));
        }
        ReportStatus();
    }

    private void FlashHit(int member)
    {
        Report(new Ultima3FlashMemberEvent(member));
        Sound(Blast);
        Report(new Ultima3FlashMemberEvent(member));
    }
}
