namespace OpenSosaria.Core;

internal sealed partial class Ultima2Surface
{
    private const int Ankh = 7;
    private const int TriLithium = 15;
    private const int FirstSpaceArmour = 5;
    private const int EarthArrivalWorld = 4;
    private Ultima2SpaceFlight? flight;

    public bool ParkedRocket { get; private set; } = parkedRocket;
    public int RocketX { get; private set; } = rocketX;
    public int RocketY { get; private set; } = rocketY;
    public Ultima2SpaceState? Space => flight is null ? null : new(flight.Phase, flight.Coordinates,
        flight.OrbitPlanet, items[TriLithium], flight.DigitsEntered, flight.ViewCenter, flight.OffCourse);
    public IReadOnlyList<(int X, int Y)> Stars => flight?.Stars ?? [];
    public IReadOnlyList<(int X, int Y)> SpacePixels => flight?.LitPixels ?? [];
    public IReadOnlyList<int> SpaceSpeakerDivisors => flight?.SpeakerDivisors ?? [];
    public IReadOnlyList<Ultima2WarpFrame> TakeWarpFrames() => flight?.TakeWarpFrames() ?? [];

    private static Ultima2SurfaceMap PrepareSurfaceMap(Ultima2SurfaceMap map, bool parked, int x, int y)
    {
        if (parked)
            map.SetCell(x, y, RocketTile);
        return map;
    }

    private string? SpaceMessage(Ultima2SpaceMessage message) => spaceRules?.Message(message);

    private Ultima2SurfaceResult RefuseSpaceCommand(Ultima2SpaceMessage message)
    {
        LastDialogue = SpaceMessage(message);
        return Ultima2SurfaceResult.Blocked;
    }

    private Ultima2SurfaceResult LaunchRocket()
    {
        if (items[TriLithium] == 0)
            return RefuseSpaceCommand(Ultima2SpaceMessage.LaunchRefused);
        if (spaceRules is null)
            throw new InvalidOperationException("Re-import the Sierra DOS module to add the space travel data.");

        if (Planet == Earth && Area == Ultima2EarthArea.Surface)
        {
            RecordRocketPosition();
            WriteEarthPlayerDisk(includeMap: true);
        }
        items[TriLithium]--;
        flight = new Ultima2SpaceFlight(spaceRules.Planets[Planet], random);
        LastDialogue = SpaceMessage(Ultima2SpaceMessage.LaunchRocket);
        flight.Warp(items[TriLithium], initialLaunch: true);
        ResolveOrbit(afterWarp: true);
        if (!IsDead && Armour < FirstSpaceArmour)
        {
            LastDialogue += SpaceMessage(Ultima2SpaceMessage.Exploded);
            Die();
        }
        return IsDead ? Ultima2SurfaceResult.Died : Ultima2SurfaceResult.Launched;
    }

    public Ultima2SurfaceResult AdvanceSpace(Ultima2SurfaceCommand? command = null, char? key = null)
    {
        if (flight is null || IsDead)
            throw new InvalidOperationException("The player is not flying a rocket.");

        LastDialogue = null;
        if (flight.Phase == Ultima2SpacePhase.Landing)
            return AdvanceLanding(command is not null || key is not null);

        flight.Poll();
        if (flight.Phase == Ultima2SpacePhase.HyperspaceInput)
        {
            if (key is >= '0' and <= '9')
                return EnterSpaceDigit(key.Value - '0');
            return Ultima2SurfaceResult.AwaitingCoordinates;
        }

        switch (command)
        {
            case Ultima2SurfaceCommand.Hyperspace:
                if (items[TriLithium] == 0)
                    return RefuseSpaceCommand(Ultima2SpaceMessage.NoFuel);
                items[TriLithium]--;
                flight.BeginCoordinates();
                LastDialogue = SpaceMessage(Ultima2SpaceMessage.Xeno);
                return Ultima2SurfaceResult.AwaitingCoordinates;
            case Ultima2SurfaceCommand.LaunchLand:
                flight.ResetHeading();
                return RequestLanding();
            case Ultima2SurfaceCommand.North:
            case Ultima2SurfaceCommand.South:
            case Ultima2SurfaceCommand.East:
            case Ultima2SurfaceCommand.West:
                flight.Steer(command.Value);
                LastDialogue = SpaceMessage(command.Value switch
                {
                    Ultima2SurfaceCommand.North => Ultima2SpaceMessage.Climb,
                    Ultima2SurfaceCommand.South => Ultima2SpaceMessage.Dive,
                    Ultima2SurfaceCommand.East => Ultima2SpaceMessage.Right,
                    _ => Ultima2SpaceMessage.Left
                });
                break;
            default:
                if (command is not null || key is not null)
                    flight.ResetHeading();
                break;
        }
        return Ultima2SurfaceResult.Flying;
    }

