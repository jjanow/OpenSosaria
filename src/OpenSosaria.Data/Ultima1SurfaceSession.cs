using OpenSosaria.Core;
using static OpenSosaria.Data.Ultima1OutdoorLocations;

namespace OpenSosaria.Data;

public enum Ultima1AttackOutcome
{
    UnavailableWeapon,
    InvalidDirection,
    NoTarget,
    Missed,
    Hit,
    Killed,
    UnavailableVehicle
}

public readonly record struct Ultima1AttackResult(Ultima1AttackOutcome Outcome, ushort Frame = 0, int Damage = 0);

public enum Ultima1CastOutcome
{
    Exhausted,
    DungeonOnly,
    InvalidDirection,
    Failed,
    Projectile,
    RestoredHitPoints,
    RestoredFood,
    RemovedMonster,
    NoEffect
}

public sealed record Ultima1CastPrompt(string SpellName, string Text);

public sealed record Ultima1CastResult(Ultima1CastOutcome Outcome, string SpellName, string Text,
    Ultima1AttackResult? Projectile = null, ushort RemovedObjectFrame = 0);

public readonly record struct Ultima1HostileAttack(Ultima1DosSurfaceObject Attacker, bool ReachedPlayer)
{
    public int Damage { get; init; }
}

public sealed record Ultima1Resurrection(string? DeathNotice, string? ResurrectionNotice, bool SiteUnavailable);

public enum Ultima1BoardOutcome
{
    AlreadyMounted,
    NoTransport,
    Boarded,
    MissingGems,
    SpaceTransferRequired,
    TimeTravelTransferRequired
}

public enum Ultima1ExitTransportOutcome
{
    OnFoot,
    CannotExitHere,
    Exited
}

/// <summary>Commands that respond immediately and spend a turn on the surface.</summary>
public enum Ultima1OutdoorCommand
{
    Drop,
    Get,
    HyperJump,
    Klimb,
    Noise,
    Open,
    Steal,
    Transact,
    Unlock,
    ViewChange,
    Escape,
    Unrecognized
}

public readonly record struct Ultima1OutdoorResponse(string Text, bool PlayRejectionSound);

/// <summary>Headless surface and settlement turns over the imported DOS maps.</summary>
public sealed partial class Ultima1SurfaceSession
{
    private const int ViewportWidth = 19;
    private const int ViewportHeight = 9;
    private const int IdlePollLimit = 1500;
    private const int DeathNoticeTicks = 80;
    private const int RestoredAmount = 99;
    private const int FoodRestorationStart = DeathNoticeTicks + RestoredAmount;
    private const int ResurrectionEnd = FoodRestorationStart + RestoredAmount;
    private const int PrayerSpell = 0;
    private const int MagicMissileSpell = 3;
    private const int KillSpell = 10;

    private OverworldSession<byte, SurfaceTravel> session;
    private OverworldAreaSession<byte, SurfaceTravel> areas;
    private Ultima1Settlement? settlement;
    private readonly Action<Ultima1DosSave> writeSlot;
    private readonly Ultima1SurfaceObjects objects;
    private readonly Ultima1SurfaceRules rules;
    private readonly Ultima1SurfaceRandom random;
    private readonly TimeProvider clock;
    private readonly Func<int, byte[]>? readSettlement;
    private readonly List<Ultima1HostileAttack> hostileAttacks = [];
    private int hostileCount;
    private int idlePolls;
    private int? resurrectionTicks;
    private Queue<Ultima1ZtatsPage>? ztatsPages;

    internal Ultima1SurfaceSession(OverworldMap<byte> map, Ultima1DosSave character, Action<Ultima1DosSave> writeSlot,
        Ultima1SurfaceRules rules, DateTimeOffset localTime, Func<int, byte[]>? readSettlement = null, TimeProvider? clock = null)
    {
        if (character.TransportIndex >= rules.FoodIntervals.Length ||
            character.TransportIndex >= rules.PursuitThresholds.Length)
            throw new InvalidDataException("The surface transport index has no outdoor rules.");

        Character = character;
        this.writeSlot = writeSlot;
        this.rules = rules;
        this.clock = clock ?? TimeProvider.System;
        this.readSettlement = readSettlement;
        objects = character.LoadSurfaceObjects();
        for (var i = 0; i < objects.Count; i++)
        {
            if ((short)objects[i].Frame >= 19)
                hostileCount++;
            if ((short)objects[i].Frame <= 17)
                transportShopCount++;
        }

        random = new(unchecked((ushort)(character.Seed + Ultima1DosSave.ClockSeed(localTime) % 999)));
        Coin = character.Coin;
        Experience = character.Experience;
        LastHostileAttacks = hostileAttacks.AsReadOnly();
        session = CreateTravelSession(map, new((character.SurfaceX, character.SurfaceY), character.SurfaceTurns,
            new(character.Food, 1, character.TransportIndex)));
        areas = new(session, ReturnFromSettlement);
        CheckForDeath(character.Food);
    }

