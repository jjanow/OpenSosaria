namespace OpenSosaria.Core;

public enum Ultima1Overlay
{
    Space,
    TimeMachine
}

/// <summary>The departure record shared with the selected DOS gameplay overlay.</summary>
public sealed record Ultima1OverlayTransfer(Ultima1Overlay Destination, Ultima1DosSave Character);

public sealed partial class Ultima1Session
{
    public Ultima1OverlayTransfer? OverlayTransfer { get; private set; }
    public Ultima1SpaceFlight? Space { get; private set; }
    public Ultima1MondainEncounter? Mondain { get; private set; }

    /// <summary>Resumes outdoor play from an overlay's returned INUSE.U1 record.</summary>
    public void ReturnToSurface(Ultima1DosSave character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (OverlayTransfer is null)
            throw new InvalidOperationException("No overlay has taken control of the session.");

        ValidateSurfaceTransport(character);
        var returnedObjects = character.LoadSurfaceObjects();
        var returnedTravel = LoadSurfaceTravel(Map, character);
        var returnedRandom = CreateSurfaceRandom(character, clock.GetLocalNow());

        Character = character;
        objects = returnedObjects;
        CountSurfaceObjects();
        session = returnedTravel;
        areas = new(session, ReturnFromSettlement);
        random = returnedRandom;
        Coin = character.Coin;
        Experience = character.Experience;
        idlePolls = 0;
        hostileAttacks.Clear();
        dungeonAttacks.Clear();
        OverlayTransfer = null;
        Space = null;
        Mondain = null;
        CheckForDeath(character.Food);
    }

    /// <summary>Applies the time machine overlay's defeat fields and starts outdoor resurrection.</summary>
    public void ReturnFromTimeMachineDefeat(Ultima1DosSave character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (OverlayTransfer?.Destination != Ultima1Overlay.TimeMachine)
            throw new InvalidOperationException("The time machine overlay is not active.");
        ReturnToSurface(character.WithOverlayDefeat());
    }

    private void DepartSurface(int objectIndex, int transport, Ultima1Overlay overlay)
    {
        var spaceRules = overlay == Ultima1Overlay.Space ? rules.LoadSpace?.Invoke() : null;
        var mondainRules = overlay == Ultima1Overlay.TimeMachine ? rules.LoadMondain?.Invoke() : null;
        objects[0] = objects[0] with { Frame = objects[objectIndex].Frame };
        objects.RemoveAt(objectIndex);
        var state = session.State;
        session = CreateTravelSession(Map, state with
        {
            Player = state.Player with { TransportIndex = (ushort)transport }
        });
        areas = new(session, ReturnFromSettlement);
        Character = CaptureCharacter();
        OverlayTransfer = new(overlay, Character);
        if (spaceRules is not null)
            Space = new(Character, spaceRules, RequireInventory(), clock, ReturnToSurface);
        if (mondainRules is not null)
            Mondain = new(Character, mondainRules, RequireInventory(), RequireText(), clock.GetLocalNow(),
                ReturnFromTimeMachineDefeat);
    }

    private void ValidateSurfaceTransport(Ultima1DosSave character)
    {
        if (character.TransportIndex >= rules.FoodIntervals.Length ||
            character.TransportIndex >= rules.PursuitThresholds.Length)
            throw new InvalidDataException("The surface transport index has no outdoor rules.");
    }

    private OverworldSession<byte, SurfaceTravel> LoadSurfaceTravel(OverworldMap<byte> map, Ultima1DosSave character) =>
        CreateTravelSession(map, new((character.SurfaceX, character.SurfaceY), character.SurfaceTurns,
            new(character.Food, 1, character.TransportIndex)));

    private static Ultima1Random CreateSurfaceRandom(Ultima1DosSave character, DateTimeOffset localTime) =>
        new(unchecked((ushort)(character.Seed + Ultima1DosSave.ClockSeed(localTime) % ClockSeedModulus)));

    private void CountSurfaceObjects()
    {
        hostileCount = 0;
        transportShopCount = 0;
        for (var i = 0; i < objects.Count; i++)
        {
            if ((short)objects[i].Frame >= Ultima1SurfaceFrame.FirstHostile)
                hostileCount++;
            if ((short)objects[i].Frame <= Ultima1SurfaceFrame.Shuttle)
                transportShopCount++;
        }
    }
}
