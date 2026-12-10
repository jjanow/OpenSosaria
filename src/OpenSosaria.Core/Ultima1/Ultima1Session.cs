using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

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

public readonly record struct Ultima1AttackResult(Ultima1AttackOutcome Outcome, ushort Frame = 0, int Damage = 0)
{
    public Ultima1DungeonStrike? Dungeon { get; init; }
}

public sealed record Ultima1DungeonStrike((int X, int Y)? Position, short? CreatureIndex, string Text)
{
    /// <summary>The kill completed a castle's dungeon quest; DOS plays its magic cue after the notice.</summary>
    public bool QuestCompleted { get; init; }
}

public sealed record Ultima1Resurrection(string? DeathNotice, string? ResurrectionNotice, bool SiteUnavailable);

/// <summary>Area commands that respond directly or open an input prompt.</summary>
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

public readonly record struct Ultima1OutdoorResponse(string Text, bool PlayRejectionSound)
{
    public bool PlayTrapSound { get; init; }
    public bool PlayDonationSound { get; init; }
    /// <summary>A chest opened without springing its trap.</summary>
    public bool ContainerOpened { get; init; }
    /// <summary>Opening a coffin released a creature onto the cell ahead, or tried to.</summary>
    public bool CoffinAmbush { get; init; }
    /// <summary>A coffin was opened and searched for treasure, without an ambush.</summary>
    public bool CoffinLooted { get; init; }
}

/// <summary>Headless Ultima I play over the imported maps: the overworld, settlements and dungeons.</summary>
public sealed partial class Ultima1Session
{
    /// <summary>Empty keyboard polls before a prompt gives up and spends the turn.</summary>
    private const int IdlePollLimit = 1500;

    // Resurrection runs in timer ticks: the notice, then hit points and food counting up in turn.
    private const int DeathNoticeTicks = 80;
    private const int RestoredAmount = 99;
    private const int FoodRestorationStart = DeathNoticeTicks + RestoredAmount;
    private const int ResurrectionEnd = FoodRestorationStart + RestoredAmount;
    private const int ClockSeedModulus = 999;

    private OverworldSession<byte, SurfaceTravel> session;
    private OverworldAreaSession<byte, SurfaceTravel> areas;
    private readonly Action<Ultima1DosSave> writeSlot;
    private Ultima1SurfaceObjects objects;
    private readonly Ultima1Rules rules;
    private Ultima1Random random;
    private readonly TimeProvider clock;
    private int idlePolls;
    private int? resurrectionTicks;

