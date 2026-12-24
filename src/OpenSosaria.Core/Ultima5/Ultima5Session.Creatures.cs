using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Creatures and pirates in Britannia and the Underworld. See docs/re/ultima5/outdoors.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Creatures move every second time under the spell of quickness (2c55), and while the party rides or flies (2c57).</summary>
    internal bool SkipsForSpell { get; set; }
    internal bool SkipsForMount { get; set; }
    /// <summary>Where the creature that moved last came from (a526, a527). None goes there, whichever it is.</summary>
    internal byte LeftX { get; set; }
    internal byte LeftY { get; set; }

    /// <summary>Whether a thing outdoors moves by itself (MAINOUT_922c).</summary>
    private static bool IsCreature(int tile) => Kind(tile) == PirateShip || tile >= SeaHorse && Kind(tile) is not (Shard or Field);

    /// <summary>
    /// The creatures' turn (MAINOUT_9c30): one may appear, then each attacks or moves, from the last back. Once one has attacked, those
    /// after it only attack. Those outside the loaded map are gone.
    /// </summary>
    /// <returns>The number of attacks.</returns>
    internal async Task<int> MoveCreatures()
    {
        if (State.Aura == TimeStop)
            return 0;
        if (State.Aura == Quickness && (SkipsForSpell = !SkipsForSpell))
            return 0;
        if ((IsRiding || IsOnCarpet) && (SkipsForMount = !SkipsForMount))
            return 0;
        if (Random.Next(30, 1) < DangerHere())
            AddCreature();
        var attacks = 0;
        for (var index = Ultima5Object.Count - 1; index > 0; index--)
        {
            if (!IsCreature(State.Object(index).Tile))
                continue;
            if (await AttackParty(index))
                attacks++;
            if (attacks == 0)
                MoveCreature(index);
        }
        for (var index = Ultima5Object.Count - 1; index > 0; index--)
        {
            var thing = State.Object(index);
            if (IsCreature(thing.Tile) && ((byte)(thing.X - State.CornerX) >= Ultima5State.MapSide || (byte)(thing.Y - State.CornerY) >= Ultima5State.MapSide))
                SetObject(index, 0, 0, 0, 0, 0, 0);
        }
        return attacks;
    }

    /// <summary>
    /// How likely a creature appears, in thirtieths and one less (MAINOUT_8f5c): nothing on a road, more in swamps and hills. Night adds to it,
    /// from eight in the evening. The program has that hour as 32 (20 hexadecimal), so there it begins at midnight.
    /// </summary>
    internal int DangerHere()
    {
        const int programsEvening = 0x20, evening = 20, morning = 5, atNight = 3, below = 3;
        if (State.IsUnderground)
            return below;
        var danger = State.Cell(State.Y, State.X) switch
        {
            >= FirstRoad and <= LastRoad => 0,
            Swamp or >= Trees and <= LastHills => 2,
            _ => 1
        };
        return State.Hour >= (rules.PlaysAsProgram ? programsEvening : evening) || State.Hour < morning ? danger + atNight : danger;
    }

    /// <summary>A creature that fits the ground appears out of sight, if one is found in 128 tries (MAINOUT_9194).</summary>
    private void AddCreature()
    {
        const int tries = 128;
        const byte wholeHull = 100;
        for (var count = 0; count < tries; count++)
        {
            ChooseHiddenCell();
            byte x = (byte)State.StepX, y = (byte)State.StepY;
            var ground = State.Cell(y, x);
            var tile = ChooseCreature(ground);
            if (tile == 0 || tile == PirateShip && (ground & 0xF0) == 0x60)
                continue;
            SetObject(FindFreeObject(), tile, tile, x, y, State.Floor, tile == PirateShip ? wholeHull : (byte)0);
            return;
        }
    }

    /// <summary>A cell of the loaded map at least seven columns and seven rows away (MAINOUT_911e).</summary>
    private void ChooseHiddenCell()
    {
        do
        {
            State.StepX = (byte)(Random.Next(31) + State.CornerX);
            State.StepY = (byte)(Random.Next(31) + State.CornerY);
        }
        while (!IsFar(State.StepX - State.X) || !IsFar(State.StepY - State.Y));

        static bool IsFar(int distance) => Math.Abs(distance) is >= 7 and < 0x100 - 6;
    }

    /// <summary>What appears on a kind of ground, or 0 (MAINOUT_901e).</summary>
    private byte ChooseCreature(byte ground)
    {
        var isBelow = State.IsUnderground;
        if (ground <= Shoals || (ground & 0xF0) == 0x60 || Kind(ground) is Waterfall or 0xE4)
        {
            if (Random.Next(64) >= 16)
                return 0;
            if (!isBelow && ground == DeepWater && Random.Next(7) == 7)
                return Whirlpool;
            return isBelow ? Weighted(rules.LowerSeaChances, rules.LowerSeaCreatures) : Weighted(rules.SeaChances, rules.SeaCreatures);
        }
        if (ground == Desert)
            return Random.Next(3) == 0 ? SandTrap : (byte)0;
        if (ground == Swamp && State.Floor == Underworld)
            return Rotworm;
        if (ground is Mountains or Peaks || ground >= Hut && Kind(ground) != 0x30)
            return 0;
        return isBelow ? Weighted(rules.LowerLandChances, rules.LowerLandCreatures) : Weighted(rules.LandChances, rules.LandCreatures);

        // MAINOUT_8fd4. The chances of each list add up to 256.
        byte Weighted(ReadOnlySpan<byte> chances, ReadOnlySpan<byte> creatures)
        {
            var left = Random.Next(255);
            var index = 0;
            while (left >= chances[index])
                left -= chances[index++];
            return creatures[index];
        }
    }

    /// <summary>The distance between two places on the round world.</summary>
    private static int AcrossWorld(byte one, byte other)
    {
        var distance = Math.Abs(one - other);
        return distance > 0x7F ? 0x100 - distance : distance;
    }

    /// <summary>
    /// A creature attacks if it can (MAINOUT_94ea): from the next cell, or from up to three cells away if it is a serpent, a dragon or a
    /// pirate whose broadside bears.
    /// </summary>
    private async Task<bool> AttackParty(int index)
    {
        const int range = 3, fire = 3;
        var thing = State.Object(index);
        int columns = AcrossWorld(thing.X, State.X), rows = AcrossWorld(thing.Y, State.Y);
        if (columns + rows == 1)
        {
            await StrikeFromBeside(index);
            return true;
        }
        if (columns > range || rows > range)
            return false;
        if (thing.Tile is Serpent or Dragon)
        {
            if (Random.Next(7) != 0)
                return false;
            Redraw();
            Slide(1300, 300, 5, 100);
            if (ShootAtParty(fire, thing))
            {
                FlashCell(State.Y, State.X);
                StrikeParty();
            }
            return true;
        }
        if (Kind(thing.Tile) != PirateShip || columns != 0 && rows != 0)
            return false;
        PrintText("broadside");
        FireBroadside(rows, columns, index);
        return true;
    }

    private bool ShootAtParty(int kind, Ultima5Object from) => FireAt(kind, ViewMiddle, ViewMiddle, (sbyte)(from.Y - State.Y) + ViewMiddle,
        (sbyte)(from.X - State.X) + ViewMiddle);

    /// <summary>A pirate ship turns its side to the party and fires (MAINOUT_9338).</summary>
    private void FireBroadside(int rows, int columns, int index)
    {
        const int ball = 1;
        var ship = State.Object(index);
        if (columns == 0 && ship.Shown is PirateShip or PirateShip + 2)
            ship.Shown = (byte)((Random.Next(3) & 2) + PirateShip + 1);
        if (rows == 0 && ship.Shown is PirateShip + 1 or PirateShip + 3)
            ship.Shown = (byte)((Random.Next(3) & 2) + PirateShip);
        Redraw();
        Slide(1300, 300, 5, 100);
        if (!ShootAtParty(ball, ship))
            return;
        Redraw();
        FlashCell(State.Y, State.X);
        StrikeParty();
    }

    /// <summary>What a creature next to the party does (MAINOUT_9418).</summary>
    private async Task StrikeFromBeside(int index)
    {
        const byte poolX = 0x22, poolY = 0x12;
        var thing = State.Object(index);
        switch (Kind(thing.Tile))
        {
            case Whirlpool:
                if (State.Vehicle == OnFoot)
                    break;
                thing.Tile = thing.Shown = 0;
                PrintText("whirlpool");
                var vehicle = State.Vehicle;
                State.Vehicle = Whirlpool;
                Redraw();
                Slide(660, 150, 40, 7800);
                State.Vehicle = vehicle;
                StrikeParty();
                (State.Floor, State.X, State.Y) = (Underworld, poolX, poolY);
                LoadBritannia();
                return;
            case SandTrap:
                break;
            default:
                Redraw();
                PrintText("attacked");
                if (State.Cell(State.Y, State.X) <= Shoals && (IsOnCarpet || IsInSkiff))
                    break;
                await BeginFight(index);
                return;
        }
        StrikeParty();
    }

    /// <summary>
    /// A blow to the party outdoors (MAINOUT_926e). A ship takes it on its hull. When that breaks, the party takes to a skiff or a carpet,
    /// or drowns.
    /// </summary>
    private void StrikeParty()
    {
        if (!IsShip(State.Vehicle))
        {
            HurtAll();
            return;
        }
        var ship = State.Object(0);
        var damage = Random.Next(30, 1);
        if (damage < ship.Quality)
        {
            ship.Quality -= (byte)damage;
            ShowParty();
            return;
        }
        PrintText("ship-sunk");
        if (ship.Extra != 0 || State.Carpets != 0)
        {
            PrintText("abandon-ship");
            if (ship.Extra != 0)
                State.Vehicle = (byte)(Skiff + (State.Vehicle & 3));
            else
            {
                State.Carpets--;
                State.Vehicle = (byte)(Carpet + Random.Next(1));
            }
            PartyChanged = true;
            return;
        }
        State.Vehicle = 0;
        ShowParty();
        Redraw();
        Slide(660, 150, 40, 7800);
        PrintText("drowning");
        while (FindFirstAble() != -1)
        {
            FlashCell(State.Y, State.X);
            HurtAll();
        }
    }

    /// <summary>A creature's way of moving (MAINOUT_9b5c).</summary>
    private void MoveCreature(int index)
    {
        const int alwaysMoves = 4;
        var thing = State.Object(index);
        switch (Kind(thing.Tile))
        {
            case Whirlpool:
                thing.Quality ^= 1;
                if (thing.Quality == 0)
                    return;
                if (Random.Next(1) == 0)
                {
                    Wander(index);
                    return;
                }
                break;
            case Shadowlord when thing.Tile == Shadowlord:
                // The program counts its turns near the party, but nothing comes of it.
                if (IsInRing(thing))
                    thing.Quality++;
                break;
            case PirateShip:
                if (State.Wind == 0)
                    return;
                var delay = rules.PirateDelay(thing.Tile - PirateShip, State.Wind);
                if (delay != alwaysMoves && ++thing.Extra > delay)
                {
                    thing.Extra = 0;
                    return;
                }
                break;
        }
        ComeNearer(index);
    }

    /// <summary>Whether a creature is in a ring around the party (MAINOUT_96ba).</summary>
    private bool IsInRing(Ultima5Object thing)
    {
        int columns = AcrossWorld(thing.X, State.X), rows = AcrossWorld(thing.Y, State.Y);
        return columns <= ViewMiddle && rows <= ViewMiddle && rules.ShadowlordRing[rows * ViewSide + columns] != 0;
    }

    /// <summary>A creature comes a step nearer, first along one axis chosen at random, or wanders if it cannot (MAINOUT_99a4).</summary>
    private void ComeNearer(int index)
    {
        var thing = State.Object(index);
        int columns = -Math.Sign((sbyte)(thing.X - State.X)), rows = -Math.Sign((sbyte)(thing.Y - State.Y));
        var isAcross = Random.Next(1) == 1;
        if (TryStep(isAcross) || TryStep(!isAcross))
            return;
        Wander(index);

        bool TryStep(bool across)
        {
            var (down, right) = across ? (0, columns) : (rows, 0);
            if (down == 0 && right == 0)
                return false;
            int x = thing.X + right, y = thing.Y + down;
            if (!CanCreatureEnter(y, x, index) || x == LeftX && y == LeftY)
                return false;
            StepCreature(down, right, index);
            return true;
        }
    }

    /// <summary>MAINOUT_9652. Cells past the world's edge are free of objects for it, wherever they are.</summary>
    private bool CanCreatureEnter(int y, int x, int index) =>
        CanEnter(State.Cell(y, x), State.Object(index).Tile) && FindObjectBackwards(x, y, State.Floor) == 0;

    /// <summary>A step in a direction chosen at random, if nothing bars it (MAINOUT_98cc).</summary>
    private void Wander(int index)
    {
        var (rows, columns) = Random.Next(3) switch { 0 => (-1, 0), 1 => (0, 1), 2 => (1, 0), _ => (0, -1) };
        var thing = State.Object(index);
        if (CanCreatureEnter(thing.Y + rows, thing.X + columns, index))
            StepCreature(rows, columns, index);
    }

    /// <summary>
    /// A creature goes to the next cell (MAINOUT_9748). Rough ground stops those that do not fly half of the time, woods and hills two times
    /// in three. A moongate takes it away.
    /// </summary>
    private void StepCreature(int rows, int columns, int index)
    {
        var thing = State.Object(index);
        int x = thing.X + columns, y = thing.Y + rows;
        var ground = State.Cell(y, x);
        if (Kind(thing.Tile) == PirateShip)
            thing.Tile = thing.Shown = (byte)(PirateShip + (rows, columns) switch { (-1, _) => 0, (0, 1) => 1, (1, _) => 2, _ => 3 });
        else if (thing.Tile is not (Dragon or Bat or Daemon or Mongbat))
        {
            if (ground is Swamp or Brush or Desert or ThickBrush or DesertEdge or DesertEdgeLast && Random.Next(1) == 0)
                return;
            if (ground is >= Trees and <= LastHills && Random.Next(2) != 2)
                return;
        }
        (LeftX, LeftY) = (thing.X, thing.Y);
        (thing.X, thing.Y) = ((byte)x, (byte)y);
        SightChanged |= 2;
        if (ground == Moongate)
            thing.Tile = thing.Shown = 0;
    }

    /// <summary>One time in eight, trolls lie in wait for a party that crosses a bridge on foot (MAINOUT_9db8). Each member sneaks past.</summary>
    private async Task MeetTrolls()
    {
        if (Random.Next(7) != 0 || State.Vehicle != OnFoot)
            return;
        Redraw();
        PrintText("trolls");
        Watch(10);
        for (var index = 0; index < State.PartyCount; index++)
        {
            var character = State.Character(index);
            if (character.Status is Ultima5Character.Dead or Ultima5Character.Asleep)
                continue;
            Print(character.Name);
            PrintText("trolls-sneak");
            for (var dot = 0; dot < 3; dot++)
            {
                Watch(5);
                Put((byte)'.');
            }
            PrintText("trolls-line");
            if (Random.Next(30, 1) <= character.Dexterity)
                continue;
            await PayTrolls();
            return;
        }
        PrintText("trolls-evaded");
    }

    /// <summary>The trolls ask for a toll, less from the strong (MAINOUT_9d0e), and fight if they do not get it.</summary>
    private async Task PayTrolls()
    {
        PrintText("trolls-toll");
        FindFirstAble();
        var toll = (short)(99 - State.Character(State.StepX).Strength * 3);
        // From a strength of 34 on the program's trolls pay the party.
        if (toll < 0 && !rules.PlaysAsProgram)
            toll = 0;
        PrintNumber(toll, 2);
        PrintText("trolls-pay");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.YesNo, "YN");
        while (key is not ('Y' or 'N'));
        Put((byte)key);
        Put((byte)'\n');
        if (key == 'Y')
        {
            PartyChanged = true;
            State.Gold -= toll;
            if (State.Gold >= 0)
                return;
            State.Gold += toll;
        }
        var index = FindFreeObject();
        SetObject(index, Troll, 0, State.X, State.Y, 0, 0);
        await BeginFight(index);
        ForgetFoe(index);
    }
}