    public Ultima1DosSave Character { get; private set; }
    public OverworldMap<byte> Map => session.Map;
    public (int X, int Y) Position => session.State.Position;
    public uint Turns => unchecked((uint)areas.ActiveArea.State.Turns);
    public ushort Food => resurrectionTicks is int ticks
        ? RestoredAt(ticks, FoodRestorationStart)
        : areas.ActiveArea.State.Player.Food;
    public ushort TransportIndex => session.State.Player.TransportIndex;
    public ushort Coin { get; private set; }
    public ushort Experience { get; private set; }
    public bool IsAlive => resurrectionTicks is null;
    public Ultima1Resurrection? Resurrection => resurrectionTicks is int ticks
        ? new(rules.Text is { } text ? Character.Name + text.Read(0x39fa) : null,
            ticks >= DeathNoticeTicks ? rules.Text?.Read(0x3a0a) : null, ticks == ResurrectionEnd)
        : null;
    public IReadOnlyList<Ultima1HostileAttack> LastHostileAttacks { get; }
    public bool HasQuit { get; private set; }
    public Exception? SaveError { get; private set; }
    public Ultima1AreaEntry? AreaEntry { get; private set; }
    public Ultima1SettlementState? CurrentSettlement => settlement?.Capture(areas.ActiveArea.State.Position);
    public IReadOnlyList<string> LastSettlementMessages => settlement?.Messages.ToArray() ?? [];
    public IReadOnlyList<Ultima1SettlementActor> LastGuardAttacks => settlement?.GuardAttacks.ToArray() ?? [];
    public Ultima1SettlementRescue? LastSettlementRescue { get; private set; }
    public string? ReadyCategoryPrompt { get; private set; }
    public Ultima1ReadyMenu? ReadyMenu { get; private set; }
    public string? LastReadyMessage { get; private set; }
    public Ultima1ZtatsPage? ZtatsPage => ztatsPages?.Peek();
    public Ultima1CastPrompt? CastPrompt { get; private set; }
    public Ultima1CastResult? LastCastResult { get; private set; }

    public bool TryGetGroundFrame((int X, int Y) position, out byte frame)
    {
        if (!Map.TryGetTerrain(position, out var ground))
        {
            frame = 0;
            return false;
        }

        frame = (byte)(ground switch
        {
            <= 4 => ground,
            7 => 9,
            _ => ground + 1
        });
        return true;
    }

    /// <summary>Looks up the first object frame at a map cell, falling back to its ground frame.</summary>
    public bool TryGetSurfaceFrame((int X, int Y) position, out ushort frame)
    {
        if (!TryGetGroundFrame(position, out _))
        {
            frame = 0;
            return false;
        }

        frame = SurfaceFrame(position, firstSlot: 0);
        return true;
    }

    /// <summary>Copies the visible frames into a northwest-origin grid centered on the player.</summary>
    public OverworldMap<ushort> CaptureViewport()
    {
        Span<ushort> frames = stackalloc ushort[ViewportWidth * ViewportHeight];
        var (x, y) = Position;
        for (var row = 0; row < ViewportHeight; row++)
        {
            for (var column = 0; column < ViewportWidth; column++)
            {
                var cell = Wrap((x + column - ViewportWidth / 2, y + row - ViewportHeight / 2));
                frames[row * ViewportWidth + column] = SurfaceFrame(cell, firstSlot: 0);
            }
        }
        return new(ViewportWidth, ViewportHeight, frames);
    }

    public OverworldOutcome TakeAction(OverworldAction action)
    {
        if (settlement is null)
        {
            BeginCommand();
            return areas.TakeAction(action);
        }

        BeginSettlementCommand();
        var outcome = areas.TakeAction(action);
        if (outcome == OverworldOutcome.Exited)
        {
            settlement = null;
            AreaEntry = null;
        }
        return outcome;
    }

