using OpenSosaria.Core;

namespace OpenSosaria.Data;

internal readonly record struct Ultima2DosTimeDoor(int X, int Y);
public readonly record struct Ultima2DosSoundEvent(Ultima2SoundCue Cue, int DialogueLength);
/// <summary>A DOS sound cue, or an event that the DOS edition leaves silent, in the order they happened.
/// <see cref="DialogueLength"/> is how much of the turn's reply was already printed.</summary>
/// <param name="DosOnly">Whether this belongs to the DOS edition alone. For its cues other editions use the event of
/// the same moment.</param>
/// <param name="Picture">What the DOS edition shows while the cue sounds.</param>
/// <param name="Offset">The square of a hit mark from the player's.</param>
/// <param name="View">The view that is drawn at this moment, if one is.</param>
public readonly record struct Ultima2DosTurnEvent(Ultima2SoundCue? Cue, Ultima2TurnEvent? Event, int DialogueLength,
    bool DosOnly = false, Ultima2EffectPicture Picture = Ultima2EffectPicture.Plain, (int X, int Y) Offset = default,
    IReadOnlyList<byte>? View = null);

/// <summary>Executes headless commands on and beneath the planetary surface from a Sierra DOS Play handoff.</summary>
public sealed class Ultima2DosSurfaceSession
{
    private const byte FirstDialogueSelector = 0x80;
    private readonly Ultima2DosStart start;
    private readonly Ultima2DosModule module;
    private readonly Ultima2Surface surface;
    private readonly Dictionary<int, Ultima2DosSavedMap> savedMaps;
    private readonly List<Ultima2DosTurnEvent> turnEvents = [];

    internal Ultima2DosSurfaceSession(Ultima2DosStart start, Ultima2DosModule module, byte randomSeed)
    {
        this.start = start;
        this.module = module;
        savedMaps = start.SavedMaps.ToDictionary(map => map.World);
        var player = start.Character;
        var supportedWorld = player.Planet switch
        {
            Ultima2Surface.Earth => player.World < Ultima2DosModule.EarthEraCount,
            >= 1 and <= Ultima2Surface.PlanetX => player.World == player.Planet,
            _ => false
        };
        if (player.IsEmpty || !supportedWorld || player.Area != 0 ||
            start.MapId != Ultima2DosMapId.ForPlayer(player.Planet, player.World, player.Area))
            throw new InvalidOperationException("Surface play needs an on-foot planetary player state.");
        if (player.X >= Ultima2SurfaceMap.Width || player.Y >= Ultima2SurfaceMap.Width ||
            player.ParkedRocketFlag != 0 && (player.ParkedRocketX >= Ultima2SurfaceMap.Width || player.ParkedRocketY >= Ultima2SurfaceMap.Width) ||
            ((player.Planet == Ultima2Surface.Earth || module.HasSpaceRules) && player.TimeDoorLocation is not (0 or 2 or 4 or 6)))
            throw new InvalidDataException("Invalid position, rocket position or time-door selector in the Player Disk.");
        if ((player.Planet == Ultima2Surface.Earth || module.HasSpaceRules) && !module.HasTimeDoors)
            throw new InvalidDataException("Re-import the Sierra DOS module to add the Earth time-door data.");

        var timeDoors = module.HasTimeDoors
            ? module.TimeDoors().Select(era => era.Select(door => (door.X, door.Y)).ToArray()).ToArray()
            : [];
        var random = new Ultima2DosRandom(randomSeed);
        var merchantText = module.MerchantText();
        var settlementText = module.SettlementText();
        var combatText = module.CombatText();
        var exchangeText = module.ExchangeText();
        var stealText = module.StealText();
        var endingText = module.EndingText();
        var vehicleText = module.VehicleText();
        var interiorText = module.InteriorText();
        var sharedText = module.SharedText();
        surface = new Ultima2Surface(player.World, player.X, player.Y, player.HitPoints, player.FoodHundredths,
            player.Armour, Enumerable.Range(0, 16).Select(player.ItemAmount).ToArray(), player.SpawnCounter,
            player.TimeDoorIndex, player.TimeDoorTicks, player.TimeDoorGround, LoadInitialMap, timeDoors, random.Next,
            player.TradeState(), merchantText is null ? null : merchantText.Message,
            planet: player.Planet, ringQuestFlag: player.RingQuestFlag, playerName: player.Name,
            settlementText: settlementText is null ? null : message => settlementText.GetValueOrDefault(message.ToString()), keys: player.Keys,
            combat: player.CombatState(), combatText: combatText is null ? null : combatText.Message,
            packedStamina: player.PackedAttribute(Ultima2Attribute.Stamina),
            packedWisdom: player.PackedAttribute(Ultima2Attribute.Wisdom),
            exchangeText: exchangeText is null ? null : message => exchangeText[message.ToString()],
            stealText: stealText is null ? null : message => stealText[message.ToString()],
            endingText: endingText is null ? null : message => endingText[message.ToString()],
            loadEndingMap: LoadEndingMap, race: player.Race,
            vehicleText: vehicleText is null ? null : message => vehicleText[message.ToString()],
            loadPlanetMap: LoadMap, spaceRules: module.SpaceRules(), parkedRocket: player.ParkedRocketFlag != 0,
            rocketX: player.ParkedRocketX, rocketY: player.ParkedRocketY,
            loadInterior: LoadInterior, readySpell: player.Spell,
            interiorText: interiorText is null ? null : interiorText.Message,
            spellName: interiorText is null ? null : interiorText.SpellName, packedHealth: player.PackedHealth,
            sharedText: sharedText is null ? null : sharedText.Message,
            writePlayerDisk: (state, includeMap) => PendingAutomaticSave = CaptureDiskWrite(state, includeMap),
            sound: cue => RecordEvent(cue, null), report: item => RecordEvent(null, item),
            dosSound: cue => RecordEvent(cue, null, dosOnly: true), eventText: sharedText is null ? null : sharedText.Message);
    }

