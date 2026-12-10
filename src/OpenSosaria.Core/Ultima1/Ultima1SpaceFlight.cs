namespace OpenSosaria.Core;

public enum Ultima1SpaceShip { Shuttle, LargeFighter, SmallFighter }
public enum Ultima1SpaceHeading { Left, Right, Up, Down }
public enum Ultima1SpaceView { Top, Front }
public enum Ultima1SpaceStage { LiftOff, Flight, SectorScan, Status, DockingFee, ShipChoice, Returned }

public enum Ultima1SpaceCommand
{
    Left, Right, Up, Down, Center, ChangeView, Fire, HyperJump, Scan, Status, ToggleSound,
    Speed1, Speed2, Speed3, Speed4, Speed5, Speed6, Speed7, Speed8
}

public enum Ultima1SpaceEvent
{
    None, NotEnoughFuel, Drifting, WrongView, Docked, WrongBerth, NoSpaceSuit, CannotPayDockingFee,
    EnemyShipsRemain, FatalViewCollision, SectorChanged, Missed, EnemyDestroyed, SpaceAce,
    ShieldHit, Collision, ShieldsDepleted, Incinerated, Landed, ViewBlockedAtBerth,
    /// <summary>A ship other than the shuttle burned up on reentry (SPACE 2731).</summary>
    ReentryBurned
}

/// <summary>Sounds of one flight step, in the order the DOS program makes them (docs/re/ultima1/dos-speaker.md).</summary>
/// <remarks>A front-view frame clicks at its start and end; an alien that shoots fires before its hit roll.
/// The jump to light speed draws all its frames in one command. Command cues follow these.</remarks>
public enum Ultima1SpaceSound { Frame, AlienFired, ShieldHit }

public readonly record struct Ultima1SpaceVessel(Ultima1SpaceShip Ship, Ultima1SpaceHeading Heading,
    (int X, int Y) Position, int Fuel, int Shields);

public sealed record Ultima1SpaceSector(int Column, int Row, int Enemies, (int X, int Y)? Star,
    (int X, int Y)? Station, bool HasHomePlanet, IReadOnlyList<Ultima1SpaceVessel> Vessels);

public readonly record struct Ultima1SpaceTarget((int X, int Y) Position, int Appearance);

/// <summary>One star frame's counts: stars erased at their last pixel, and stars moved and plotted.</summary>
public readonly record struct Ultima1StarFrame(int Erased, int Plotted);

/// <summary>Headless space travel over a chart generated from the departing character's seed.</summary>
public sealed partial class Ultima1SpaceFlight
{
    public const int SectorCount = 7;
    private const int ShipsPerSector = 4;
    private const int DockingFee = 500;
    private const int VacuumSafeArmour = 4;
    private const int JumpFuel = 100;
    private const int LaunchTicks = 18;
    private const int IdlePollLimit = 1500;
    private const int MaximumSpeed = 8;
    private const int FatalViewChangeSpeed = 7;
    private static readonly (int X, int Y) HomeSector = (3, 3);
    private static readonly (int X, int Y) HomePlanet = (60, 75);
    private static readonly (int X, int Y) Arrival = (260, 90);
    private static readonly (int X, int Y) ReticleCenter = (159, 79);

    private readonly Ultima1SpaceRules rules;
    private readonly Ultima1InventoryRules inventory;
    private readonly TimeProvider clock;
    private readonly Action<Ultima1DosSave> returnToSurface;
    private readonly Sector[,] sectors = new Sector[SectorCount, SectorCount];
    private readonly Ultima1Random random;
    private readonly (int X, int Y)[] stars = new (int X, int Y)[40];
    private readonly List<Ultima1SpaceSound> sounds = [];
    private Vessel player;
    private (int X, int Y) reticleStep;
    private int originalSpeed;
    private int liftOffTicks;
    private int idlePolls;
    private int enemyTimer;
    private Queue<Ultima1ZtatsPage>? ztatsPages;

