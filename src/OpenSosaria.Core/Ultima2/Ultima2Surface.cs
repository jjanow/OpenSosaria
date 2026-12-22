namespace OpenSosaria.Core;

public enum Ultima2SurfaceCommand { North, South, East, West, Pass, PassLetter, Enter, Transact, Unlock, Board, Xit, Attack, Ready, Wear, Get, Offer, Steal, Fire, LaunchLand, Hyperspace, Climb, Descend, Ignite, Magic, Cast, Jump, Negate, Quit, View, Yell, Ztatus }
public enum Ultima2SurfaceResult
{
    Moved, Blocked, Passed, Asleep, Travelled, Died, Entered, Left, ReadSign,
    AwaitingDirection, Dialogue, NoResponse, AwaitingMerchantInput, MerchantResolved, Unlocked, NoDoor, NoKeys,
    Boarded, Dismounted, AwaitingEquipmentInput, EquipmentReady, EquipmentNotOwned, InsufficientAttribute,
    AttackMissed, AttackHit, ActorKilled, ArmParalysed, MinaxRelocated, Victorious,
    NothingToGet, EmptyPile, GotWeapon, GotArmour, AwaitingOfferInput, OfferNoTarget, OfferInsufficientGold,
    OfferAccepted, OfferRewarded, OfferRingNotEarned, StealFailed, StoleFood, StoleArmour, StoleWeapon,
    Launched, Flying, Landed, LandingBlocked, AwaitingCoordinates, Warped, LandingApproach,
    Turned, ChangedFloor, TorchLit, NoTorch, TrapEscaped, GotGold, GotTriLithium, SpellReady, SpellCast, SpellFailed,
    Jumped, Negated, AwaitingSharedInput, AwaitingSave, Saved, StoleHorse
}
public enum Ultima2EarthArea { Surface, Village, Town, Castle, Tower, Dungeon }
/// <summary>The effect routines of the Sierra DOS edition.</summary>
public enum Ultima2SoundCue
{
    Attack, Impact, MonsterApproach, Damage, Trap, Cast, SpellRefused,
    /// <summary>The beep after a refused command.</summary>
    Refused,
    /// <summary>Two clicks for a step on foot or a taxiing plane.</summary>
    Footsteps,
    /// <summary>Three clicks for a ridden step.</summary>
    Hoofbeats,
    /// <summary>One gated sweep: leaving through a time door, arriving, and Minax's escape.</summary>
    Transition
}
/// <summary>What happened in a turn, for editions that show or sound it in their own way. The sounds of the Sierra DOS
/// edition are the <see cref="Ultima2SoundCue"/> values. Reporting one changes no rule.</summary>
public enum Ultima2TurnEvent
{
    CommandRefused, PlayerAttacks, CannonFires, TargetHit, ActorAttacks, PlayerHit, HostileMagic, Blessing,
    MinaxAttacks, MinaxFlees, Swamp, ForceField, ForceFieldAverted, TimeDoor,
    /// <summary>The DOS edition ends the command's line and everybody else takes a turn.</summary>
    WorldTurn,
    /// <summary>The DOS edition draws the view: after everybody has moved, and on arrival through a time door.</summary>
    Redraw
}
public readonly record struct Ultima2SurfaceStatus(int LegParalysis, int ArmParalysis, int Sleep);

internal sealed record Ultima2SurfaceActor(byte X, byte Y, byte HitPoints, byte Tile, byte Ground,
    byte Selector, byte DeltaX, byte DeltaY, string? Dialogue = null);

internal sealed record Ultima2SurfaceMap(byte[] Cells, Ultima2SurfaceActor[] Actors)
{
    public const int Width = 64;
    public byte Cell(int x, int y) => Cells[y * Width + x];
    public void SetCell(int x, int y, byte tile) => Cells[y * Width + x] = tile;
}