    public (int X, int Y) Position => (surface.X, surface.Y);
    public int World => surface.World;
    public int Planet => surface.Planet;
    public Ultima2EarthArea Area => surface.Area;
    public int HitPoints => surface.HitPoints;
    public int FoodHundredths => surface.Food;
    public int Gold => surface.Trade.Gold;
    public int Experience => surface.Experience;
    public int Weapon => surface.Weapon;
    public int Armour => surface.Armour;
    public int Torches => surface.Torches;
    public int Tools => surface.Tools;
    public int Spell => surface.Spell;
    public Ultima2InteriorState? Interior => surface.Interior;
    public bool IsMounted => surface.IsMounted;
    public Ultima2Vehicle Vehicle => surface.Vehicle;
    public bool IsFlying => surface.IsFlying;
    public Ultima2SpaceState? Space => surface.Space;
    public IReadOnlyList<(int X, int Y)> Stars => surface.Stars;
    public IReadOnlyList<(int X, int Y)> SpacePixels => surface.SpacePixels;
    public IReadOnlyList<int> SpaceSpeakerDivisors => surface.SpaceSpeakerDivisors;
    public IReadOnlyList<Ultima2WarpFrame> TakeWarpFrames() => surface.TakeWarpFrames();
    public IReadOnlyList<byte> SurfaceView() => surface.SurfaceView();
    /// <summary>What tells this character's map from another's.</summary>
    public string AutomapOwner => surface.AutomapOwner;
    /// <summary>Records on the map what the view shows. It changes nothing in the game.</summary>
    public void Observe(Automap map, Ultima2Sight sight) => surface.Observe(map, sight);
    /// <summary>The view on the square of the last time door used, before the journey.</summary>
    public IReadOnlyList<byte>? DepartureView { get; private set; }