    private Ultima2SurfaceResult EnterSpaceDigit(int digit)
    {
        flight!.EnterDigit(digit);
        if (flight.DigitsEntered < 3)
        {
            LastDialogue = SpaceMessage(flight.DigitsEntered == 1 ? Ultima2SpaceMessage.Yako : Ultima2SpaceMessage.Zabo);
            return Ultima2SurfaceResult.AwaitingCoordinates;
        }
        flight.Warp(items[TriLithium], initialLaunch: false);
        LastDialogue = SpaceMessage(Ultima2SpaceMessage.Warp);
        ResolveOrbit(afterWarp: true);
        return IsDead ? Ultima2SurfaceResult.Died : Ultima2SurfaceResult.Warped;
    }

    private void ResolveOrbit(bool afterWarp)
    {
        var current = flight!;
        if (afterWarp && current.OffCourse)
            LastDialogue += SpaceMessage(Ultima2SpaceMessage.OffCourse);
        if (current.Coordinates == new Ultima2SpaceCoordinates(4, 4, 4))
        {
            LastDialogue += SpaceMessage(Ultima2SpaceMessage.Sun);
            Die();
            return;
        }
        var destination = Array.LastIndexOf(spaceRules!.Planets, current.Coordinates);
        current.OrbitPlanet = destination < 0 ? Ultima2SpaceFlight.DeepSpace : destination;
        LastDialogue += destination < 0 ? SpaceMessage(Ultima2SpaceMessage.DeepSpace)
            : SpaceMessage(Ultima2SpaceMessage.Orbit) + spaceRules.PlanetNames[destination];
    }

    private Ultima2SurfaceResult RequestLanding()
    {
        LastDialogue = SpaceMessage(Ultima2SpaceMessage.LandingRequested);
        ResolveOrbit(afterWarp: false);
        if (flight!.OrbitPlanet == Ultima2SpaceFlight.DeepSpace)
        {
            LastDialogue += SpaceMessage(Ultima2SpaceMessage.LandingDenied);
            return Ultima2SurfaceResult.LandingBlocked;
        }

        var destination = flight.OrbitPlanet;
        var destinationWorld = destination == Earth ? EarthArrivalWorld : destination;
        if (destination != Earth || !maps.ContainsKey((destination, destinationWorld)))
            maps[(destination, destinationWorld)] = LoadArea(destination, destinationWorld, Ultima2EarthArea.Surface);
        Planet = destination;
        World = destinationWorld;
        settlement = null;
        Area = Ultima2EarthArea.Surface;
        (X, Y) = (0, 0);
        flight.Phase = Ultima2SpacePhase.Landing;
        LastDialogue += SpaceMessage(Ultima2SpaceMessage.LandingApproach);
        return Ultima2SurfaceResult.LandingApproach;
    }

    private Ultima2SurfaceResult AdvanceLanding(bool touchDown)
    {
        Y = Wrap(Y + 2);
        if (Y % 8 == 0)
            X = Wrap(X + 1);
        if (!touchDown)
            return Ultima2SurfaceResult.LandingApproach;

        var tile = Map.Cell(X, Y);
        flight = null;
        if ((tile & 0x7F) != GrassTile)
        {
            Die();
            return Ultima2SurfaceResult.Died;
        }
        if (Planet == Earth)
            ParkedRocket = false;
        else
            RecordRocketPosition();
        UpdateWorld(tile);
        return IsDead ? Ultima2SurfaceResult.Died : Ultima2SurfaceResult.Landed;
    }

    private void RecordRocketPosition()
    {
        ParkedRocket = true;
        (RocketX, RocketY) = (X, Y);
    }
}
