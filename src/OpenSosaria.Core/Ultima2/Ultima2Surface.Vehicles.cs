namespace OpenSosaria.Core;

public enum Ultima2Vehicle { OnFoot, Horse, Frigate, Plane, Rocket }

internal enum Ultima2VehicleMessage
{
    BoardHorse, BoardFrigate, BoardPlane, BoardWhat, AlreadyAboard, FrigateRefused, PlaneRefused,
    Xit, XitWhat, XitBlocked, FirePrompt, FireWhat, LaunchWhat, LaunchPlane, LaunchRefused,
    LandPlane, LandBlocked, FlightNorth, FlightSouth, FlightEast, FlightWest
}

internal sealed partial class Ultima2Surface
{
    private const byte FrigateTile = 0x48;
    private const byte PlaneTile = 0x4C;
    private const byte RocketTile = 0x50;
    private const int SkullKey = 9;
    private const int BrassButton = 11;
    private const int BlueTassel = 12;
    private (int X, int Y) flightHeading;

    public Ultima2Vehicle Vehicle { get; private set; }
    public bool IsFlying { get; private set; }

    private byte VehicleTile => Vehicle switch
    {
        Ultima2Vehicle.Horse => HorseTile,
        Ultima2Vehicle.Frigate => FrigateTile,
        Ultima2Vehicle.Plane => PlaneTile,
        Ultima2Vehicle.Rocket => RocketTile,
        _ => throw new InvalidOperationException("The player is on foot.")
    };

    private string? VehicleMessage(Ultima2VehicleMessage message) => vehicleText?.Invoke(message);

    private Ultima2SurfaceResult RefuseVehicleCommand(Ultima2VehicleMessage message)
    {
        LastDialogue = VehicleMessage(message);
        return Ultima2SurfaceResult.Blocked;
    }

    private Ultima2SurfaceResult Board(byte centerTile)
    {
        if (IsMounted)
            return RefuseVehicleCommand(Ultima2VehicleMessage.AlreadyAboard);

        var display = DisplayCode(centerTile);
        switch (display)
        {
            case HorseTile >> 1:
                Vehicle = Ultima2Vehicle.Horse;
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.BoardHorse);
                break;
            case FrigateTile >> 1:
                // The chosen DOS rule continues the ordinary world turn on refusal.
                if (items[BlueTassel] == 0)
                    return RefuseVehicleCommand(Ultima2VehicleMessage.FrigateRefused);
                Vehicle = Ultima2Vehicle.Frigate;
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.BoardFrigate);
                break;
            case PlaneTile >> 1:
                if (items[SkullKey] == 0)
                    return RefuseVehicleCommand(Ultima2VehicleMessage.PlaneRefused);
                Vehicle = Ultima2Vehicle.Plane;
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.BoardPlane);
                break;
            case RocketTile >> 1:
                if (items[Ankh] == 0)
                    return RefuseSpaceCommand(Ultima2SpaceMessage.BoardRefused);
                Vehicle = Ultima2Vehicle.Rocket;
                LastDialogue = SpaceMessage(Ultima2SpaceMessage.BoardRocket);
                break;
            default:
                return RefuseVehicleCommand(Ultima2VehicleMessage.BoardWhat);
        }

        Map.SetCell(X, Y, Vehicle == Ultima2Vehicle.Frigate ? WaterTile : GrassTile);
        return Ultima2SurfaceResult.Boarded;
    }

    private Ultima2SurfaceResult Dismount(byte centerTile)
    {
        if (!IsMounted)
            return RefuseVehicleCommand(Ultima2VehicleMessage.XitWhat);
        var display = DisplayCode(centerTile);
        if (display != (GrassTile >> 1) &&
            (Vehicle != Ultima2Vehicle.Frigate || display != (WaterTile >> 1)))
            return RefuseVehicleCommand(Ultima2VehicleMessage.XitBlocked);

        Map.SetCell(X, Y, VehicleTile);
        Vehicle = Ultima2Vehicle.OnFoot;
        LastDialogue = VehicleMessage(Ultima2VehicleMessage.Xit);
        return Ultima2SurfaceResult.Dismounted;
    }

    private Ultima2SurfaceResult LaunchPlane()
    {
        if (Vehicle != Ultima2Vehicle.Plane)
            return RefuseVehicleCommand(Ultima2VehicleMessage.LaunchWhat);
        if (items[BrassButton] == 0)
            return RefuseVehicleCommand(Ultima2VehicleMessage.LaunchRefused);

        IsFlying = true;
        flightHeading = (0, -1);
        LastDialogue = VehicleMessage(Ultima2VehicleMessage.LaunchPlane);
        return Ultima2SurfaceResult.Launched;
    }

    /// <summary>Advances one poll of the plane's flight input loop.</summary>
    public Ultima2SurfaceResult AdvanceFlight(Ultima2SurfaceCommand? command = null)
    {
        if (!IsFlying)
            throw new InvalidOperationException("The plane is on the ground.");

        LastDialogue = null;
        var center = Map.Cell(X, Y);
        if (command == Ultima2SurfaceCommand.LaunchLand && center == GrassTile)
        {
            IsFlying = false;
            LastDialogue = VehicleMessage(Ultima2VehicleMessage.LandPlane);
            UpdateWorld(center);
            return IsDead ? Ultima2SurfaceResult.Died : Ultima2SurfaceResult.Landed;
        }

        var result = Ultima2SurfaceResult.Flying;
        switch (command)
        {
            case Ultima2SurfaceCommand.North:
                flightHeading = (0, -1);
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.FlightNorth);
                break;
            case Ultima2SurfaceCommand.South:
                flightHeading = (0, 1);
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.FlightSouth);
                break;
            case Ultima2SurfaceCommand.East:
                flightHeading = (1, 0);
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.FlightEast);
                break;
            case Ultima2SurfaceCommand.West:
                flightHeading = (-1, 0);
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.FlightWest);
                break;
            case Ultima2SurfaceCommand.LaunchLand:
                LastDialogue = VehicleMessage(Ultima2VehicleMessage.LandBlocked);
                result = Ultima2SurfaceResult.LandingBlocked;
                report?.Invoke(Ultima2TurnEvent.CommandRefused);
                break;
        }

        (X, Y) = (Wrap(X + flightHeading.X), Wrap(Y + flightHeading.Y));
        if (Area != Ultima2EarthArea.Surface && (X == 0 || Y == 0))
        {
            IsFlying = false;
            result = LeaveSettlement();
            UpdateWorld(center);
            return IsDead ? Ultima2SurfaceResult.Died : result;
        }
        return result;
    }
}