    internal Ultima1Session(OverworldMap<byte> map, Ultima1DosSave character, Action<Ultima1DosSave> writeSlot,
        Ultima1Rules rules, DateTimeOffset localTime, Func<int, byte[]>? readSettlement = null,
        TimeProvider? clock = null)
    {
        Character = character;
        this.writeSlot = writeSlot;
        this.rules = rules;
        this.clock = clock ?? TimeProvider.System;
        this.readSettlement = readSettlement;
        ValidateSurfaceTransport(character);
        objects = character.LoadSurfaceObjects();
        CountSurfaceObjects();
        random = CreateSurfaceRandom(character, localTime);
        Coin = character.Coin;
        Experience = character.Experience;
        LastHostileAttacks = hostileAttacks.AsReadOnly();
        LastDungeonAttacks = dungeonAttacks.AsReadOnly();
        session = LoadSurfaceTravel(map, character);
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
        ? new(rules.Text is { } text ? Character.Name + text.Read(DeathNoticeSuffix) : null,
            ticks >= DeathNoticeTicks ? rules.Text?.Read(ResurrectionNotice) : null,
            ticks == ResurrectionEnd)
        : null;
    public bool HasQuit { get; private set; }
    public Exception? SaveError { get; private set; }
    public Ultima1OutdoorResponse? LastSaveRefusal { get; private set; }
    public Ultima1AreaEntry? AreaEntry { get; private set; }
    public bool CanAimWeapon => Character.WeaponIndex < rules.WeaponRanges.Length &&
        rules.WeaponRanges[Character.WeaponIndex] != 0;
    /// <summary>On foot, on horseback or by cart: the outdoor moves the DOS program accompanies with a step.</summary>
    public bool TravelsOverland => TransportIndex <= Ultima1Transport.Cart;
    public bool CanAimVehicle => AreaEntry is null && TransportIndex is Ultima1Transport.Frigate or Ultima1Transport.Aircar;

    public OverworldOutcome TakeAction(OverworldAction action)
    {
        if (AreaEntry is Ultima1DungeonEntry dungeon)
        {
            if (action != OverworldAction.Wait)
                return MoveInDungeon(dungeon, action);

            BeginDungeonCommand();
            return session.TakeAction(action);
        }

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
        if (command == Ultima1OutdoorCommand.Drop)
            return StartDrop();

        if (AreaEntry is Ultima1DungeonEntry dungeon)
        {
            if (command == Ultima1OutdoorCommand.Klimb)
                return Klimb(dungeon);
            if (command is Ultima1OutdoorCommand.Open or Ultima1OutdoorCommand.Unlock or Ultima1OutdoorCommand.Get)
                return InteractInDungeon(dungeon, command);
        }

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

        const Ultima1Text questionMark = QuestionMark;
        Ultima1Text? none = null;
        var soundEnabled = Character.SoundEnabled;
        var (label, suffix) = command switch
        {
            Ultima1OutdoorCommand.Get => (GetCommand, questionMark),
            Ultima1OutdoorCommand.HyperJump => (HyperJumpCommand, none),
            Ultima1OutdoorCommand.Klimb => (KlimbCommand, questionMark),
            Ultima1OutdoorCommand.Noise => (NoiseCommand, soundEnabled ? NoiseOff : NoiseOn),
            Ultima1OutdoorCommand.Open => (OpenCommand, questionMark),
            Ultima1OutdoorCommand.Steal => (StealCommand, questionMark),
            Ultima1OutdoorCommand.Transact => (TransactCommand, none),
            Ultima1OutdoorCommand.Unlock => (UnlockCommand, questionMark),
            Ultima1OutdoorCommand.ViewChange => (ViewChangeCommand, none),
            Ultima1OutdoorCommand.Escape or Ultima1OutdoorCommand.Unrecognized => (UnrecognizedCommand, none),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        BeginAreaCommand();
        var text = RequireText();
        var response = text.Read(label);
        if (suffix is { } ending)
            response += text.Read(ending);
        var toggleSound = command == Ultima1OutdoorCommand.Noise;
        if (toggleSound)
            Character = Character.WithSoundEnabled(!soundEnabled);

        areas.TakeAction(OverworldAction.Wait);
        return new(response, !toggleSound && soundEnabled);
    }

    /// <summary>Records an empty poll. Returns true when a prompt deadline spends a turn.</summary>
    public bool PollIdle()
    {
        if (HasQuit || !IsAlive || OverlayTransfer is not null || TradePrompt is not null ||
            CastleAudiencePrompt is not null || DropPrompt is not null ||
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

    /// <summary>Advances the resurrection timer. Returns true when the outdoor command prompt resumes.</summary>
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
            for (var continent = 0; continent < Ultima1World.ContinentCount; continent++)
                RemoveHostiles(continent);
        }

        if (next < ResurrectionEnd)
            return false;

        var state = session.State with { Turns = areas.ActiveArea.State.Turns };
        Character = Character.WithOutdoorDeathPenalties(state.Player.TransportIndex);
        if (state.Player.TransportIndex != Ultima1Transport.OnFoot)
            objects[0] = objects[0] with { Frame = Ultima1SurfaceFrame.Player };

        var site = FindResurrectionSite();
        if (site is { } landing)
        {
            var (x, y) = landing.Position;
            objects[0] = objects[0] with
            {
                Frame = Ultima1SurfaceFrame.Player, GroundFrame = landing.Frame, X = (ushort)x, Y = (ushort)y
            };
            state = state with { Position = landing.Position };
            resurrectionTicks = null;
            idlePolls = 0;
            hostileAttacks.Clear();
            dungeonAttacks.Clear();
        }

        session = CreateTravelSession(Map, state with
        {
            Player = state.Player with { Food = RestoredAmount, TransportIndex = Ultima1Transport.OnFoot }
        });
        areas = new(session, ReturnFromSettlement);
        settlement = null;
        AreaEntry = null;
        return site is not null;
    }

    /// <summary>Attacks and spends a turn. Dungeons use the current facing. Outside a dungeon, Wait
    /// represents an expired direction prompt, and null represents an invalid direction key.</summary>
    public Ultima1AttackResult Attack(OverworldAction? direction = null)
    {
        if (AreaEntry is Ultima1DungeonEntry dungeon)
            return AttackInDungeon(dungeon);

        if (settlement is null)
            BeginCommand();
        else
            BeginSettlementCommand();
        var weapon = Character.WeaponIndex;
        Ultima1AttackResult outcome = !CanAimWeapon
            ? new(Ultima1AttackOutcome.UnavailableWeapon)
            : Shoot(direction, rules.WeaponRanges[weapon], (short)Character.Agility + 50,
                2, (short)Character.Strength + 8 * weapon);
        areas.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    /// <summary>Captures the live player record and surface objects for a save or area handoff.</summary>
    public Ultima1DosSave CaptureCharacter() =>
        Character.WithSurfaceProgress(Position, Turns, Food, Coin, Experience, TransportIndex, objects);

    /// <summary>Saves and quits outdoors. Indoors, records the refusal and spends a turn.</summary>
    public bool TrySaveAndQuit()
    {
        BeginAreaCommand();
        LastSaveRefusal = null;
        SaveError = null;
        if (AreaEntry is not null)
        {
            var text = RequireText();
            LastSaveRefusal = new(text.Read(QuitCommand) + text.Read(QuitOutsideOnly), Character.SoundEnabled);
            areas.TakeAction(OverworldAction.Wait);
            return false;
        }

        try
        {
            writeSlot(CaptureCharacter());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SaveError = exception;
            return false;
        }

        HasQuit = true;
        return true;
    }

    private Ultima1OutdoorLocations RequireLocations() =>
        rules.Locations ?? throw new InvalidOperationException("The surface session has no location data.");

    private Ultima1InventoryRules RequireInventory() =>
        rules.Inventory ?? throw new InvalidOperationException("The surface session has no inventory data.");

    private Ultima1TextCatalogue RequireText() =>
        rules.Text ?? throw new InvalidOperationException("The surface session has no command text.");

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
            if (frame is Ultima1SurfaceFrame.Grass or Ultima1SurfaceFrame.Woods)
                return (candidate, frame);
        }
        while (random.EncounterState != entrySeed);

        return null;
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

    private void BeginCommand()
    {
        if (AreaEntry is not null)
            throw new InvalidOperationException("The character has entered an interior area.");
        BeginMainPrompt();
    }

    private void BeginSettlementCommand()
    {
        if (TradePrompt is not null)
            throw new InvalidOperationException("A merchant prompt is already open.");
        if (CastleAudiencePrompt is not null)
            throw new InvalidOperationException("A castle audience is already open.");

        BeginMainPrompt();
        settlement!.BeginCommand();
    }

    private void BeginAreaCommand()
    {
        if (settlement is not null)
            BeginSettlementCommand();
        else
            BeginMainPrompt();
    }

    private void BeginMainPrompt()
    {
        if (HasQuit || !IsAlive || OverlayTransfer is not null)
            throw new InvalidOperationException("The command prompt is closed.");
        if (ReadyCategoryPrompt is not null || ReadyMenu is not null || ztatsPages is not null || CastPrompt is not null ||
            DropPrompt is not null)
            throw new InvalidOperationException("Another command prompt is already open.");

        idlePolls = 0;
    }

    private readonly record struct SurfaceTravel(ushort Food, int FoodCounter, ushort TransportIndex)
    {
        internal SurfaceTravel SpendTurn(int foodInterval) =>
            FoodCounter >= foodInterval
                ? this with { Food = (ushort)(Food - 1), FoodCounter = 1 }
                : this with { FoodCounter = FoodCounter + 1 };
    }
}
