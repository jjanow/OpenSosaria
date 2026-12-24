namespace OpenSosaria.Core;

/// <summary>What the program does with foes and with charmed members. See docs/re/ultima5/foes.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Whether no foe can use magic: the spell of negation, or Lord British's crown.</summary>
    private bool IsFoesMagicNegated => State.Aura is NegationAura or CrownAura;

    /// <summary>One to thirty, by which hits, spells and treasure are decided (routine 3abe).</summary>
    private int Roll30() => TrapDamage();

    /// <summary>The turn of one whom the program moves (routine a684).</summary>
    internal void TakeFoeTurn()
    {
        int index = State.Acting;
        var actor = Actor(index);
        AttackInUse = 0;
        if (State.Aura == TimeStop || State.Aura == Quickness && Random.Next(1) == 0 || actor.Is(Ultima5ActorFlags.Swallowed))
            return;
        if (actor.Is(Ultima5ActorFlags.Asleep))
        {
            const int wakes = 16;
            if (Random.Next(wakes) == wakes)
                Wake(index);
            return;
        }
        if (actor.Number == Ultima5Foe.Corpser)
            State.Object(actor.Thing).Animation = 0;
        if (!actor.Is(Ultima5ActorFlags.Flees))
        {
            if (UsePower(index) || AttackNearest(index))
                return;
        }
        else
        {
            if (!actor.IsMember && Random.Next(3) == 3)
                actor.HitPoints++;
            JudgeWounds(index);
        }
        if (!StepFoe(index))
        {
            if (actor.Is(Ultima5ActorFlags.Flees))
                AttackNearest(index);
            return;
        }
        if ((Outcome & OutcomeLeft) != 0)
        {
            Put((byte)'\n');
            SoundLeaving();
            ShowActor(index);
            PrintText("foe-escapes");
            RemoveActor(index);
            if (actor.Number == Ultima5Foe.Shadowlord)
                FreeCharmed();
        }
        Redraw();
    }

    /// <summary>
    /// The nearest of the other side (routine afc0). StepX and StepY get the direction to it, or away from it for one who flees. If no opponent is
    /// left a charmed member comes to; if there is none, all foes flee from the middle of the field.
    /// </summary>
    /// <returns>Its number, or -1.</returns>
    internal int FindNearest(int index)
    {
        const byte doom = 0x28;
        var actor = Actor(index);
        var side = IsHostile(index);
        if (State.Aura == ConfusionAura && Ability(AbilityKind.Intelligence, index) < Roll30())
            side = false;
        var (nearest, target, x, y) = (99, -1, 0, 0);
        for (var i = Ultima5Actor.Count - 1; i >= 0; i--)
        {
            var other = Actor(i);
            if (i == index || other.IsFree || other.Is(Ultima5ActorFlags.Gone) || IsHostile(i) == side || other.Is(Ultima5ActorFlags.Swallowed))
                continue;
            if (other.Is(Ultima5ActorFlags.Unseen) && State.LocationBefore != doom && actor.Number != Ultima5Foe.Shadowlord)
                continue;
            var distance = DistanceBetween(index, i);
            if (distance < nearest)
                (nearest, target, x, y) = (distance, i, other.X, other.Y);
        }
        if (target == -1)
        {
            // The program does not set a cell for the one who comes to. It finds what lies on its stack: a number past the right side, and the own column.
            (x, y) = (ViewSide, actor.X);
            target = FreeCharmed();
            if (target != -1 && !rules.PlaysAsProgram)
                (x, y) = (Actor(target).X, Actor(target).Y);
        }
        if (target == -1)
        {
            for (var i = Ultima5Actor.Count - 1; i >= FirstFoe; i--)
                if (Actor(i).IsFoe)
                {
                    Actor(i).HitPoints = 1;
                    Actor(i).Set(Ultima5ActorFlags.Flees);
                }
            (x, y) = (FieldMiddle, FieldMiddle);
        }
        var towards = actor.Is(Ultima5ActorFlags.Flees) ? -1 : 1;
        State.StepX = (short)(Math.Sign(x - actor.X) * towards);
        State.StepY = (short)(Math.Sign(y - actor.Y) * towards);
        return target == index ? -1 : target;
    }

    /// <summary>
    /// A step towards the target or away from it, or a teleport (routine b174). Mimics and reapers stay where they are. The step is along one axis: half the time
    /// the vertical one is tried first and alone. If that is barred, four random directions are tried.
    /// </summary>
    /// <returns>Whether it moved. For the program one that found no way in its last try counts as moved, unless that try was to the south.</returns>
    internal bool StepFoe(int index)
    {
        var actor = Actor(index);
        if (actor.Number is Ultima5Foe.Reaper or Ultima5Foe.Mimic)
            return false;
        if (!actor.IsMember && rules.Foe(actor.Number).Is(Ultima5FoeTraits.Teleports) && !IsFoesMagicNegated && (IsHeldInFight(index) || Random.Next(3) != 3) &&
            PickCell() && CanStandInFight(State.StepY, State.StepX, State.Object(actor.Thing).Tile))
        {
            MoveActor(index, State.StepX, State.StepY);
            ShowActor(index);
            PrintText("teleports");
            return true;
        }
        if (IsHeldInFight(index))
            return false;
        FindNearest(index);
        var moves = true;
        if (Random.Next(0xFF) >= 0x80 && !IsBarred(index, actor.Y, actor.X + State.StepX))
            State.StepY = 0;
        else if (!IsBarred(index, actor.Y + State.StepY, actor.X))
            State.StepX = 0;
        else
            moves = false;
        for (var tries = 4; tries > 0 && !moves; tries--)
        {
            var direction = Random.Next(3);
            (State.StepX, State.StepY) = direction switch { 0 => ((short)0, (short)1), 1 => ((short)1, (short)0), 2 => ((short)0, (short)-1), _ => ((short)-1, (short)0) };
            moves = !IsBarred(index, actor.Y + State.StepY, actor.X + State.StepX);
            if (moves)
                break;
            (State.StepX, State.StepY) = (0, 0);
            if (tries == 1 && (direction == 0 || !rules.PlaysAsProgram))
                return false;
        }
        MoveActor(index, actor.X + State.StepX, actor.Y + State.StepY);
        if (!IsOnField(actor.Y, actor.X))
            Outcome = OutcomeLeft;
        return true;
    }

    /// <summary>
    /// The nearest opponent is attacked if it is in reach: from beside, or with a shot (routine a4b6). A charmed member strikes only at a neighbour, with
    /// the damage of a two-handed sword.
    /// </summary>
    /// <returns>Whether that took the turn.</returns>
    internal bool AttackNearest(int index)
    {
        const int amulet = 5, bitten = 5;
        const byte charmedAttack = 0x21, opens = 0x20;
        var actor = Actor(index);
        var thing = State.Object(actor.Thing);
        var target = FindNearest(index);
        if (target < 0)
            return false;
        var victim = Actor(target);
        if (actor.Is(Ultima5ActorFlags.Charmed))
        {
            if (DistanceBetween(target, index) != 1)
                return false;
            AttackInUse = charmedAttack;
            HitNeighbour(charmedAttack, target, index);
            return true;
        }
        var foe = rules.Foe(actor.Number);
        var goesAstray = victim.IsMember && State.Character(victim.Number).Worn[amulet] == Ultima5Attack.AmuletOfTurning && foe.Is(Ultima5FoeTraits.ShootsMagic) &&
            Random.Next(0xFF) < 0x80;
        var distance = DistanceBetween(target, index);
        if (distance > foe.Range)
            return false;
        if (actor.Number == Ultima5Foe.Mimic)
            thing.Animation = opens;
        if (distance != 1)
            return FoeShoots(goesAstray, target, index);
        if (actor.Number == Ultima5Foe.Corpser)
            thing.Animation = opens;
        SoundFoeAttack();
        EngagedBy(target) = (byte)index;
        if (!Hits(0, index, target))
            return true;
        if (foe.Is(Ultima5FoeTraits.StealsFood) && Random.Next(3) != 0 && State.Food != 0)
        {
            PrintText("thief");
            ShowActor(index);
            PrintText("stole-food");
            State.Food = (short)Math.Max(State.Food - bitten, 0);
            Slide(800, 2000, 1, 50);
            ShowParty();
            return true;
        }
        FlashObject(target);
        Put((byte)'\n');
        Strike(index, target);
        ShowWound(index, target);
        return true;
    }

    private void SoundFoeAttack() => Slide(750, 400, 5, 150);

    /// <summary>A foe shoots half the time, a mimic always (routine a3de).</summary>
    private bool FoeShoots(bool goesAstray, int target, int index)
    {
        var number = Actor(index).Number;
        var foe = rules.Foe(number);
        if (number != Ultima5Foe.Mimic && Random.Next(0xFF) >= 0x80 || foe.Is(Ultima5FoeTraits.ShootsMagic) && IsFoesMagicNegated)
            return false;
        SoundFoeAttack();
        var struck = Shoot(foe.Missile, !goesAstray && Hits(0, index, target), Actor(target).Y, Actor(target).X, index);
        if (struck < 0)
            return true;
        FlashObject(struck);
        Put((byte)'\n');
        Strike(index, struck);
        ShowWound(index, struck);
        return true;
    }

    /// <summary>
    /// A foe's magic instead of an attack (routine e2d4): it possesses a member, disappears or reappears, or brings a daemon. Each needs its trait and luck,
    /// and none works where magic is negated.
    /// </summary>
    internal bool UsePower(int index)
    {
        const Ultima5ActorFlags beyondReach = Ultima5ActorFlags.Charmed | Ultima5ActorFlags.Swallowed | Ultima5ActorFlags.Asleep | Ultima5ActorFlags.Unseen |
            Ultima5ActorFlags.Gone;
        const int seldom = 0x20;
        const byte daemonTile = 0xD8;
        var actor = Actor(index);
        if (IsFoesMagicNegated || actor.IsMember)
            return false;
        var foe = rules.Foe(actor.Number);
        var thing = State.Object(actor.Thing);
        if (foe.Is(Ultima5FoeTraits.Possesses))
        {
            var target = Random.Next(Ultima5Actor.Count - 1);
            var victim = Actor(target);
            if (victim.IsMember && !victim.Is(beyondReach))
            {
                if (Resists(0, target, index))
                    return true;
                Put((byte)'\n');
                victim.Set(Ultima5ActorFlags.Charmed);
                if (victim.Number == State.ActivePlayer)
                    State.ActivePlayer = None;
                ShowParty();
                ShowActor(target);
                PrintText("possessed");
                SoundPossession();
                if (actor.Number == Ultima5Foe.Daemon)
                    RemoveActor(index);
                return true;
            }
        }
        if (foe.Is(Ultima5FoeTraits.Fades) && Random.Next(0xFF) < seldom)
        {
            Put((byte)'\n');
            ShowActor(index);
            if (thing.Shown == 0)
            {
                PrintText("reappears");
                actor.Clear(Ultima5ActorFlags.Unseen);
                thing.Shown = thing.Tile;
            }
            else
            {
                PrintText("disappears");
                actor.Set(Ultima5ActorFlags.Unseen);
                thing.Shown = 0;
            }
            return true;
        }
        if (!foe.Is(Ultima5FoeTraits.GatesDaemon) || Random.Next(0xFF) >= seldom || !PickCell() || !CanStandInFight(State.StepY, State.StepX, daemonTile))
            return false;
        var daemon = PlaceFoe(Ultima5Foe.Daemon, State.StepX, State.StepY);
        if (daemon == -1)
            return false;
        Put((byte)'\n');
        ShowActor(index);
        PrintText("gates-daemon");
        Sweep(15, 1000, 5000, 1, 0xAC8);
        AppearActor(daemon, daemonTile);
        return true;
    }

    /// <summary>One that <see cref="PlaceFoe"/> has just set down comes out of nothing, bit by bit. The cell is in StepX and StepY.</summary>
    internal void AppearActor(int index, byte tile)
    {
        var thing = State.Object(Actor(index).Thing);
        thing.Tile = thing.Shown = NothingTile;
        DissolveTile(State.StepY, State.StepX, ObjectTiles | tile);
        thing.Tile = thing.Shown = tile;
    }

    /// <summary>How badly a foe is hurt, and whether it flees now: below a quarter of its hit points always, below a half seldom (routine bcec).</summary>
    /// <returns>1 critically, 2 heavily, 3 lightly, 4 barely.</returns>
    internal int JudgeWounds(int index)
    {
        const int critical = 1, heavy = 2, light = 3, scratch = 4, highest = 0x100, courage = 0xFC;
        var actor = Actor(index);
        if (actor.IsMember)
            return 0;
        var quarter = rules.Foe(actor.Number).HitPoints >> 2;
        var (severity, flees) = actor.HitPoints < quarter ? (critical, true) :
            actor.HitPoints < quarter * 2 ? (heavy, Random.Next(highest) >= courage) :
            (actor.HitPoints < quarter * 3 ? light : scratch, false);
        if (flees)
            actor.Set(Ultima5ActorFlags.Flees);
        else
            actor.Clear(Ultima5ActorFlags.Flees);
        return severity;
    }

    /// <summary>A corpser gives back one it has dragged under, sooner if it is dexterous (routine bef6).</summary>
    private void Regurgitate(int index)
    {
        var actor = Actor(index);
        if (Roll30() >= actor.Dexterity)
            return;
        ShowActor(index);
        PrintText("regurgitated");
        Noise(600, 7000, 1);
        actor.Clear(Ultima5ActorFlags.Swallowed);
        State.Object(actor.Thing).Shown = State.Object(actor.Thing).Tile;
    }

    /// <summary>
    /// Whether a creature with a tile can stand in a cell of the field (routine a290). Chests, bodies and most fields of energy do not bar it. All that lies outside
    /// is free.
    /// </summary>
    internal bool CanStandInFight(int row, int column, byte mover)
    {
        if (!IsOnField(row, column))
            return true;
        var cell = State.Cell(row, column);
        if (!CanEnter(cell, mover) || cell == None)
            return false;
        for (var index = 0; index < Ultima5Object.Count; index++)
        {
            var thing = State.Object(index);
            var actor = Actor(index);
            if (thing.X == column && thing.Y == row)
            {
                if (thing.Tile == EnergyFieldTile)
                    return false;
                if ((thing.Tile & 0xFC) != PoisonFieldTile && thing.Tile is not (DeadMemberTile or DeadFoeTile or 0) && thing.Shown != 0)
                    return false;
            }
            else if (actor.X == column && actor.Y == row && !actor.IsFree && !actor.Is(Ultima5ActorFlags.Gone | Ultima5ActorFlags.Swallowed))
                return false;
        }
        return true;
    }

    /// <summary>Tiles of the fields that spells make.</summary>
    private const byte PoisonFieldTile = 0xE8, SleepFieldTile = 0xE9, FireFieldTile = 0xEA, EnergyFieldTile = 0xEB;

    /// <summary>Whether one cannot step into a cell (routine e058). Only those who flee leave the field.</summary>
    private bool IsBarred(int index, int row, int column) => IsOnField(row, column) ?
        !CanStandInFight(row, column, State.Object(Actor(index).Thing).Tile) : !Actor(index).Is(Ultima5ActorFlags.Flees);

    /// <summary>Whether all four neighbouring cells are barred (routine e0c8).</summary>
    internal bool IsHeldInFight(int index)
    {
        int x = Actor(index).X, y = Actor(index).Y;
        return IsBarred(index, y + 1, x) && IsBarred(index, y, x + 1) && IsBarred(index, y, x - 1) && IsBarred(index, y - 1, x);
    }

    /// <summary>A random cell in StepX and StepY, which is on the field about half the time (routine b49e).</summary>
    /// <returns>Whether it is.</returns>
    internal bool PickCell()
    {
        State.StepX = (short)Random.Next(15);
        State.StepY = (short)Random.Next(15);
        return IsOnField(State.StepY, State.StepX);
    }

    /// <summary>
    /// A room's hidden plate changes up to two cells, once (routine b3aa). The plates are to the right of the room's cells: eight each of places, new
    /// tiles, and the cells that change.
    /// </summary>
    internal bool PressPlate(int row, int column)
    {
        const int plates = 8, columns = 11, rows = 19, tiles = 11, plateRow = 8;
        if ((FightKind & (RoomFight | DungeonFight)) == 0)
            return false;
        var isPressed = false;
        for (var plate = 0; plate < plates; plate++)
        {
            ref var x = ref Room(plateRow, columns + plate);
            ref var y = ref Room(plateRow, rows + plate);
            if (x != column || y != row)
                continue;
            x = y = None;
            for (var changed = plateRow + 1; changed <= plateRow + 2; changed++)
                if (Room(changed, columns + plate) < ViewSide && Room(changed, rows + plate) < ViewSide)
                    Room(Room(changed, rows + plate), Room(changed, columns + plate)) = Room(0, tiles + plate);
            isPressed = true;
        }
        if (isPressed)
            Redraw();
        return isPressed;

        ref byte Room(int r, int c) => ref State.Field[r * ViewStride + c];
    }
}