    private void RecordEvent(Ultima2SoundCue? cue, Ultima2TurnEvent? item, bool dosOnly = false)
    {
        IReadOnlyList<byte>? view = item is Ultima2TurnEvent.TimeDoor or Ultima2TurnEvent.Redraw ? surface.SurfaceView() : null;
        if (item == Ultima2TurnEvent.TimeDoor)
            DepartureView = view;
        turnEvents.Add(new(cue, item, surface.LastDialogue?.Length ?? 0,
            dosOnly || item is Ultima2TurnEvent.WorldTurn or Ultima2TurnEvent.Redraw,
            surface.EffectPicture, surface.EffectOffset, view));
    }

    /// <summary>Takes everything the last command reported, for presentations that sound more than the DOS edition.</summary>
    public IReadOnlyList<Ultima2DosTurnEvent> TakeTurnEvents()
    {
        var events = turnEvents.ToArray();
        turnEvents.Clear();
        return events;
    }

    /// <summary>Takes the DOS edition's own cues and drops the other events.</summary>
    public IReadOnlyList<Ultima2DosSoundEvent> TakeSoundEvents() => SoundEvents(TakeTurnEvents());

    public static IReadOnlyList<Ultima2DosSoundEvent> SoundEvents(IEnumerable<Ultima2DosTurnEvent> events) =>
        events.Where(item => item.Cue is not null)
            .Select(item => new Ultima2DosSoundEvent(item.Cue!.Value, item.DialogueLength)).ToArray();

    public IReadOnlyList<Ultima2SoundCue> TakeSoundCues() => TakeSoundEvents().Select(item => item.Cue).ToArray();
    /// <summary>Whether the original DOS quit/save command is available here.</summary>
    public bool CanSave => surface.CanSave;
    public bool IsDead => surface.IsDead;
    public bool IsVictorious => surface.IsVictorious;
    public Ultima2EndingFrame? Ending => surface.Ending;
    public Ultima2SurfaceStatus Status => surface.Status;
    /// <summary>The module's reply from the most recent step, or null when there was no reply.</summary>
    public string? LastDialogue => surface.LastDialogue;
    public bool IsActorDialogue => surface.IsActorDialogue;
    public Ultima2MerchantPrompt? MerchantPrompt => surface.MerchantPrompt;
    public Ultima2MerchantOutcome? LastMerchantOutcome => surface.LastMerchantOutcome;
    public Ultima2EquipmentPrompt? EquipmentPrompt => surface.EquipmentPrompt;
    public Ultima2OfferPrompt? OfferPrompt => surface.OfferPrompt;
    public Ultima2SharedPrompt? SharedPrompt => surface.SharedPrompt;
    public bool WaitingForDirection => surface.WaitingForDirection;
    public Ultima2SurfaceCommand? LastCommand => surface.LastCommand;
    public int NegateTurns => surface.NegateTurns;
    /// <summary>The latest automatic Player Disk write, captured before the next world turn.</summary>
    public Ultima2DosCampaignSave? PendingAutomaticSave { get; private set; }

    /// <summary>Clears the pending snapshot after the caller has persisted it.</summary>
    public void CompleteAutomaticSave() => PendingAutomaticSave = null;

    public Ultima2SurfaceResult Step(Ultima2SurfaceCommand command, ushort emptyDirectionPolls = 0) =>
        RunCommand(() => surface.Step(command, emptyDirectionPolls));

    public Ultima2SurfaceResult PressSharedKey(char key) => RunCommand(() => surface.PressSharedKey(key));

    /// <summary>Resumes play after the caller has saved the pending Quit snapshot.</summary>
    public Ultima2SurfaceResult CompleteSave()
    {
        var result = RunCommand(surface.CompleteSave);
        CompleteAutomaticSave();
        return result;
    }

    public IReadOnlyList<string> StatusLines() =>
        (module.SharedText() ?? throw new InvalidDataException("Re-import the module to add status text."))
        .StatusLines(start.Character.WithSurface(surface));

