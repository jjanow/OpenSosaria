using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The Vitesse top view's star pulse, station lights and engine flame.</summary>
internal sealed partial class Ultima1Game
{
    private (int X, int Y)? iigsFlightSector;
    private long iigsFlightSectorStart;
    private long iigsFlameEnd;

    private bool IigsFlightAnimates => art.Iigs?.Flight is not null &&
        surface?.Session.Space is { Stage: Ultima1SpaceStage.Flight, View: Ultima1SpaceView.Top };

    /// <summary>Runs one input against the surface and updates the flame from the flight's response.</summary>
    private void IigsFlightInput(Action input)
    {
        var before = surface?.Session.Space is { Stage: Ultima1SpaceStage.Flight, View: Ultima1SpaceView.Top } flight
            ? flight.Ship.Fuel : (int?)null;
        input();
        if (before is not { } fuel || surface?.Session.Space is not { } after)
        {
            iigsFlameEnd = 0;
            return;
        }
        var command = surface.LastSpaceCommand;
        if (after.LastEvent == Ultima1SpaceEvent.Docked || after.Ship.Fuel == 0 ||
            command is Ultima1SpaceCommand.Down or Ultima1SpaceCommand.Left or Ultima1SpaceCommand.Right)
            iigsFlameEnd = 0;
        else if (command == Ultima1SpaceCommand.Up && after.Ship.Fuel < fuel)
            iigsFlameEnd = Ultima1IigsFlightAnimation.FlameEnd(iigsTick, iigsFlameEnd);
    }

    /// <summary>Advances the flight animations from <paramref name="before"/> to the current tick.</summary>
    private bool AdvanceIigsFlight(long before)
    {
        if (!IigsFlightAnimates)
            return false;
        var sector = surface!.Session.Space!.SectorPosition;
        if (iigsFlightSector != sector)
        {
            iigsFlightSector = sector;
            iigsFlightSectorStart = iigsTick;
            return true;
        }

        var changed = before < iigsFlameEnd && iigsTick >= iigsFlameEnd;
        var start = iigsFlightSectorStart;
        return changed ||
            Ultima1IigsFlightAnimation.StarPhase(before - start) != Ultima1IigsFlightAnimation.StarPhase(iigsTick - start) ||
            Ultima1IigsFlightAnimation.StationLit(before - start) != Ultima1IigsFlightAnimation.StationLit(iigsTick - start);
    }

    private int IigsStarPhase => IigsFlightAnimates ? Ultima1IigsFlightAnimation.StarPhase(iigsTick - iigsFlightSectorStart) : 0;

    private bool IigsStationLit => IigsFlightAnimates && Ultima1IigsFlightAnimation.StationLit(iigsTick - iigsFlightSectorStart);

    private bool IigsFlame(Ultima1SpaceFlight flight, Ultima1SpaceVessel vessel) =>
        iigsTick < iigsFlameEnd && IigsFlightAnimates && vessel.Position == flight.Ship.Position &&
        vessel.Ship == flight.Ship.Ship;
}
