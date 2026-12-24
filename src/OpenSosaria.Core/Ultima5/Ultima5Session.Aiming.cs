namespace OpenSosaria.Core;

/// <summary>Distances, the player's aim, shots and blows, for weapons and spells. See docs/re/ultima5/battle.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Whole cells between two places, rounded down (routine e66a).</summary>
    private static int CellsBetween(int y, int x, int otherY, int otherX)
    {
        var square = (y - otherY) * (y - otherY) + (x - otherX) * (x - otherX);
        var root = 0;
        for (var odd = 1; odd <= square; odd += 2)
        {
            square -= odd;
            root++;
        }
        return root;
    }

    /// <summary>Whole cells between two in a fight (routine e6b4).</summary>
    internal int DistanceBetween(int index, int other) => CellsBetween(Actor(index).Y, Actor(index).X, Actor(other).Y, Actor(other).X);

    /// <summary>The cell of the view that directions start from: the sight, whoever has the turn in a fight, or the middle.</summary>
    public (int Row, int Column) StandingCell
    {
        get
        {
            const int middle = Ultima5ViewEvent.Size / 2;
            if (Expects == Ultima5Input.Aim && State.Aims != 0)
                return (State.AimY, State.AimX);
            return State.IsInFight && State.Acting < Ultima5Actor.Count ? (Actor(State.Acting).Y, Actor(State.Acting).X) : (middle, middle);
        }
    }

    /// <summary>
    /// The player moves the sight to a cell in range (routine e6e4). It starts at the one aimed at last. The cell is in AimX and AimY afterwards.
    /// </summary>
    /// <returns>The distance, or 0 if the player gave up.</returns>
    internal async Task<int> AimInFight(int range, int index)
    {
        var actor = Actor(index);
        State.Aims = 1;
        int last = State.Object(actor.Thing).Extra;
        if (last >= Ultima5Actor.Count || Actor(last).Is(Ultima5ActorFlags.Gone | Ultima5ActorFlags.Unseen) || Actor(last).IsFree ||
            State.Object(Actor(last).Thing).Tile == 0 || range < DistanceBetween(last, index))
            last = index;
        (State.AimX, State.AimY) = (Actor(last).X, Actor(last).Y);
        while (true)
        {
            Redraw();
            var key = await ReadCommandKey(Ultima5Input.Aim);
            var isAtSelf = State.AimX == actor.X && State.AimY == actor.Y;
            if (key == Ultima5Keys.Escape || key == ' ' && isAtSelf)
            {
                State.Aims = 0;
                Put((byte)'\n');
                return 0;
            }
            if (key is ' ' or 'A' or Ultima5Keys.Enter && !isAtSelf)
            {
                Put((byte)'\n');
                if (SpellPower != 0)
                    Noise(700, SpellPower * 1600 + 8000, 800);
                State.Aims = 0;
                return CellsBetween(actor.Y, actor.X, State.AimY, State.AimX);
            }
            var (stepX, stepY) = key switch
            {
                West => (-1, 0),
                East => (1, 0),
                North => (0, -1),
                South => (0, 1),
                0xD3 => (-1, -1),
                0xD4 => (-1, 1),
                0xD5 => (1, -1),
                0xD6 => (1, 1),
                _ => (0, 0)
            };
            var (x, y) = (State.AimX + stepX, State.AimY + stepY);
            if (CellsBetween(actor.Y, actor.X, y, x) <= range && IsOnField(y, x))
                (State.AimX, State.AimY) = ((byte)x, (byte)y);
        }
    }

    /// <summary>Who is in a cell, or -1 (routine e928). The dead, those dragged under and a corpser in its hole cannot be hit.</summary>
    internal int ActorAt(int row, int column)
    {
        const byte hiddenCorpser = 0xF4;
        for (var index = 0; index < Ultima5Actor.Count; index++)
        {
            var actor = Actor(index);
            if (actor.X == column && actor.Y == row && State.Object(actor.Thing).Shown != hiddenCorpser &&
                actor.Is(Ultima5ActorFlags.Member | Ultima5ActorFlags.Foe) && !actor.Is(Ultima5ActorFlags.Gone | Ultima5ActorFlags.Swallowed))
                return index;
        }
        return -1;
    }

    /// <summary>A random cell of the field beside another or the cell itself, in StepX and StepY (routine e9b4).</summary>
    private void PickNeighbour(int row, int column)
    {
        do
        {
            State.StepX = (short)(Random.Next(3, 1) + column - 2);
            State.StepY = (short)(Random.Next(3, 1) + row - 2);
        }
        while (!IsOnField(State.StepY, State.StepX));
    }

    /// <summary>
    /// A shot flies to a cell, or to one beside it if it misses, and stops at what bars its way (routine ea02). Oil and field spells leave a
    /// field there. A morning star and a halberd reach over everything. A shot that missed can hit another one; a spell that failed does not.
    /// The program has no answer for the miss of a polearm, which then counts as a hit on whoever stands beside the target. Ours hits nobody.
    /// </summary>
    /// <returns>Who was struck, or -1. StepX and StepY tell where the shot ended.</returns>
    internal int Shoot(int missile, bool hits, int row, int column, int attacker)
    {
        int fromX = Actor(attacker).X, fromY = Actor(attacker).Y;
        if (!hits)
        {
            var (aimedX, aimedY) = (column, row);
            do
                PickNeighbour(aimedY, aimedX);
            while (State.StepX == fromX && State.StepY == fromY);
            (column, row) = (State.StepX, State.StepY);
        }
        if (AttackInUse is not (Ultima5Attack.MorningStar or Ultima5Attack.Halberd))
        {
            if (!FireAt(missile, row, column, fromY, fromX))
            {
                (column, row) = (State.StepX, State.StepY);
                return -1;
            }
            PressPlate(row, column);
        }
        else if (!hits && !rules.PlaysAsProgram)
            return -1;
        var struck = ActorAt(row, column);
        byte field = AttackInUse switch
        {
            Ultima5Attack.FlamingOil or Ultima5Attack.FireField => FireFieldTile,
            Ultima5Attack.PoisonField => PoisonFieldTile,
            Ultima5Attack.SleepField => SleepFieldTile,
            Ultima5Attack.EnergyField => EnergyFieldTile,
            _ => 0
        };
        if (field != 0)
            PlaceThing(field, column, row);
        (State.StepX, State.StepY) = ((short)column, (short)row);
        return (SpellPower == 0 || hits) && struck != State.Acting ? struck : -1;
    }

    /// <summary>How many of a thing the party has besides what is worn (57c0).</summary>
    private ref byte Stock(int thing) => ref State.At(0x57C0 + thing);

    /// <summary>
    /// A weapon that was thrown is replaced from the stock or gone, and a shot takes an arrow or a quarrel (routine eb5c). With the last one all bows
    /// go back to the stock. Spells take nothing.
    /// </summary>
    private void UseUp(int distance, byte weapon)
    {
        if (SpellPower != 0)
            return;
        switch (weapon)
        {
            case Ultima5Attack.Dagger or Ultima5Attack.Spear or Ultima5Attack.ThrowingAxe when distance >= 2:
                TakeFromStock(weapon);
                break;
            case Ultima5Attack.Bow or Ultima5Attack.MagicBow:
                Spend(Ultima5Attack.Arrows);
                break;
            case Ultima5Attack.Crossbow:
                Spend(Ultima5Attack.Quarrels);
                break;
        }

        void Spend(byte shots)
        {
            if (--Stock(shots) == 0)
                Stock(weapon) += (byte)TakeOffAll(weapon);
        }
    }

    private void TakeFromStock(byte weapon)
    {
        if (Stock(weapon) == 0)
            TakeOff(weapon, Actor(State.Acting).Number);
        else
            Stock(weapon)--;
    }

    /// <summary>
    /// Whether a foe beside one keeps it from shooting or casting: the last that struck at it, if awake and in time (routine ebdc).
    /// </summary>
    internal bool IsInterferedWith(int index)
    {
        int foe = EngagedBy(index);
        if (foe == None || Actor(foe).IsFree || !IsHostile(foe) || Actor(foe).Is(Ultima5ActorFlags.Asleep | Ultima5ActorFlags.Swallowed) ||
            State.Aura == TimeStop || DistanceBetween(foe, index) != 1)
            return false;
        Put((byte)'\n');
        ShowActor(foe);
        PrintText("interferes");
        return true;
    }

    /// <summary>One attacks with each of its weapons in turn: helmet, weapon hand, shield hand (routine ef76, with ef1c).</summary>
    /// <param name="weapons">How many it has.</param>
    internal async Task AttackInTurn(int weapons, int index)
    {
        if (!Actor(index).IsMember || weapons == 0)
        {
            AttackInUse = Ultima5Attack.BareHands;
            PrintText("attack-bare");
            await AttackWith(Ultima5Attack.BareHands, index);
            return;
        }
        int member = Actor(index).Number;
        if (weapons > 1)
        {
            MoveCursor(Current.Row, 0);
            Put((byte)' ');
        }
        foreach (var place in (int[])[Helmet, WeaponHand, ShieldHand])
        {
            var weapon = State.Character(member).Worn[place];
            if (!IsWeapon(weapon))
                continue;
            if (weapons > 1)
            {
                (SpellPower, IsMagicAttack) = (0, 0);
                Put((byte)'\n');
                Print(text["weapon", weapon]);
                PrintText("weapon-line");
            }
            AttackInUse = weapon;
            PrintText("fight-attack");
            await AttackWith(weapon, State.Acting);
        }
    }

    /// <summary>
    /// The player aims and attacks (routine ee32). Attack spells call it with their own number: set <see cref="AttackInUse"/>, <see cref="SpellPower"/>
    /// and <see cref="IsMagicAttack"/> before.
    /// </summary>
    internal async Task AttackWith(byte attack, int index)
    {
        // The program looks up a charmed foe's range in the weapons' table, past its end; it finds a number larger than the field. Ours has its own.
        const int everywhere = 105;
        var actor = Actor(index);
        if (attack > Ultima5Attack.Halberd)
            IsMagicAttack = 1;
        int range, missile;
        if (actor.IsMember)
            (range, missile) = attack == Ultima5Attack.BareHands ? (0, 0) : (rules.Attack(attack).Range, rules.Attack(attack).Missile);
        else
        {
            var foe = rules.Foe(actor.Number);
            (range, missile) = (foe.Range <= 1 ? 0 : rules.PlaysAsProgram ? everywhere : foe.Range, foe.Missile);
        }
        if (range != 0)
        {
            await ShootWith(missile, attack, range, index);
            return;
        }
        PrintText("aim");
        var distance = await AimInFight(1, index);
        var target = ActorAt(State.AimY, State.AimX);
        if (distance == 0 || target == -1)
        {
            PrintText("nothing-hit");
            return;
        }
        State.Object(actor.Thing).Extra = (byte)target;
        HitNeighbour(attack, target, index);
    }

    /// <summary>A shot or a throw at a cell (routine ec48).</summary>
    private async Task ShootWith(int missile, byte attack, int range, int index)
    {
        if (attack is Ultima5Attack.Bow or Ultima5Attack.Crossbow or Ultima5Attack.MagicBow or Ultima5Attack.FlamingOil or Ultima5Attack.Sling && IsInterferedWith(index))
            return;
        PrintText("aim-shot");
        var distance = await AimInFight(range, index);
        if (distance == 0)
            return;
        Slide(1300, 300, 5, 100);
        if (attack == Ultima5Attack.FlamingOil)
            TakeFromStock(attack);
        var actor = Actor(index);
        var thing = State.Object(actor.Thing);
        thing.Extra = None;
        var target = ActorAt(State.AimY, State.AimX);
        var hits = true;
        // In the program a shot at an empty cell takes nothing, and a thrown weapon comes back from there.
        if (target < 0 && !rules.PlaysAsProgram)
            UseUp(distance, attack);
        if (target >= 0)
        {
            thing.Extra = (byte)target;
            UseUp(distance, attack);
            hits = Hits(attack, index, target);
        }
        var struck = Shoot(missile, hits, State.AimY, State.AimX, index);
        var (x, y) = (State.StepX, State.StepY);
        if (struck >= 0)
        {
            FlashObject(struck);
            Put((byte)'\n');
            Strike(index, struck);
            ShowWound(index, struck);
        }
        else if (target >= 0)
        {
            Put((byte)'\n');
            ShowMiss(target);
        }
        if (attack == Ultima5Attack.MagicAxe)
            FireAt(missile, actor.Y, actor.X, y, x);
    }

    /// <summary>A blow at a neighbour (routine edd8).</summary>
    private void HitNeighbour(byte attack, int target, int index)
    {
        Slide(400, 750, 5, 150);
        Put((byte)'\n');
        if (!Hits(attack, index, target))
        {
            ShowMiss(target);
            return;
        }
        FlashObject(target);
        Strike(index, target);
        ShowWound(index, target);
    }
}