    /// <summary>Captures the Earth Player Disk state at the pending original Quit write.</summary>
    public Ultima2DosCampaignSave CaptureSave()
    {
        if (SharedPrompt != Ultima2SharedPrompt.Save)
            throw new InvalidOperationException("Use Quit on foot on Earth before capturing a campaign save.");
        return CaptureDiskWrite(surface, includeMap: true);
    }

    /// <summary>What Quit would save now, on foot on Earth. Nothing in the session changes, not even the maps it keeps for later saves.</summary>
    public Ultima2DosCampaignSave CaptureCopy()
    {
        if (!CanSave || SharedPrompt is not null || MerchantPrompt is not null)
            throw new InvalidOperationException("The game cannot be saved now.");
        return Ultima2DosCampaignSave.FromPlayer(start.Character.WithSurface(surface),
            [.. savedMaps.Values.Where(map => map.World != surface.World), CaptureMap(surface)]);
    }

    private static Ultima2DosSavedMap CaptureMap(Ultima2Surface state)
    {
        var actors = state.Map.Actors.Select(actor => new Ultima2DosActor(actor.X, actor.Y, actor.HitPoints,
            actor.Tile, actor.Ground, actor.Selector, actor.DeltaX, actor.DeltaY)).ToArray();
        return new(state.World, (byte[])state.Map.Cells.Clone(), actors);
    }

    private Ultima2DosCampaignSave CaptureDiskWrite(Ultima2Surface state, bool includeMap)
    {
        if (includeMap)
            savedMaps[state.World] = CaptureMap(state);
        return Ultima2DosCampaignSave.FromPlayer(start.Character.WithSurface(state), savedMaps.Values.ToArray());
    }

    /// <summary>Advances the airborne plane one poll with no new key.</summary>
    public Ultima2SurfaceResult AdvanceFlight() => RunCommand(() => surface.AdvanceFlight());

    /// <summary>Advances a rocket's space or landing poll with no input.</summary>
    public Ultima2SurfaceResult AdvanceSpace() => RunCommand(() => surface.AdvanceSpace());

    /// <summary>Enters a hyperspace digit, or acknowledges touchdown during a landing approach.</summary>
    public Ultima2SurfaceResult PressSpaceKey(char key) => RunCommand(() => surface.AdvanceSpace(key: key));

    /// <summary>Answers a pending shop prompt. Ordinary movement commands wait until the transaction ends.</summary>
    public Ultima2SurfaceResult PressMerchantKey(char key) => RunCommand(() => surface.PressMerchantKey(key));

    /// <summary>Answers a pending Ready, Wear or Magic prompt.</summary>
    public Ultima2SurfaceResult PressEquipmentKey(char key) => RunCommand(() => surface.PressEquipmentKey(key));

    /// <summary>Answers a pending Offer prompt with the amount in hundreds of gold.</summary>
    public Ultima2SurfaceResult PressOfferKey(char key) => RunCommand(() => surface.PressOfferKey(key));

    /// <summary>Advances the turn when a pending direction prompt reaches its input deadline.</summary>
    public Ultima2SurfaceResult ExpireDirection() => RunCommand(surface.ExpireDirection);

    private Ultima2SurfaceResult RunCommand(Func<Ultima2SurfaceResult> action)
    {
        turnEvents.Clear();
        return action();
    }

    /// <summary>Advances the victory presentation by one redraw or message/sound event.</summary>
    public Ultima2EndingFrame AdvanceEnding() => surface.AdvanceEnding();