internal sealed partial class Ultima2Surface(
    int world, int x, int y, int hitPoints, int food, int armour, int[] items,
    byte spawnCounter, int doorIndex, byte doorClock, byte doorGround,
    Func<int, Ultima2EarthArea, Ultima2SurfaceMap> loadMap, (int X, int Y)[][] timeDoors,
    Func<byte> random, Ultima2TradeState? trade = null, Func<Ultima2MerchantMessage, int, string?>? merchantText = null,
    int planet = Ultima2Surface.Earth, byte ringQuestFlag = 0, string playerName = "",
    Func<Ultima2SettlementMessage, string?>? settlementText = null, int keys = 0,
    Ultima2CombatState combat = default, Func<Ultima2CombatMessage, int, string?>? combatText = null,
    byte packedStamina = 0, byte packedWisdom = 0, Func<Ultima2ExchangeMessage, string?>? exchangeText = null,
    Func<Ultima2StealMessage, string?>? stealText = null,
    Func<Ultima2EndingMessage, string?>? endingText = null, Func<byte[]>? loadEndingMap = null, byte race = 0,
    Func<Ultima2VehicleMessage, string?>? vehicleText = null,
    Func<int, int, Ultima2EarthArea, Ultima2SurfaceMap>? loadPlanetMap = null,
    Ultima2SpaceRules? spaceRules = null, bool parkedRocket = false, int rocketX = 0, int rocketY = 0,
    Func<int, int, Ultima2EarthArea, Ultima2InteriorMap>? loadInterior = null, int readySpell = 0,
    Func<Ultima2InteriorMessage, string?>? interiorText = null, Func<int, string?>? spellName = null,
    ushort? packedHealth = null, Func<Ultima2SharedMessage, string?>? sharedText = null,
    Action<Ultima2Surface, bool>? writePlayerDisk = null, Action<Ultima2SoundCue>? sound = null,
    Action<Ultima2TurnEvent>? report = null, Action<Ultima2SoundCue>? dosSound = null,
    Func<Ultima2EventMessage, string?>? eventText = null)
{
    internal const int Earth = 0;
    internal const int PlanetX = 9;
    private const int PassFoodCost = 10;
    private const int MoveFoodCost = 19;
    private const int MountedMoveFoodCost = 38;
    private const int SwampDamage = 5;
    private const int FieldDamage = 1000;
    private const int Ring = 0;
    private const int FirstBlockedDisplayCode = 22;
    private const int FirstWalkableUpperDisplayCode = 34;
    private const byte DoorTile = 0xC0;
    private const byte DoorDisplayCode = DoorTile >> 1;
    private const byte DoorInterval = 8;
    private const byte HorseTile = 0x44;
    private readonly Dictionary<(int Planet, int World), Ultima2SurfaceMap> maps = new()
    {
        [(planet, world)] = PrepareSurfaceMap(loadMap(world, Ultima2EarthArea.Surface), parkedRocket, rocketX, rocketY)
    };
    private int legParalysis;
    private int armParalysis;
    private int incomingAttacks;
    private int incomingHits;
    private int sleep;
    private bool alternateMovementPhase;
    private Ultima2SurfaceCommand? directionCommand;

    public int World { get; private set; } = world;
    public int Planet { get; private set; } = planet;
    public byte RingQuestFlag { get; private set; } = ringQuestFlag;
    public int Keys { get; private set; } = keys;
    public Ultima2EarthArea Area { get; private set; }
    public int X { get; private set; } = x;
    public int Y { get; private set; } = y;
    internal ushort PackedHealth { get; private set; } = packedHealth ?? PackHealth(hitPoints);
    public int HitPoints => PackedAmount(PackedHealth >> 8) * 100 + PackedAmount(PackedHealth & 255);
    public int Food { get; private set; } = food;
    public bool IsDead { get; private set; }
    public bool IsMounted => Vehicle != Ultima2Vehicle.OnFoot;
    public bool CanSave => !IsDead && !IsVictorious && !IsMounted && Planet == Earth && Area == Ultima2EarthArea.Surface &&
        directionCommand is null && EquipmentPrompt is null && OfferPrompt is null &&
        SharedPrompt is null or Ultima2SharedPrompt.Save;
    public Ultima2SurfaceCommand? LastCommand { get; private set; }
    public string? LastDialogue { get; private set; }
    public byte SpawnCounter { get; private set; } = spawnCounter;
    public int DoorIndex { get; private set; } = doorIndex;
    public byte DoorClock { get; private set; } = doorClock;
    public byte DoorGround { get; private set; } = doorGround;
    public IReadOnlyList<int> Items => items;
    public Ultima2SurfaceMap Map => settlement ?? maps[(Planet, World)];
    public Ultima2SurfaceStatus Status => new(legParalysis, armParalysis, sleep);
    public bool WaitingForDirection => directionCommand is not null;

    public Ultima2SurfaceResult Step(Ultima2SurfaceCommand command, ushort emptyDirectionPolls = 0)
    {
        if (IsDead)
            throw new InvalidOperationException("The player has died.");
        if (IsVictorious)
            throw new InvalidOperationException("The player has won.");
        if (flight is not null)
            return AdvanceSpace(command);
        if (IsFlying)
            return AdvanceFlight(command);
        if (MerchantPrompt is not null)
            return Ultima2SurfaceResult.AwaitingMerchantInput;
        if (EquipmentPrompt is not null)
            return Ultima2SurfaceResult.AwaitingEquipmentInput;
        if (OfferPrompt is not null)
            return Ultima2SurfaceResult.AwaitingOfferInput;
        if (SharedPrompt is not null)
            return SharedPrompt == Ultima2SharedPrompt.Save
                ? Ultima2SurfaceResult.AwaitingSave : Ultima2SurfaceResult.AwaitingSharedInput;
        if (InteriorMap is not null)
            return StepInterior(command);

        var (dx, dy) = command switch
        {
            Ultima2SurfaceCommand.North => (0, -1),
            Ultima2SurfaceCommand.South => (0, 1),
            Ultima2SurfaceCommand.East => (1, 0),
            Ultima2SurfaceCommand.West => (-1, 0),
            Ultima2SurfaceCommand.Pass or Ultima2SurfaceCommand.PassLetter or
                Ultima2SurfaceCommand.Enter or Ultima2SurfaceCommand.Transact or Ultima2SurfaceCommand.Unlock or
                Ultima2SurfaceCommand.Board or Ultima2SurfaceCommand.Xit or Ultima2SurfaceCommand.Attack or
                Ultima2SurfaceCommand.Ready or Ultima2SurfaceCommand.Wear or Ultima2SurfaceCommand.Get or
                Ultima2SurfaceCommand.Offer or Ultima2SurfaceCommand.Steal or Ultima2SurfaceCommand.Fire or
                Ultima2SurfaceCommand.LaunchLand or Ultima2SurfaceCommand.Hyperspace or
                Ultima2SurfaceCommand.Climb or Ultima2SurfaceCommand.Descend or Ultima2SurfaceCommand.Ignite or
                Ultima2SurfaceCommand.Magic or Ultima2SurfaceCommand.Cast or Ultima2SurfaceCommand.Jump or
                Ultima2SurfaceCommand.Negate or Ultima2SurfaceCommand.Quit or Ultima2SurfaceCommand.View or
                Ultima2SurfaceCommand.Yell or Ultima2SurfaceCommand.Ztatus => (0, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        if (directionCommand is not null && dx == 0 && dy == 0)
            return Ultima2SurfaceResult.AwaitingDirection;

        LastDialogue = null;
        LastMerchantOutcome = null;
        var centerTile = Map.Cell(X, Y);
        var result = Ultima2SurfaceResult.Asleep;
        if (directionCommand is { } pending)
        {
            directionCommand = null;
            result = pending switch
            {
                Ultima2SurfaceCommand.Attack => ResolveAttack(dx, dy),
                Ultima2SurfaceCommand.Fire => ResolveAttack(dx, dy, firing: true),
                Ultima2SurfaceCommand.Unlock => ResolveUnlock(dx, centerTile),
                Ultima2SurfaceCommand.Offer => ResolveOffer(dx, dy),
                Ultima2SurfaceCommand.Steal => ResolveSteal(dx, dy, emptyDirectionPolls),
                _ => ResolveTransact(dx, dy)
            };
            if (result is Ultima2SurfaceResult.AwaitingMerchantInput or Ultima2SurfaceResult.AwaitingOfferInput)
                return result;
        }
        else if (sleep == 0)
        {
            if (dx == 0 && dy == 0)
                alternateMovementPhase = false;
            if (command == Ultima2SurfaceCommand.Attack && armParalysis == 0 ||
                command == Ultima2SurfaceCommand.Fire && Vehicle == Ultima2Vehicle.Frigate ||
                command is Ultima2SurfaceCommand.Unlock or Ultima2SurfaceCommand.Offer or Ultima2SurfaceCommand.Steal or
                    Ultima2SurfaceCommand.Transact)
            {
                LastCommand = command;
                directionCommand = command;
                if (command == Ultima2SurfaceCommand.Attack)
                    LastDialogue = combatText?.Invoke(Ultima2CombatMessage.AttackPrompt, 0);
                if (command == Ultima2SurfaceCommand.Fire)
                    LastDialogue = VehicleMessage(Ultima2VehicleMessage.FirePrompt);
                if (command == Ultima2SurfaceCommand.Offer)
                    LastDialogue = exchangeText?.Invoke(Ultima2ExchangeMessage.Direction);
                if (command == Ultima2SurfaceCommand.Steal)
                    LastDialogue = stealText?.Invoke(Ultima2StealMessage.Direction);
                if (command == Ultima2SurfaceCommand.Transact)
                    LastDialogue = settlementText?.Invoke(Ultima2SettlementMessage.TransactPrompt);
                return Ultima2SurfaceResult.AwaitingDirection;
            }
            if (command is Ultima2SurfaceCommand.Ready or Ultima2SurfaceCommand.Wear or Ultima2SurfaceCommand.Magic)
            {
                LastCommand = command;
                return BeginEquipment(command);
            }

            LastCommand = command;
            result = command switch
            {
                Ultima2SurfaceCommand.Enter => Enter(centerTile),
                Ultima2SurfaceCommand.Pass or Ultima2SurfaceCommand.PassLetter => Pass(),
                Ultima2SurfaceCommand.Board => Board(centerTile),
                Ultima2SurfaceCommand.Xit => Dismount(centerTile),
                Ultima2SurfaceCommand.Fire => RefuseVehicleCommand(Ultima2VehicleMessage.FireWhat),
                Ultima2SurfaceCommand.LaunchLand => Vehicle == Ultima2Vehicle.Rocket ? LaunchRocket() : LaunchPlane(),
                Ultima2SurfaceCommand.Hyperspace => RefuseSpaceCommand(Ultima2SpaceMessage.HyperWhat),
                Ultima2SurfaceCommand.Attack => ParalysedAttack(),
                Ultima2SurfaceCommand.Get => Get(centerTile),
                Ultima2SurfaceCommand.Cast => CastSpell(),
                Ultima2SurfaceCommand.Climb => RefuseLadder(up: true),
                Ultima2SurfaceCommand.Descend => RefuseLadder(up: false),
                Ultima2SurfaceCommand.Ignite => InteriorReply(Ultima2SurfaceResult.Blocked, Ultima2InteriorMessage.Ignite),
                Ultima2SurfaceCommand.Jump or Ultima2SurfaceCommand.Negate or Ultima2SurfaceCommand.Quit or
                Ultima2SurfaceCommand.View or Ultima2SurfaceCommand.Yell or Ultima2SurfaceCommand.Ztatus =>
                    SharedCommand(command),
                _ => Move(dx, dy)
            };
            if (result == Ultima2SurfaceResult.Moved)
                alternateMovementPhase = !alternateMovementPhase;
        }

        ReportRefusal(result);
        if (!IsDead && !IsVictorious && !IsFlying && flight is null && SharedPrompt is null)
            UpdateWorld(result == Ultima2SurfaceResult.Travelled ? DoorGround : centerTile);
        return IsDead ? Ultima2SurfaceResult.Died : result;
    }

    public Ultima2SurfaceResult ExpireDirection()
    {
        if (directionCommand is null)
            throw new InvalidOperationException("No command is waiting for a direction.");

        directionCommand = null;
        LastDialogue = combatText?.Invoke(Ultima2CombatMessage.DirectionExpired, 0);
        report?.Invoke(Ultima2TurnEvent.CommandRefused);
        DosSound(Ultima2SoundCue.Refused);
        UpdateWorld(Map.Cell(X, Y));
        return IsDead ? Ultima2SurfaceResult.Died : Ultima2SurfaceResult.Passed;
    }

    // Refusals are reported before the rest of the world takes its turn.
    private void ReportRefusal(Ultima2SurfaceResult result)
    {
        if (BeepsInDos(result))
            DosSound(Ultima2SoundCue.Refused);
        // A rocket that cannot launch answers with its voice alone.
        if (LastCommand == Ultima2SurfaceCommand.LaunchLand && Vehicle == Ultima2Vehicle.Rocket)
            return;
        if (result is Ultima2SurfaceResult.Blocked or Ultima2SurfaceResult.NoDoor or Ultima2SurfaceResult.NoKeys or
            Ultima2SurfaceResult.NothingToGet or Ultima2SurfaceResult.OfferNoTarget or Ultima2SurfaceResult.Jumped or
            Ultima2SurfaceResult.OfferInsufficientGold or Ultima2SurfaceResult.EquipmentNotOwned)
            report?.Invoke(Ultima2TurnEvent.CommandRefused);
    }

    // The DOS edition beeps after some refusals only (docs/re/ultima2/dos-presentation.md).
    private bool BeepsInDos(Ultima2SurfaceResult result) => result switch
    {
        Ultima2SurfaceResult.ArmParalysed or Ultima2SurfaceResult.NoDoor or Ultima2SurfaceResult.NoKeys or
            Ultima2SurfaceResult.OfferInsufficientGold => true,
        Ultima2SurfaceResult.EquipmentNotOwned => LastCommand == Ultima2SurfaceCommand.Ready,
        Ultima2SurfaceResult.Blocked => LastCommand switch
        {
            Ultima2SurfaceCommand.North or Ultima2SurfaceCommand.South or Ultima2SurfaceCommand.East or
                Ultima2SurfaceCommand.West or Ultima2SurfaceCommand.Board or Ultima2SurfaceCommand.Xit or
                Ultima2SurfaceCommand.Fire or Ultima2SurfaceCommand.Descend or Ultima2SurfaceCommand.Quit => true,
            Ultima2SurfaceCommand.Enter => Area == Ultima2EarthArea.Surface && IsMounted,
            Ultima2SurfaceCommand.LaunchLand => Vehicle == Ultima2Vehicle.Plane,
            Ultima2SurfaceCommand.Ignite => InteriorMap is not null,
            _ => false
        },
        _ => false
    };

    private Ultima2SurfaceResult Pass()
    {
        Eat(PassFoodCost);
        return Ultima2SurfaceResult.Passed;
    }

    private Ultima2SurfaceResult Move(int dx, int dy)
    {
        var nextX = X + dx;
        var nextY = Y + dy;
        if (Area != Ultima2EarthArea.Surface && (Wrap(nextX) != nextX || Wrap(nextY) != nextY))
            return LeaveSettlement();
        (nextX, nextY) = (Wrap(nextX), Wrap(nextY));
        var terrain = DisplayCode(Map.Cell(nextX, nextY));
        if (terrain == (SwampTile >> 1))
        {
            report?.Invoke(Ultima2TurnEvent.Swamp);
            Damage(SwampDamage);
        }
        if (terrain == (FieldTile >> 1))
        {
            LastDialogue += eventText?.Invoke(items[Ring] == 0
                ? Ultima2EventMessage.FieldDamage : Ultima2EventMessage.FieldAverted);
            report?.Invoke(items[Ring] == 0 ? Ultima2TurnEvent.ForceField : Ultima2TurnEvent.ForceFieldAverted);
            DosSound(Ultima2SoundCue.Damage, items[Ring] == 0 ? Ultima2EffectPicture.HitMark : Ultima2EffectPicture.Plain);
            if (items[Ring] == 0)
                Damage(FieldDamage);
        }

        if (IsDead)
        {
            SetAttemptPosition();
            return Ultima2SurfaceResult.Died;
        }

        if (legParalysis != 0)
        {
            LastDialogue += eventText?.Invoke(Ultima2EventMessage.LegsParalysed);
            return Ultima2SurfaceResult.Blocked;
        }

        if (Vehicle == Ultima2Vehicle.Rocket)
            return Ultima2SurfaceResult.Blocked;

        if (Vehicle == Ultima2Vehicle.Frigate)
        {
            if (terrain != (WaterTile >> 1))
                return Ultima2SurfaceResult.Blocked;
            (X, Y) = (nextX, nextY);
            return Ultima2SurfaceResult.Moved;
        }

        // The original sounds the steps before it checks what is ahead.
        DosSound(Vehicle == Ultima2Vehicle.Horse ? Ultima2SoundCue.Hoofbeats : Ultima2SoundCue.Footsteps);
        var foodCost = IsMounted ? MountedMoveFoodCost : MoveFoodCost;
        if (Planet == Earth && Area == Ultima2EarthArea.Surface && terrain == DoorDisplayCode &&
            !IsDepleted(Food, foodCost))
        {
            Food -= foodCost;
            Travel(nextX, nextY);
            return Ultima2SurfaceResult.Travelled;
        }

        Eat(foodCost);
        if (IsDead)
        {
            SetAttemptPosition();
            return Ultima2SurfaceResult.Died;
        }

        if (Vehicle == Ultima2Vehicle.Plane && terrain == (ForestTile >> 1) ||
            terrain is (WaterTile >> 1) or (MountainTile >> 1) ||
            terrain >= FirstBlockedDisplayCode &&
            terrain is not (>= FirstWalkableUpperDisplayCode and <= (FieldTile >> 1) or (PitTile >> 1)))
            return Ultima2SurfaceResult.Blocked;

        (X, Y) = (nextX, nextY);
        return Ultima2SurfaceResult.Moved;

        void SetAttemptPosition() => (X, Y) = (unchecked((byte)(X + dx)), unchecked((byte)(Y + dy)));
    }

    private void Travel(int doorX, int doorY)
    {
        var destination = DoorIndex;
        if (destination >= World)
            destination++;
        if (!maps.ContainsKey((Planet, destination)))
            maps.Add((Planet, destination), LoadArea(Planet, destination, Ultima2EarthArea.Surface));

        Map.SetCell(doorX, doorY, DoorGround);
        (X, Y) = (doorX, doorY);
        report?.Invoke(Ultima2TurnEvent.TimeDoor);
        DosSound(Ultima2SoundCue.Transition);
        WriteEarthPlayerDisk(includeMap: true);
        World = destination;
        (X, Y) = timeDoors[destination][DoorIndex];
        report?.Invoke(Ultima2TurnEvent.Redraw);
        DosSound(Ultima2SoundCue.Transition);
    }

    private void WriteEarthPlayerDisk(bool includeMap)
    {
        if (Planet == Earth)
            writePlayerDisk?.Invoke(this, includeMap);
    }

    private void UpdateWorld(byte centerTile)
    {
        report?.Invoke(Ultima2TurnEvent.WorldTurn);
        if (InteriorMap is not null)
        {
            UpdateInterior();
            return;
        }
        var forest = DisplayCode(centerTile) == (ForestTile >> 1);
        var onSurface = Area == Ultima2EarthArea.Surface;
        (incomingAttacks, incomingHits) = (0, 0);
        var damage = onSurface ? UpdateActors(forest) : UpdateSettlementActors(forest);
        if (IsDead)
            return;
        if (onSurface)
            SpawnActor();
        SoundIncomingAttacks();
        if (damage != 0)
        {
            var packed = (random() & damage & 0x77) + 1;
            Damage((packed >> 4) * 10 + (packed & 15));
            if (!onSurface && !IsDead)
                Damage((int)Area * 100);
            if (IsDead)
                return;
        }
        if (onSurface && Planet == Earth)
            UpdateTimeDoor();
        if (legParalysis > 0)
            legParalysis--;
        if (armParalysis > 0)
            armParalysis--;
        if (sleep > 0)
            sleep--;
        if (NegateTurns > 0)
            NegateTurns--;
    }

    private void UpdateTimeDoor()
    {
        DoorClock = unchecked((byte)(DoorClock - 1));
        if (DoorClock != 0)
            return;

        var doors = timeDoors[World];
        var (oldX, oldY) = doors[DoorIndex];
        if (Map.Cell(oldX, oldY) == DoorTile)
            Map.SetCell(oldX, oldY, DoorGround);

        DoorClock = DoorInterval;
        DoorIndex = (DoorIndex + 1) % doors.Length;
        var (nextX, nextY) = doors[DoorIndex];
        var ground = Map.Cell(nextX, nextY);
        if (ground >= FirstLocationTile || (nextX, nextY) == (X, Y))
            return;
        DoorGround = ground;
        Map.SetCell(nextX, nextY, DoorTile);
    }

    private static bool IsDepleted(int value, int amount) => value <= amount;
    private void Eat(int amount)
    {
        if (IsDepleted(Food, amount))
            Die();
        else
            Food -= amount;
    }

    private void Damage(int amount)
    {
        var packed = PackHealth(amount);
        DamagePacked(packed >> 8, packed & 255);
    }

    private void DamagePacked(int high, int low)
    {
        var (lowResult, borrow) = SubtractHealthByte(PackedHealth & 255, low, false);
        var (highResult, depleted) = SubtractHealthByte(PackedHealth >> 8, high, borrow);
        PackedHealth = (ushort)(highResult << 8 | lowResult);
        if (depleted || PackedHealth == 0)
            Die();
    }

    // Interior attack damage can contain a non-decimal low digit. Keep the resulting
    // packed health bytes, including their decimal borrow adjustments, until the next hit.
    private static (byte Result, bool Borrow) SubtractHealthByte(int value, int amount, bool borrow)
    {
        var carry = borrow ? 1 : 0;
        var difference = value - amount - carry;
        var result = difference & 255;
        var highBorrow = difference < 0 || result > 0x99;
        if ((result & 15) > 9 || (value & 15) < (amount & 15) + carry)
            result -= 6;
        if (highBorrow)
            result -= 0x60;
        return (unchecked((byte)result), highBorrow);
    }

    private static ushort PackHealth(int amount) => (ushort)(PackDecimalByte(amount / 100) << 8 | PackDecimalByte(amount % 100));
    private static int PackDecimalByte(int amount) => (amount / 10 % 10 << 4) | (amount % 10);
    private static int PackedAmount(int value) => (value >> 4) * 10 + (value & 15);

    private void Die()
    {
        IsDead = true;
        PackedHealth = 0;
        Food = Experience = 0;
        Trade.Gold = 0;
    }

    private static int Wrap(int coordinate) => coordinate & (Ultima2SurfaceMap.Width - 1);
    private static int DisplayCode(byte tile) => (tile >> 1) & 0x7E;

    private Ultima2SurfaceMap LoadArea(int destinationPlanet, int destinationWorld, Ultima2EarthArea area) =>
        loadPlanetMap is null ? loadMap(destinationWorld, area) : loadPlanetMap(destinationPlanet, destinationWorld, area);
}