    internal Ultima1SpaceFlight(Ultima1DosSave character, Ultima1SpaceRules rules,
        Ultima1InventoryRules inventory, TimeProvider clock, Action<Ultima1DosSave> returnToSurface)
    {
        Character = character;
        this.rules = rules;
        this.inventory = inventory;
        this.clock = clock;
        this.returnToSurface = returnToSurface;
        random = new(unchecked((ushort)((short)character.Seed * 3 / 2)));
        for (var x = 0; x < SectorCount; x++)
        {
            for (var y = 0; y < SectorCount; y++)
                sectors[x, y] = GenerateSector();
        }

        var home = CurrentSector;
        home.Enemies = 0;
        home.Star = (140, 70);
        home.Station = (200, 100);
        home.Vessels[0] = CreateDockedShip(home.Station.Value, Ultima1SpaceHeading.Down, Ultima1SpaceShip.SmallFighter);
        home.Vessels[1] = CreateDockedShip(home.Station.Value, Ultima1SpaceHeading.Left, Ultima1SpaceShip.LargeFighter);
        player = new(Ultima1SpaceShip.Shuttle, Ultima1SpaceHeading.Left, Arrival,
            (short)character.ShuttleFuel, (short)character.ShuttleShields);
        home.Vessels[2] = player;
    }

    public Ultima1DosSave Character { get; private set; }
    public Ultima1SpaceStage Stage { get; private set; }
    public Ultima1SpaceView View { get; private set; }
    public Ultima1SpaceEvent LastEvent { get; private set; }
    /// <summary>The event of the flight step that ran before the last key's command, or of the last poll.</summary>
    public Ultima1SpaceEvent StepEvent { get; private set; }
    /// <summary>The event of the last key's command, after its flight step; None for a poll.</summary>
    public Ultima1SpaceEvent CommandEvent { get; private set; }
    /// <summary>Whether the last poll reached the idle limit and dispatched Space, as the command loop (3ade) does.</summary>
    public bool IdleTimeout { get; private set; }
    /// <summary>The flight sounds of the last poll or key, before the command's own cues.</summary>
    public IReadOnlyList<Ultima1SpaceSound> LastSounds => sounds.ToArray();
    public (int X, int Y) SectorPosition { get; private set; } = HomeSector;
    public (int X, int Y) Drift { get; private set; }
    public (int X, int Y) Reticle { get; private set; } = ReticleCenter;
    public Ultima1SpaceTarget? Target { get; private set; }
    public (int X, int Y)? PlanetPosition => SectorPosition == HomeSector ? HomePlanet : null;
    public ReadOnlySpan<(int X, int Y)> StarOffsets => stars;
    /// <summary>The last star frame's work (1c2a): the stars whose last pixel was erased and those moved and
    /// plotted; the rest got new offsets. The DOS presentation times the front-view pass by it.</summary>
    public Ultima1StarFrame LastStarFrame { get; private set; } = new(Erased: 40, Plotted: 40);
    public int Speed { get; private set; } = 5;
    public int Countdown => Stage == Ultima1SpaceStage.LiftOff ? 10 - liftOffTicks / LaunchTicks : 0;
    public Ultima1SpaceVessel Ship => player.Snapshot();
    public Ultima1ZtatsPage? ZtatsPage => ztatsPages?.Peek();
    public bool IsSpaceAce => (short)Character.EnemyVesselsDestroyed >= 20;

    private Sector CurrentSector => sectors[SectorPosition.X, SectorPosition.Y];