    /// <summary>Copies the live map, actors and player fields. Snapshots when CanSave is false are for inspection.</summary>
    public Ultima2DosStart Snapshot()
    {
        if (surface.InteriorMap is { } interior)
        {
            var interiorActors = interior.Actors.Select(actor => new Ultima2DosActor(actor.X, actor.Y, actor.HitPoints,
                actor.Monster, actor.Floor, actor.Selector, actor.CandidateX, actor.CandidateY)).ToArray();
            return new Ultima2DosStart(start.Character.WithSurface(surface), MapId(Planet, World, Area),
                new Ultima2DosMap(Ultima2InteriorMap.Width, Ultima2InteriorMap.Width, Ultima2InteriorMap.Floors,
                    (byte[])interior.Cells.Clone()), interiorActors) { Module = module };
        }
        var map = surface.Map;
        var actors = map.Actors.Select(actor => new Ultima2DosActor(actor.X, actor.Y, actor.HitPoints,
            actor.Tile, actor.Ground, actor.Selector, actor.DeltaX, actor.DeltaY)).ToArray();
        return new Ultima2DosStart(start.Character.WithSurface(surface), MapId(Planet, World, Area),
            new Ultima2DosMap(Ultima2SurfaceMap.Width, Ultima2SurfaceMap.Width, 1, (byte[])map.Cells.Clone()),
            actors) { Module = module };
    }

    private Ultima2SurfaceMap LoadInitialMap(int world, Ultima2EarthArea area) =>
        ConvertMap(start.MapId, start.Map, start.Actors, area);

    private Ultima2SurfaceMap LoadMap(int planet, int world, Ultima2EarthArea area)
    {
        var id = MapId(planet, world, area);
        if (planet == Ultima2Surface.Earth && area == Ultima2EarthArea.Surface &&
            start.SavedMaps.FirstOrDefault(saved => saved.World == world) is { } saved)
            return ConvertMap(id, new Ultima2DosMap(Ultima2SurfaceMap.Width, Ultima2SurfaceMap.Width, 1,
                saved.Cells), saved.Actors, area);
        return ConvertMap(id, module.Map(id), module.Actors(id), area);
    }

    private Ultima2InteriorMap LoadInterior(int planet, int world, Ultima2EarthArea area)
    {
        var id = MapId(planet, world, area);
        var map = module.Map(id);
        var actors = module.Actors(id);
        if (actors.Any(actor => actor.IsOccupied && (actor.TileOrMonster > 7 ||
                !Ultima2InteriorMap.Contains(actor.GroundOrFloor, actor.X, actor.Y))))
            throw new InvalidDataException("An interior monster is outside the map or has an invalid ID.");
        return new((byte[])map.Cells.Clone(), actors.Select(actor => new Ultima2InteriorActor(
            actor.X, actor.Y, actor.HitPoints, actor.TileOrMonster, actor.GroundOrFloor, actor.Selector,
            actor.DeltaOrCandidateX, actor.DeltaOrCandidateY)).ToArray());
    }

    private Ultima2SurfaceMap ConvertMap(Ultima2DosMapId id, Ultima2DosMap map,
        IReadOnlyList<Ultima2DosActor> actors, Ultima2EarthArea area)
    {
        if (actors.Any(actor => actor.IsOccupied &&
                (actor.X >= Ultima2SurfaceMap.Width || actor.Y >= Ultima2SurfaceMap.Width)))
            throw new InvalidDataException("A surface or settlement actor is outside the map.");
        var dialogue = area == Ultima2EarthArea.Surface ? null : module.Dialogue(id);
        return new Ultima2SurfaceMap((byte[])map.Cells.Clone(), actors.Select(actor => new Ultima2SurfaceActor(
            actor.X, actor.Y, actor.HitPoints, actor.TileOrMonster, actor.GroundOrFloor, actor.Selector,
            actor.DeltaOrCandidateX, actor.DeltaOrCandidateY,
            dialogue?.Line(actor.Selector - FirstDialogueSelector))).ToArray());
    }

    private static Ultima2DosMapId MapId(int planet, int world, Ultima2EarthArea area) =>
        Ultima2DosMapId.ForPlayer(planet, world, (int)area);

    private byte[] LoadEndingMap()
    {
        var id = Ultima2DosMapId.ForPlayer(Ultima2Surface.Earth, Ultima2Surface.EndingWorld, 0);
        if (id == start.MapId)
            return start.Map.Cells;
        return start.SavedMaps.FirstOrDefault(map => map.World == Ultima2Surface.EndingWorld)?.Cells ??
            module.Map(id).Cells;
    }
}