    public Ultima1OutdoorResponse TakeAction(Ultima1OutdoorCommand command)
    {
        if (command == Ultima1OutdoorCommand.Get && settlement is { } getSite)
            return Get(getSite);

        if (command == Ultima1OutdoorCommand.Steal && settlement is { } local)
            return Steal(local);

        if (command == Ultima1OutdoorCommand.Transact && settlement is { } destination)
        {
            StartTransact();
            if (destination.IsTown)
                return new(string.Join("\n", TradePrompt?.Lines ?? LastTradeResult!.Lines),
                    LastTradeResult?.Outcome == Ultima1TradeOutcome.NoCounter && Character.SoundEnabled);
            return new(string.Join("\n", CastleAudiencePrompt?.Lines ?? LastCastleAudienceResult!.Lines),
                LastCastleAudienceResult?.PlayRejectionSound == true);
        }

        const int questionMark = 0x235;
        var soundEnabled = Character.SoundEnabled;
        var (label, suffix) = command switch
        {
            Ultima1OutdoorCommand.Drop => (0x423, 0),
            Ultima1OutdoorCommand.Get => (0xc25, questionMark),
            Ultima1OutdoorCommand.HyperJump => (0xc2f, 0),
            Ultima1OutdoorCommand.Klimb => (0xcdc, questionMark),
            Ultima1OutdoorCommand.Noise => (0xd05, soundEnabled ? 0xd0f : 0xd0c),
            Ultima1OutdoorCommand.Open => (0xd13, questionMark),
            Ultima1OutdoorCommand.Steal => (0xda0, questionMark),
            Ultima1OutdoorCommand.Transact => (0x162d, 0),
            Ultima1OutdoorCommand.Unlock => (0x16a4, questionMark),
            Ultima1OutdoorCommand.ViewChange => (0x1637, 0),
            Ultima1OutdoorCommand.Escape or Ultima1OutdoorCommand.Unrecognized => (0x16c6, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        BeginCommand();
        var text = RequireText();
        var response = text.Read(label);
        if (suffix != 0)
            response += text.Read(suffix);
        var toggleSound = command == Ultima1OutdoorCommand.Noise;
        if (toggleSound)
            Character = Character.WithSoundEnabled(!soundEnabled);

        session.TakeAction(OverworldAction.Wait);
        return new(response, !toggleSound && soundEnabled);
    }

    /// <summary>Records an empty poll. Returns true when a prompt deadline spends a turn.</summary>
    public bool PollIdle()
    {
        if (HasQuit || AreaEntry is Ultima1DungeonEntry || !IsAlive || TradePrompt is not null ||
            CastleAudiencePrompt is not null ||
            ReadyMenu is not null || ztatsPages is not null ||
            ++idlePolls < IdlePollLimit)
            return false;

        if (ReadyCategoryPrompt is not null)
            ChooseReadyCategory(null);
        else if (CastPrompt is not null)
            ChooseCastDirection(OverworldAction.Wait);
        else
            TakeAction(OverworldAction.Wait);
        return true;
    }

    /// <summary>Advances the outdoor resurrection timer. Returns true when the command prompt resumes.</summary>
    public bool AdvanceResurrection(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        if (resurrectionTicks is not int elapsed || elapsed == ResurrectionEnd || ticks == 0)
            return false;

        var next = elapsed + Math.Min(ticks, ResurrectionEnd - elapsed);
        resurrectionTicks = next;
        var hitPoints = RestoredAt(next, DeathNoticeTicks);
        if (hitPoints != Character.HitPoints)
            Character = Character.WithHitPoints(hitPoints);

        if (elapsed < FoodRestorationStart && next >= FoodRestorationStart)
        {
            for (var continent = 0; continent < 4; continent++)
                RemoveHostiles(continent);
        }

        if (next < ResurrectionEnd)
            return false;

        var state = session.State with { Turns = areas.ActiveArea.State.Turns };
        Character = Character.WithOutdoorDeathPenalties(state.Player.TransportIndex);
        if (state.Player.TransportIndex != 0)
            objects[0] = objects[0] with { Frame = 10 };

        var site = FindResurrectionSite();
        if (site is { } landing)
        {
            var (x, y) = landing.Position;
            objects[0] = objects[0] with { Frame = 10, GroundFrame = landing.Frame, X = (ushort)x, Y = (ushort)y };
            state = state with { Position = landing.Position };
            resurrectionTicks = null;
            idlePolls = 0;
            hostileAttacks.Clear();
        }

        session = CreateTravelSession(Map, state with
        {
            Player = state.Player with { Food = RestoredAmount, TransportIndex = 0 }
        });
        areas = new(session, ReturnFromSettlement);
        settlement = null;
        AreaEntry = null;
        return site is not null;
    }

    /// <summary>Opens Ready's timed category prompt without spending a turn.</summary>
    public void StartReady()
    {
        BeginCommand();
        ReadyCategoryPrompt = RequireInventory().CategoryPrompt;
        LastReadyMessage = null;
    }

    /// <summary>Opens the selected category. A null category ends the command as no selection.</summary>
    public void ChooseReadyCategory(Ultima1EquipmentKind? kind)
    {
        if (ReadyCategoryPrompt is null)
            throw new InvalidOperationException("The Ready category prompt is closed.");

        var inventory = RequireInventory();
        if (kind is Ultima1EquipmentKind category)
        {
            ReadyMenu = inventory.ReadyMenu(Character, category);
            ReadyCategoryPrompt = null;
            return;
        }

        LastReadyMessage = inventory.NoSelection;
        ReadyCategoryPrompt = null;
        idlePolls = 0;
        session.TakeAction(OverworldAction.Wait);
    }

    /// <summary>Closes Ready and spends a turn. A null or unavailable inventory index keeps the equipment.</summary>
    public void ChooseReadyItem(int? index)
    {
        var menu = ReadyMenu ?? throw new InvalidOperationException("The Ready item prompt is closed.");
        (Character, LastReadyMessage) = RequireInventory().ReadyItem(Character, menu.Kind, index);
        ReadyMenu = null;
        idlePolls = 0;
        session.TakeAction(OverworldAction.Wait);
    }

    /// <summary>Opens the inventory using the live outdoor state.</summary>
    public void OpenZtats()
    {
        BeginCommand();
        ztatsPages = RequireInventory().Ztats(Character, Coin, Experience, TransportIndex);
    }

    /// <summary>Acknowledges the current inventory page. Closing the final page spends one turn.</summary>
    public void AdvanceZtats()
    {
        var pages = ztatsPages ?? throw new InvalidOperationException("The inventory is closed.");
        pages.Dequeue();
        if (pages.Count != 0)
            return;

        ztatsPages = null;
        session.TakeAction(OverworldAction.Wait);
    }

    /// <summary>Attacks with the equipped weapon and spends a turn. Wait represents an expired direction
    /// prompt, and null represents an invalid direction key.</summary>
    public Ultima1AttackResult Attack(OverworldAction? direction)
    {
        if (settlement is null)
            BeginCommand();
        else
            BeginSettlementCommand();
        var weapon = Character.WeaponIndex;
        Ultima1AttackResult outcome = weapon >= rules.WeaponRanges.Length || rules.WeaponRanges[weapon] == 0
            ? new(Ultima1AttackOutcome.UnavailableWeapon)
            : Shoot(direction, rules.WeaponRanges[weapon], (short)Character.Agility + 50,
                2, (short)Character.Strength + 8 * weapon);
        areas.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    /// <summary>Tries the lock underfoot and spends a settlement turn.</summary>
    public Ultima1SettlementUnlockOutcome UnlockSettlementCell()
    {
        var local = settlement ?? throw new InvalidOperationException("The character is outside a settlement.");
        BeginSettlementCommand();
        var outcome = local.Unlock(areas.ActiveArea.State.Position);
        areas.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    /// <summary>Fires the current vehicle's guns and spends a turn. Wait represents an expired direction
    /// prompt, and null represents an invalid direction key.</summary>
    public Ultima1AttackResult Fire(OverworldAction? direction)
    {
        BeginCommand();
        Ultima1AttackResult outcome = TransportIndex is 4 or 5
            ? Shoot(direction, range: 3, accuracy: 80, minimumDamage: 1,
                maximumDamage: 10 * TransportIndex, bonusDamage: 30)
            : new(Ultima1AttackOutcome.UnavailableVehicle);
        session.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    /// <summary>Casts the readied spell or opens the direction prompt for a projectile spell.</summary>
    public void StartCast()
    {
        BeginCommand();
        var text = RequireText();
        var spell = Character.SpellIndex;
        if (spell >= Ultima1DosSave.SpellCount)
            throw new InvalidDataException("The readied spell index has no outdoor rules.");

        LastCastResult = null;
        var name = text.ReadName(0x2910, spell);
        if (spell == PrayerSpell)
        {
            CastPrayer(name, text);
            return;
        }

        var quantity = Character.GetSpellQuantity(spell);
        if (quantity == 0)
        {
            FinishCast(new(Ultima1CastOutcome.Exhausted, name, text.Read(0x0394)));
            return;
        }

        Character = Character.WithSpellQuantity(spell, (ushort)(quantity - 1));
        if (spell is MagicMissileSpell or KillSpell)
            CastPrompt = new(name, text.Read(0x038e) + name + text.Read(0x0237));
        else
            FinishCast(new(Ultima1CastOutcome.DungeonOnly, name, text.Read(0x03af)));
    }

    /// <summary>Completes a projectile spell. Null is an invalid key and Wait is the direction deadline.</summary>
    public Ultima1CastResult ChooseCastDirection(OverworldAction? direction)
    {
        var prompt = CastPrompt ?? throw new InvalidOperationException("The Cast direction prompt is closed.");
        var text = RequireText();
        var spell = Character.SpellIndex;
        if (direction is null)
        {
            Character = Character.WithSpellQuantity(spell, (ushort)(Character.GetSpellQuantity(spell) + 1));
            return FinishCast(new(Ultima1CastOutcome.InvalidDirection, prompt.SpellName, text.Read(0x01e9)));
        }

        var step = DirectionStep(direction.Value);
        var directionIndex = direction switch
        {
            OverworldAction.West => 1,
            OverworldAction.East => 2,
            OverworldAction.North => 3,
            OverworldAction.South => 4,
            _ => 0
        };
        var damage = spell == MagicMissileSpell ? RollMissileDamage() : 9999;
        var directionName = text.ReadName(0x37d4, directionIndex);
        var message = (directionName.Length > 0 ? directionName + "\n" : "") +
            text.Read(spell == MagicMissileSpell ? 0x0360 : 0x0371);
        if (Character.ClassIndex != 1 && random.Roll(1, 100) >= unchecked((short)(Character.Wisdom + 50)))
            return FinishCast(new(Ultima1CastOutcome.Failed, prompt.SpellName, message + text.Read(0x032a)));

        var projectile = TraceShot(step, range: 3, accuracy: 101, damage);
        return FinishCast(new(Ultima1CastOutcome.Projectile, prompt.SpellName, message, projectile));
    }

    /// <summary>Reads the landmark or terrain underfoot, then spends an outdoor turn.</summary>
    public Ultima1SurfaceInformation InformAndSearch()
    {
        BeginCommand();
        var locations = RequireLocations();
        var landmark = locations.Find(Position);
        TryGetGroundFrame(Position, out var ground);
        var description = locations.Describe(landmark, ground, Continent(Position));
        session.TakeAction(OverworldAction.Wait);
        return new(landmark, description);
    }

    /// <summary>Applies the landmark interaction or starts the handoff to an interior area.</summary>
    public Ultima1EnterResult Enter()
    {
        BeginCommand();
        var locations = RequireLocations();
        var landmark = locations.Find(Position);
        Ultima1SignpostVisit? visit = null;
        if (landmark?.Kind == Ultima1LandmarkKind.Signpost)
        {
            var index = landmark.Id - 41;
            var inscription = locations.ReadInscription(index);
            var reward = Character.VisitSignpost(index, locations.ReadRewardAttribute(index));
            var name = reward.Effect is Ultima1SignpostEffect.Attribute or Ultima1SignpostEffect.Weapon
                ? locations.ReadRewardName(reward.Effect, reward.RewardIndex) : null;
            Character = reward.Save;
            visit = new(inscription, reward.QuestCompleted, reward.Effect, name, reward.Amount);
        }
        else if (landmark is not null)
        {
            var entry = CreateAreaEntry(landmark, locations);
            if (entry is Ultima1SettlementEntry destination)
            {
                EnterSettlement(destination);
                return new(landmark, Area: destination);
            }
            AreaEntry = entry;
        }

        session.TakeAction(OverworldAction.Wait);
        return new(landmark, visit, AreaEntry);
    }

    private void EnterSettlement(Ultima1SettlementEntry entry)
    {
        var local = new Ultima1Settlement(entry, random, rules.Text);
        var outside = session.State;
        var destination = new OverworldSession<byte, SurfaceTravel>(entry.Layout, outside with { Position = entry.Position },
            (turn, _, _) =>
            {
                Character = local.Advance(turn.Position, Character);
                CheckForDeath(turn.Player.Food);
                return turn.Player;
            },
            (position, _) => (position, local.MovementBlocker(position, areas.ActiveArea.State.Position)),
            blockedMovementAdvancesTurn: true, canExit: (_, _) => true, advanceArrival: (turn, _) => turn.Player);

        areas.TravelTo(destination, outside.Player);
        AreaEntry = entry;
        settlement = local;
        LastSettlementRescue = null;
        hostileAttacks.Clear();
    }

    private (OverworldSession<byte, SurfaceTravel>, SurfaceTravel) ReturnFromSettlement(
        OverworldSession<byte, SurfaceTravel> departing, OverworldAction _)
    {
        if (settlement!.CanRescue(departing.State.Position))
        {
            var disclose = (short)Character.EnemyVesselsDestroyed >= 20 && (short)Experience >= 7000;
            Coin = unchecked((ushort)(Coin + 500));
            Character = Character.WithHitPoints(unchecked((ushort)(Character.HitPoints + 500)));
            Experience = unchecked((ushort)(Experience + 500));
            LastSettlementRescue = new(disclose, disclose ? GrantTimeMachine() : null);
        }
        return (session, departing.State.Player);
    }

    private (int X, int Y)? GrantTimeMachine()
    {
        const int timeMachine = 7;
        var count = (short)Character.GetTransportQuantity(timeMachine);
        if (count >= 9)
            return null;
        Character = Character.WithTransportQuantity(timeMachine, unchecked((ushort)(count + 1)));

        var continent = Continent(Position);
        var originX = (continent & 1) != 0 ? 83 : 0;
        var originY = (continent & 2) != 0 ? 77 : 0;
        for (var attempt = 0; attempt < 500; attempt++)
        {
            var x = originX + random.Roll(12, 21);
            var y = originY + random.Roll(11, 15);
            if (SurfaceFrame((x, y), firstSlot: 1) != 2)
                continue;
            if (objects.Count == Ultima1SurfaceObjects.Capacity)
                return null;

            objects.Append(new(18, 2, (ushort)x, (ushort)y, 0));
            return (x, y);
        }
        return null;
    }

    /// <summary>Captures the live player record and surface objects for a save or area handoff.</summary>
    public Ultima1DosSave CaptureCharacter() =>
        Character.WithSurfaceProgress(Position, Turns, Food, Coin, Experience, TransportIndex, objects);

    /// <summary>Boards the first transport under the player and spends a turn on overworld branches.</summary>
    public Ultima1BoardOutcome Board()
    {
        BeginCommand();
        if (TransportIndex != 0)
        {
            session.TakeAction(OverworldAction.Wait);
            return Ultima1BoardOutcome.AlreadyMounted;
        }

        var index = objects.Find(Position, start: 1);
        var frame = index >= 0 ? objects[index].Frame : 0;
        var transport = frame switch
        {
            >= 11 and <= 14 => frame - 10,
            >= 15 and <= 18 => frame - 11,
            _ => 0
        };
        if (transport == 6)
            return Ultima1BoardOutcome.SpaceTransferRequired;
        if (transport == 7 && Character.HasTimeMachineGems)
            return Ultima1BoardOutcome.TimeTravelTransferRequired;

        session.TakeStationaryTurn(session.State.Player with { TransportIndex = (ushort)transport });
        return transport switch
        {
            0 => Ultima1BoardOutcome.NoTransport,
            7 => Ultima1BoardOutcome.MissingGems,
            _ => Ultima1BoardOutcome.Boarded
        };
    }

    /// <summary>Attempts to dismount the current craft and spends an overworld turn.</summary>
    public Ultima1ExitTransportOutcome ExitTransport()
    {
        BeginCommand();
        var outcome = TransportIndex == 0 ? Ultima1ExitTransportOutcome.OnFoot
            : CanExitTransport() ? Ultima1ExitTransportOutcome.Exited
            : Ultima1ExitTransportOutcome.CannotExitHere;

        var player = session.State.Player;
        if (outcome == Ultima1ExitTransportOutcome.Exited)
            player = player with { TransportIndex = 0 };
        session.TakeStationaryTurn(player);
        return outcome;
    }

    /// <summary>Writes the current turn's state and quits when the write succeeds.</summary>
    public bool TrySaveAndQuit()
    {
        BeginCommand();
        try
        {
            writeSlot(CaptureCharacter());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SaveError = exception;
            return false;
        }

        SaveError = null;
        HasQuit = true;
        return true;
    }

    private Ultima1OutdoorLocations RequireLocations() =>
        rules.Locations ?? throw new InvalidOperationException("The surface session has no location data.");

    private Ultima1InventoryRules RequireInventory() =>
        rules.Inventory ?? throw new InvalidOperationException("The surface session has no inventory data.");

    private Ultima1DosText RequireText() =>
        rules.Text ?? throw new InvalidOperationException("The surface session has no command text.");

    private Ultima1CastResult FinishCast(Ultima1CastResult result, ushort? restoredFood = null)
    {
        CastPrompt = null;
        LastCastResult = result;
        idlePolls = 0;
        var player = session.State.Player;
        if (restoredFood is ushort food)
            player = player with { Food = food };
        session.TakeStationaryTurn(player);
        return result;
    }

    private void CastPrayer(string name, Ultima1DosText text)
    {
        var prayer = text.ReadName(0x2b56, 0) + "\n";
        if ((short)Character.HitPoints < 15)
        {
            Character = Character.WithHitPoints(15);
            FinishCast(new(Ultima1CastOutcome.RestoredHitPoints, name, prayer + text.Read(0x0332)));
            return;
        }

        if ((short)Food < 15)
        {
            FinishCast(new(Ultima1CastOutcome.RestoredFood, name, prayer + text.Read(0x0332)), restoredFood: 15);
            return;
        }

        if (random.Roll(1, 100) < 25)
        {
            for (var index = 1; index < objects.Count; index++)
            {
                var monster = objects[index];
                if (!IsHostile(monster.Frame) || !IsWithinAttackRange(monster, Position))
                    continue;

                // Prayer compacts the first object at the target's coordinates and leaves the DOS spawn count alone.
                var removedIndex = objects.Find((monster.X, monster.Y), start: 1);
                var frame = objects[removedIndex].Frame;
                objects.RemoveAt(removedIndex);
                FinishCast(new(Ultima1CastOutcome.RemovedMonster, name, prayer + text.Read(0x033b),
                    RemovedObjectFrame: frame));
                return;
            }
        }
        FinishCast(new(Ultima1CastOutcome.NoEffect, name, prayer + text.Read(0x034c)));
    }

    private int RollMissileDamage()
    {
        var damage = random.Roll(1, Character.Intelligence);
        return Character.WeaponIndex switch
        {
            8 => damage * 3 / 2,
            9 => damage * 2,
            10 or 11 => damage * 3,
            _ => damage
        };
    }

    private Ultima1AreaEntry CreateAreaEntry(Ultima1Landmark landmark, Ultima1OutdoorLocations locations)
    {
        var (x, y) = Position;
        var water = 0;
        var grass = 0;
        var woods = 0;
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                switch (SurfaceFrame((x + dx, y + dy), firstSlot: 1))
                {
                    case 0: water++; break;
                    case 1: grass++; break;
                    case 2: woods++; break;
                }
            }
        }
        var nearby = new Ultima1NearbyTerrain(water, grass, woods);
        if (landmark.Kind == Ultima1LandmarkKind.Dungeon)
        {
            const int depth = 1;
            var position = (1, 1);
            var dungeon = rules.Dungeon ?? throw new InvalidOperationException("No dungeon floor rules are available.");
            var (floor, randomState) = dungeon.BuildFloor((x, y), Character.Seed, depth, position, clock.GetLocalNow);
            random.SetEncounterState(randomState);
            return new Ultima1DungeonEntry(landmark, position, nearby, depth, OverworldAction.South,
                unchecked((ushort)(Character.Seed + 5 * x + 3 * y + 17 * depth)), floor);
        }

        var castle = landmark.Kind == Ultima1LandmarkKind.Castle;
        var index = castle ? (landmark.Id - 1) % 2 : 2 + (landmark.Id - 1) % 8;
        var tiles = (readSettlement ?? throw new InvalidOperationException("No settlement layouts are available."))(index);
        var actors = locations.ReadActors(index);
        int? castleKey = null;
        if (castle)
        {
            var row = index == 0 ? 14 : 4;
            tiles[row * SettlementWidth + 31] = tiles[row * SettlementWidth + 35] = 11;
            castleKey = 60 + (random.Roll(1, 255) & 1);
        }
        return new Ultima1SettlementEntry(landmark, castle ? (0, 9) : (19, 17), nearby, index,
            new(SettlementWidth, SettlementHeight, tiles), actors, castleKey);
    }

    private ((int X, int Y) Position, OverworldOutcome? Blocked) ResolveMove(
        (int X, int Y) destination, ushort transportIndex)
    {
        var probe = Wrap(destination);
        var frame = SurfaceFrame(probe, firstSlot: 1);
        if (IsHostile(frame))
            return (Position, OverworldOutcome.Occupied);
        var canEnter = transportIndex switch
        {
            <= 2 => frame is not (0 or 3),
            3 or 4 => frame == 0,
            5 => frame is not (2 or 3),
            _ => false
        };
        if (!canEnter)
            return (Position, OverworldOutcome.ImpassableTerrain);

        if (destination.X != probe.X && Map.Width == 168 && Map.Height == 156)
            probe.Y += probe.Y >= 77 ? -77 : 77;
        return (probe, null);
    }

    private SurfaceTravel AdvanceTurn(OverworldState<SurfaceTravel> state)
    {
        if (AreaEntry is Ultima1DungeonEntry)
        {
            hostileAttacks.Clear();
            return state.Player;
        }
        var position = state.Position;
        var transportIndex = state.Player.TransportIndex;
        if (transportIndex != TransportIndex)
            UpdateTransportObjects(transportIndex);

        if (position != Position)
        {
            objects[0] = objects[0] with { X = (ushort)position.X, Y = (ushort)position.Y };
            var oldContinent = Continent(Position);
            if (oldContinent != Continent(position))
                RemoveHostiles(oldContinent);
        }

        if (hostileCount <= 10)
            TrySpawn(position);

        Span<int> attackers = stackalloc int[Ultima1SurfaceObjects.Capacity];
        var count = 0;
        for (var i = 1; i < objects.Count; i++)
        {
            var monster = objects[i];
            if (!IsHostile(monster.Frame))
                continue;

            if (IsWithinAttackRange(monster, position))
                attackers[count++] = i;
            else
                Pursue(i, position, rules.PursuitThresholds[transportIndex]);
        }

        hostileAttacks.Clear();
        while (count > 0)
            AttackPlayer(objects[attackers[--count]], position);

        var travel = state.Player.SpendTurn(rules.FoodIntervals[transportIndex]);
        CheckForDeath(travel.Food);
        return travel;
    }

    private OverworldSession<byte, SurfaceTravel> CreateTravelSession(OverworldMap<byte> map,
        OverworldState<SurfaceTravel> state) =>
        new(map, state, (turn, _, _) => AdvanceTurn(turn),
            (destination, travel) => ResolveMove(destination, travel.TransportIndex),
            blockedMovementAdvancesTurn: true);

    private void CheckForDeath(ushort food)
    {
        if ((short)Character.HitPoints > 0 && (short)food > 0)
            return;

        resurrectionTicks = 0;
        Coin = 0;
        Character = Character.WithHitPoints(0);
    }

    private static ushort RestoredAt(int elapsed, int start) =>
        (ushort)Math.Clamp(elapsed - start + 1, 0, RestoredAmount);

    private ((int X, int Y) Position, ushort Frame)? FindResurrectionSite()
    {
        var origin = Position;
        var continent = Continent(origin);
        var entrySeed = random.EncounterState;
        do
        {
            var x = origin.X + random.Roll(3, 23) - 13;
            var y = origin.Y + random.Roll(3, 23) - 13;
            var candidate = (X: x >= 2 && x <= Map.Width - 3 ? x : origin.X,
                Y: y >= 2 && y <= Map.Height - 3 ? y : origin.Y);
            if (Continent(candidate) != continent)
                continue;

            var frame = SurfaceFrame(candidate, firstSlot: 1);
            if (frame is 1 or 2)
                return (candidate, frame);
        }
        while (random.EncounterState != entrySeed);

        return null;
    }

    private bool CanExitTransport()
    {
        if (unchecked((short)SurfaceFrame(Position, firstSlot: 1)) > 2)
            return false;

        var (x, y) = Position;
        for (var dx = -2; dx <= 2; dx++)
        {
            for (var dy = -2; dy <= 2; dy++)
            {
                if (LinearGroundFrame((x + dx, y + dy)) != 0)
                    return true;
            }
        }
        return false;
    }

    private void UpdateTransportObjects(ushort transportIndex)
    {
        var marker = objects[0];
        if (transportIndex != 0)
        {
            var index = objects.Find(Position, start: 1);
            objects[0] = marker with { Frame = objects[index].Frame };
            objects.RemoveAt(index);
            return;
        }

        var (x, y) = Position;
        var viewportFrame = unchecked((byte)SurfaceFrame(Position, firstSlot: 0));
        objects.Append(new(marker.Frame, viewportFrame, (ushort)x, (ushort)y, 0));
        objects[0] = marker with { Frame = 10, GroundFrame = marker.Frame };
    }

    private void TrySpawn((int X, int Y) player)
    {
        var level = Math.Clamp((short)Experience / 1000, 0, rules.SpawnThresholds.Length - 1);
        if (random.Roll(1, 255) >= rules.SpawnThresholds[level])
            return;

        random.Roll(1, 8); // The original draws a temporary weight before selecting the monster.
        var monster = random.Roll(0, 149) / 10;
        var frame = (ushort)(19 + 2 * monster);
        var required = (ushort)(monster < 4 ? 0 : monster < 9 ? 2 : 1);
        var hits = (ushort)(10 * rules.MonsterWeights[monster] + level + 2);
        while (true)
        {
            var x = random.Roll(10, 15);
            var y = random.Roll(5, 15);
            if ((random.Roll(1, 16) & 1) != 0)
                x = -x;
            if ((random.Roll(1, 16) & 1) != 0)
                y = -y;

            var candidate = Wrap((player.X + x, player.Y + y));
            var frameMatches = SurfaceFrame(candidate, firstSlot: 1) == required;
            var coordinatesMatch = AllowsMonster(candidate);
            if (frameMatches && coordinatesMatch)
            {
                objects.Append(new(frame, required, (ushort)candidate.X, (ushort)candidate.Y, hits));
                hostileCount++;
            }
            if (frameMatches || coordinatesMatch)
                return;
        }
    }

    private void Pursue(int index, (int X, int Y) player, ushort threshold)
    {
        var monster = objects[index];
        var dx = Math.Sign(player.X - monster.X);
        var dy = Math.Sign(player.Y - monster.Y);
        var verticalFirst = random.TryVerticalFirst();
        var first = verticalFirst ? (0, dy) : (dx, 0);
        var second = verticalFirst ? (dx, 0) : (0, dy);
        if (!TryStep(first))
            TryStep(second);

        bool TryStep((int X, int Y) step)
        {
            if (step == (0, 0))
                return false;

            if (random.Roll(1, 100) > threshold)
                return false;
            var probe = Wrap((monster.X + step.X, monster.Y + step.Y));
            var frame = SurfaceFrame(probe, firstSlot: 0);
            var canEnter = monster.Frame switch
            {
                <= 25 => frame == 0 && AllowsMonster(probe),
                31 or 35 => frame == 2 && AllowsMonster(probe),
                _ => frame is >= 4 and <= 9 || (frame is 1 or 2 && AllowsMonster(probe))
            };
            if (!canEnter)
                return false;

            TryGetGroundFrame(probe, out var ground);
            objects[index] = monster with { X = (ushort)probe.X, Y = (ushort)probe.Y, GroundFrame = ground };
            return true;
        }
    }

    private void AttackPlayer(Ultima1DosSurfaceObject monster, (int X, int Y) player)
    {
        var projectile = ((int X, int Y))(monster.X, monster.Y);
        var dx = Math.Sign(player.X - projectile.X);
        var dy = Math.Sign(player.Y - projectile.Y);
        for (var step = 0; step < AttackRange(monster.Frame); step++)
        {
            projectile = (projectile.X + dx, projectile.Y + dy);
            if (projectile == player || SurfaceFrame(projectile, firstSlot: 0) == 3)
                break;
        }

        var reachedPlayer = projectile == player;
        var roll = random.RollFraction() * 15;
        // The 1981 Apple II evasion check applies the transport bonus on every shot.
        var armour = Character.ArmourIndex <= 3 ? 2 * Character.ArmourIndex : 5;
        var defence = Math.Min(80, Character.Agility * (15 + armour) / 10.0);
        var damage = 0;
        if (reachedPlayer && roll * roll > defence)
        {
            var strength = rules.MonsterDamage[(monster.Frame - 19) / 2];
            damage = random.Roll(1, 2 * strength + 1);
            Character = Character.WithHitPoints((ushort)Math.Clamp(Character.HitPoints - damage, 0, 9999));
        }
        hostileAttacks.Add(new(monster, reachedPlayer) { Damage = damage });
    }

    private Ultima1AttackResult Shoot(OverworldAction? direction, int range, int accuracy,
        int minimumDamage, int maximumDamage, int bonusDamage = 0)
    {
        if (direction is null)
            return new(Ultima1AttackOutcome.InvalidDirection);

        var step = DirectionStep(direction.Value);
        var damage = bonusDamage + random.Roll(minimumDamage, maximumDamage);
        if (settlement is { } local)
        {
            var (outcome, award) = local.Attack(areas.ActiveArea.State.Position, step, range, accuracy, damage,
                Character.SexIndex);
            Experience = unchecked((ushort)(Experience + award));
            return outcome;
        }
        return TraceShot(step, range, accuracy, damage);
    }

    private static (int X, int Y) DirectionStep(OverworldAction direction) => direction switch
    {
        OverworldAction.North => (0, -1),
        OverworldAction.East => (1, 0),
        OverworldAction.South => (0, 1),
        OverworldAction.West => (-1, 0),
        OverworldAction.Wait => (0, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(direction))
    };

    private Ultima1AttackResult TraceShot((int X, int Y) step, int range, int accuracy, int damage)
    {
        var cell = Position;
        for (var distance = 0; distance < range; distance++)
        {
            cell = (cell.X + step.X, cell.Y + step.Y);
            var frame = SurfaceFrame(cell, firstSlot: 1);
            if (frame == 3)
                break;
            if (!IsHostile(frame))
                continue;

            if (random.Roll(1, 100) > accuracy)
                return new(Ultima1AttackOutcome.Missed, frame);

            var index = objects.Find(Wrap(cell), start: 1);
            if (index < 0)
                break;

            var target = objects[index];
            var remaining = unchecked((short)(target.HitPoints - damage));
            objects[index] = target with { HitPoints = unchecked((ushort)remaining) };
            if (remaining > 0)
                return new(Ultima1AttackOutcome.Hit, frame, damage);

            objects.RemoveAt(index);
            hostileCount--;
            var strength = rules.MonsterDamage[(frame - 19) / 2];
            Coin = (ushort)Math.Min(9999, (short)Coin + 10 + random.Roll(1, 4 * strength));
            Experience = (ushort)Math.Min(9999, (short)Experience + random.Roll(2, 5 * strength));
            return new(Ultima1AttackOutcome.Killed, frame, damage);
        }
        return new(Ultima1AttackOutcome.NoTarget);
    }

    private void RemoveHostiles(int continent)
    {
        for (var i = 1; i < objects.Count; i++)
        {
            var monster = objects[i];
            if ((short)monster.Frame < 19 || Continent((monster.X, monster.Y)) != continent)
                continue;

            objects.RemoveAt(objects.Find((monster.X, monster.Y), start: 1));
            hostileCount--;
            i--;
        }
    }

    private ushort SurfaceFrame((int X, int Y) position, int firstSlot)
    {
        var index = objects.Find(position, firstSlot);
        if (index >= 0)
            return objects[index].Frame;

        return LinearGroundFrame(position);
    }

    private byte LinearGroundFrame((int X, int Y) position)
    {
        // Projectiles and the dismount scan address the ground buffer linearly.
        var cell = (long)position.Y * Map.Width + position.X;
        if (cell >= 0 && cell < (long)Map.Width * Map.Height)
        {
            TryGetGroundFrame(((int)(cell % Map.Width), (int)(cell / Map.Width)), out var ground);
            return ground;
        }
        return 0;
    }

    private (int X, int Y) Wrap((int X, int Y) position) =>
        ((position.X % Map.Width + Map.Width) % Map.Width, (position.Y % Map.Height + Map.Height) % Map.Height);

    private static bool AllowsMonster((int X, int Y) position)
    {
        var x = position.X >= 84 ? position.X - 84 : position.X;
        var y = position.Y >= 78 ? position.Y - 78 : position.Y;
        return x is >= 9 and <= 158 && y is >= 6 and <= 149;
    }

    private static int Continent((int X, int Y) position) =>
        (position.X >= 84 ? 1 : 0) + (position.Y >= 78 ? 2 : 0);

    private static bool IsHostile(ushort frame) => frame is >= 19 and <= 47;

    private static int AttackRange(ushort frame) => frame is 23 or 25 or 31 or 47 ? 3 : 1;

    private static bool IsWithinAttackRange(Ultima1DosSurfaceObject monster, (int X, int Y) position) =>
        Math.Max(Math.Abs(position.X - monster.X), Math.Abs(position.Y - monster.Y)) <= AttackRange(monster.Frame);

    private void BeginCommand()
    {
        if (AreaEntry is not null)
            throw new InvalidOperationException("The character has entered an interior area.");
        if (HasQuit || !IsAlive)
            throw new InvalidOperationException("The surface session has ended.");
        if (ReadyCategoryPrompt is not null || ReadyMenu is not null || ztatsPages is not null || CastPrompt is not null)
            throw new InvalidOperationException("An outdoor prompt is already open.");

        idlePolls = 0;
    }

    private void BeginSettlementCommand()
    {
        if (!IsAlive)
            throw new InvalidOperationException("The character is awaiting resurrection.");
        if (TradePrompt is not null)
            throw new InvalidOperationException("A merchant prompt is already open.");
        if (CastleAudiencePrompt is not null)
            throw new InvalidOperationException("A castle audience is already open.");

        idlePolls = 0;
        settlement!.BeginCommand();
    }

    private readonly record struct SurfaceTravel(ushort Food, int FoodCounter, ushort TransportIndex)
    {
        internal SurfaceTravel SpendTurn(int foodInterval) =>
            FoodCounter >= foodInterval
                ? this with { Food = (ushort)(Food - 1), FoodCounter = 1 }
                : this with { FoodCounter = FoodCounter + 1 };
    }
}