    public Ultima1SpaceSector InspectSector(int column, int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, SectorCount);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, SectorCount);
        var sector = sectors[column, row];
        var vessels = sector.Vessels.OfType<Vessel>().Select(vessel => vessel.Snapshot()).ToArray();
        return new(column, row, sector.Enemies, sector.Star, sector.Station,
            (column, row) == HomeSector, Array.AsReadOnly(vessels));
    }

    public void AdvanceLiftOff(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        if (Stage != Ultima1SpaceStage.LiftOff)
            return;
        liftOffTicks += Math.Min(ticks, 10 * LaunchTicks - liftOffTicks);
        if (liftOffTicks == 10 * LaunchTicks)
            StartFlight();
    }

    /// <summary>Advances the current view once, as on a DOS keyboard poll with no input.</summary>
    public void Poll()
    {
        if (Stage != Ultima1SpaceStage.Flight)
            return;
        LastEvent = CommandEvent = Ultima1SpaceEvent.None;
        sounds.Clear();
        LastJump = null;
        StepFlight();
        StepEvent = LastEvent;
        IdleTimeout = false;
        if (Stage == Ultima1SpaceStage.Flight && ++idlePolls == IdlePollLimit)
        {
            IdleTimeout = true;
            CenterReticle();
            idlePolls = 0;
        }
    }

    /// <summary>Handles a key at the current prompt, advancing flight before dispatch in the main loop.</summary>
    public Ultima1SpaceEvent Press(Ultima1SpaceCommand command)
    {
        if (!Enum.IsDefined(command))
            throw new ArgumentOutOfRangeException(nameof(command));

        LastEvent = StepEvent = CommandEvent = Ultima1SpaceEvent.None;
        IdleTimeout = false;
        sounds.Clear();
        LastJump = null;
        switch (Stage)
        {
            case Ultima1SpaceStage.LiftOff:
                StartFlight();
                break;
            case Ultima1SpaceStage.Status when command != Ultima1SpaceCommand.Center:
                break;
            case Ultima1SpaceStage.Status when ztatsPages!.Count > 1:
                ztatsPages.Dequeue();
                break;
            case Ultima1SpaceStage.SectorScan or Ultima1SpaceStage.Status:
                ztatsPages = null;
                Stage = Ultima1SpaceStage.Flight;
                if (View == Ultima1SpaceView.Front)
                    SeedStars();
                break;
            case Ultima1SpaceStage.DockingFee:
                Stage = Ultima1SpaceStage.Flight;
                break;
            case Ultima1SpaceStage.ShipChoice:
                ChooseShip(command);
                break;
            case Ultima1SpaceStage.Flight:
                idlePolls = 0;
                StepFlight();
                StepEvent = LastEvent;
                if (Stage == Ultima1SpaceStage.Flight)
                {
                    LastEvent = Ultima1SpaceEvent.None;
                    Dispatch(command);
                    CommandEvent = LastEvent;
                    if (LastEvent == Ultima1SpaceEvent.None)
                        LastEvent = StepEvent;
                }
                break;
            case Ultima1SpaceStage.Returned:
                throw new InvalidOperationException("The flight has returned to the surface.");
        }
        return LastEvent;
    }

    /// <summary>
    /// Handles a key the command loop does not dispatch in flight: the flight steps and the idle count restarts
    /// before the refusal (3ade).
    /// </summary>
    public Ultima1SpaceEvent PressUnrecognized()
    {
        LastEvent = StepEvent = CommandEvent = Ultima1SpaceEvent.None;
        IdleTimeout = false;
        sounds.Clear();
        LastJump = null;
        if (Stage != Ultima1SpaceStage.Flight)
            return LastEvent;
        idlePolls = 0;
        StepFlight();
        StepEvent = LastEvent;
        return LastEvent;
    }

    private void StartFlight()
    {
        Stage = Ultima1SpaceStage.Flight;
        random.SetEncounterState(unchecked((ushort)(Character.Seed + Ultima1DosSave.ClockSeed(clock.GetLocalNow()))));
        SeedStars();
        CheckShields();
    }

    private void Dispatch(Ultima1SpaceCommand command)
    {
        switch (command)
        {
            case <= Ultima1SpaceCommand.Down:
                Steer((Ultima1SpaceHeading)command);
                break;
            case Ultima1SpaceCommand.Center:
                CenterReticle();
                break;
            case Ultima1SpaceCommand.ChangeView:
                ChangeView();
                break;
            case Ultima1SpaceCommand.Fire:
                Fire();
                break;
            case Ultima1SpaceCommand.HyperJump:
                Jump();
                break;
            case Ultima1SpaceCommand.Scan:
                Stage = Ultima1SpaceStage.SectorScan;
                break;
            case Ultima1SpaceCommand.Status:
                ztatsPages = inventory.Ztats(Character, Character.Coin, Character.Experience, Character.TransportIndex);
                Stage = Ultima1SpaceStage.Status;
                break;
            case Ultima1SpaceCommand.ToggleSound:
                Character = Character.WithSoundEnabled(!Character.SoundEnabled);
                break;
            case >= Ultima1SpaceCommand.Speed1:
                if (View == Ultima1SpaceView.Front)
                    ChangeSpeed(command - Ultima1SpaceCommand.Speed1 + 1);
                break;
        }
    }

    private void Steer(Ultima1SpaceHeading direction)
    {
        if (View == Ultima1SpaceView.Front)
        {
            if (SpendFuel(2))
            {
                var step = Step(direction);
                reticleStep = (step.X * 4, step.Y * 4);
            }
            return;
        }

        if (player.Fuel == 0)
        {
            LastEvent = Ultima1SpaceEvent.Drifting;
            return;
        }
        if (direction != Ultima1SpaceHeading.Down && AlignedBerth(player) is not null)
        {
            HitObstacle(reverseDrift: false);
            return;
        }

        var rotation = direction is Ultima1SpaceHeading.Left or Ultima1SpaceHeading.Right;
        player.Fuel = Math.Max(0, player.Fuel - (rotation ? 2 : 5));
        if (rotation)
            player.Heading = Rotate(player.Heading, clockwise: direction == Ultima1SpaceHeading.Right);
        else
        {
            var step = Step(player.Heading);
            var scale = direction == Ultima1SpaceHeading.Up ? 1 : -1;
            Drift = (Math.Clamp(Drift.X + step.X * scale, -9, 9), Math.Clamp(Drift.Y + step.Y * scale, -9, 9));
        }
    }

    private static Ultima1SpaceHeading Rotate(Ultima1SpaceHeading heading, bool clockwise) => (heading, clockwise) switch
    {
        (Ultima1SpaceHeading.Left, true) or (Ultima1SpaceHeading.Right, false) => Ultima1SpaceHeading.Up,
        (Ultima1SpaceHeading.Right, true) or (Ultima1SpaceHeading.Left, false) => Ultima1SpaceHeading.Down,
        (Ultima1SpaceHeading.Up, true) or (Ultima1SpaceHeading.Down, false) => Ultima1SpaceHeading.Right,
        _ => Ultima1SpaceHeading.Left
    };

    private void ChangeView()
    {
        if (View == Ultima1SpaceView.Top)
        {
            if (AlignedBerth(player) is not null)
                LastEvent = Ultima1SpaceEvent.ViewBlockedAtBerth;
            else if (player.Fuel == 0)
                LastEvent = Ultima1SpaceEvent.NotEnoughFuel;
            else
            {
                Speed = Math.Clamp((int)Math.Ceiling(Math.Sqrt(Drift.X * Drift.X + Drift.Y * Drift.Y)), 1, MaximumSpeed);
                if (Drift == (0, 0))
                    Drift = Step(player.Heading);
                originalSpeed = Speed;
                View = Ultima1SpaceView.Front;
                SeedStars();
            }
            return;
        }

        if (CurrentSector.Enemies > 0)
        {
            LastEvent = Ultima1SpaceEvent.EnemyShipsRemain;
            return;
        }
        if (Speed >= FatalViewChangeSpeed)
        {
            Return(Ultima1SpaceEvent.FatalViewCollision, Character.WithShuttleSupplies(0, 0).WithOverlayDefeat());
            return;
        }

        View = Ultima1SpaceView.Top;
        Drift = (RescaleDrift(Drift.X), RescaleDrift(Drift.Y));
        if (Drift == (0, 0))
            Drift = Step(player.Heading);
    }

    private int RescaleDrift(int component)
    {
        var scaled = unchecked((short)(component * (Speed * 1000 / originalSpeed)));
        var rounded = scaled % 100 > 49 ? unchecked((short)(scaled + 100)) : scaled;
        if (rounded % 1000 > 499)
            rounded = unchecked((short)(rounded + 1000));
        return Math.Min(rounded / 1000, 6);
    }

    private void ChangeSpeed(int speed)
    {
        if (SpendFuel(4 * Math.Abs(speed - Speed)))
            Speed = speed;
    }

    private void CenterReticle()
    {
        if (View != Ultima1SpaceView.Front)
            return;
        Reticle = ReticleCenter;
        reticleStep = default;
    }

    private bool SpendFuel(int cost)
    {
        if (player.Fuel < cost)
        {
            LastEvent = Ultima1SpaceEvent.NotEnoughFuel;
            return false;
        }
        player.Fuel -= cost;
        return true;
    }

    private void StepFlight()
    {
        if (View == Ultima1SpaceView.Front)
            StepCombat();
        else
            StepTopView();
    }

    private void Jump()
    {
        if (View != Ultima1SpaceView.Front)
        {
            LastEvent = Ultima1SpaceEvent.WrongView;
            return;
        }
        if (!SpendFuel(JumpFuel))
            return;

        var source = CurrentSector;
        AnimateJump();
        var step = Drift == (0, 0) ? Step(player.Heading) : (Math.Sign(Drift.X), Math.Sign(Drift.Y));
        SectorPosition = ((SectorPosition.X + step.Item1 + SectorCount) % SectorCount,
            (SectorPosition.Y + step.Item2 + SectorCount) % SectorCount);
        source.Vessels[Array.IndexOf(source.Vessels, player)] = null;
        CurrentSector.Vessels[Array.IndexOf(CurrentSector.Vessels, null)] = player;
        player.Position = Arrival;
        random.SetEncounterState(unchecked((ushort)(Ultima1DosSave.ClockSeed(clock.GetLocalNow()) + 1234)));
        Target = null;
        LastEvent = Ultima1SpaceEvent.SectorChanged;
    }

    private void CheckShields()
    {
        if (player.Shields != 0)
            return;
        Return(Ultima1SpaceEvent.ShieldsDepleted, Character.WithShuttleSupplies(0, 0).WithOverlayDefeat());
    }

    private void Return(Ultima1SpaceEvent outcome, Ultima1DosSave record)
    {
        returnToSurface(record);
        if (record.HitPoints == 0)
            (player.Fuel, player.Shields) = (0, 0);
        Character = record;
        Stage = Ultima1SpaceStage.Returned;
        LastEvent = outcome;
    }

    private static (int X, int Y) Step(Ultima1SpaceHeading heading) => heading switch
    {
        Ultima1SpaceHeading.Left => (-1, 0),
        Ultima1SpaceHeading.Right => (1, 0),
        Ultima1SpaceHeading.Up => (0, -1),
        Ultima1SpaceHeading.Down => (0, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(heading))
    };

    private sealed class Sector
    {
        internal int Enemies { get; set; }
        internal (int X, int Y)? Star { get; set; }
        internal (int X, int Y)? Station { get; set; }
        internal Vessel?[] Vessels { get; } = new Vessel?[ShipsPerSector];
    }

    private sealed class Vessel(Ultima1SpaceShip ship, Ultima1SpaceHeading heading, (int X, int Y) position,
        int fuel, int shields)
    {
        internal Ultima1SpaceShip Kind { get; } = ship;
        internal Ultima1SpaceHeading Heading { get; set; } = heading;
        internal (int X, int Y) Position { get; set; } = position;
        internal int Fuel { get; set; } = fuel;
        internal int Shields { get; set; } = shields;
        internal Ultima1SpaceVessel Snapshot() => new(Kind, Heading, Position, Fuel, Shields);
    }
}
