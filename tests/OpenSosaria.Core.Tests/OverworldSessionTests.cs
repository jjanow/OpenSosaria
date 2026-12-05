namespace OpenSosaria.Core.Tests;

public sealed class OverworldSessionTests
{
    private enum Terrain { Workshop, Gate, ChargingPad, Fence, Track }
    private readonly record struct Rover(int Charge, bool HasAccess);
    private readonly record struct YardTravel(bool Riding, char PlayerMarker, (int X, int Y)? ParkedCart);

    [Fact]
    public void TerrainUsesRectangularRowsAndOwnsItsTileBuffer()
    {
        Terrain[] tiles = [Terrain.Workshop, Terrain.Gate, Terrain.ChargingPad, Terrain.Fence, Terrain.Track, Terrain.Track];
        var map = new OverworldMap<Terrain>(3, 2, tiles);
        tiles[3] = Terrain.Track;

        Assert.Equal((3, 2), (map.Width, map.Height));
        Assert.True(map.TryGetTerrain((2, 0), out var chargingPad));
        Assert.Equal(Terrain.ChargingPad, chargingPad);
        Assert.True(map.TryGetTerrain((0, 1), out var fence));
        Assert.Equal(Terrain.Fence, fence);
        Assert.False(map.TryGetTerrain((3, 0), out _));
        Assert.False(map.TryGetTerrain((-1, 1), out _));
        Assert.False(map.TryGetTerrain((0, 2), out _));
        Assert.False(map.TryGetTerrain((1, -1), out _));
    }

    [Fact]
    public void StartAndResumePreserveCallerState()
    {
        var start = new OverworldState<Rover>((2, 1), 0, new(13, true));
        var fresh = Start(start);
        Assert.Equal(start, fresh.State);

        var checkpoint = start with { Turns = 18 };
        var resumed = Start(checkpoint);
        Assert.Equal(checkpoint, resumed.State);
        Assert.Equal(OverworldOutcome.Moved, resumed.TakeAction(OverworldAction.North));
        Assert.Equal(new OverworldState<Rover>((2, 0), 19, new(12, true)), resumed.State);
        Assert.Equal(start, fresh.State);
    }

    [Fact]
    public void MovementAndWaitApplyRulesToTheResultingTile()
    {
        var session = Start(new((0, 0), 0, new(8, true)));

        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.East));
        Assert.Equal(new OverworldState<Rover>((1, 0), 1, new(7, true)), session.State);
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.East));
        Assert.Equal(new OverworldState<Rover>((2, 0), 2, new(6, true)), session.State);
        Assert.Equal(OverworldOutcome.Waited, session.TakeAction(OverworldAction.Wait));
        Assert.Equal(new OverworldState<Rover>((2, 0), 3, new(10, true)), session.State);
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.South));
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.West));
        Assert.Equal(new OverworldState<Rover>((1, 1), 5, new(8, true)), session.State);
    }

    [Fact]
    public void RejectedActionsKeepTheWholeSnapshot()
    {
        var checkpoint = new OverworldState<Rover>((0, 0), 4, new(8, false));
        var session = Start(checkpoint);

        Assert.Equal(OverworldOutcome.MapBoundary, session.TakeAction(OverworldAction.North));
        Assert.Equal(OverworldOutcome.MapBoundary, session.TakeAction(OverworldAction.West));
        Assert.Equal(OverworldOutcome.ImpassableTerrain, session.TakeAction(OverworldAction.East));
        Assert.Equal(OverworldOutcome.ImpassableTerrain, session.TakeAction(OverworldAction.South));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.TakeAction((OverworldAction)123));
        Assert.Equal(checkpoint, session.State);
    }

    [Fact]
    public void StationaryTurnProcessesTheUpdatedStateBeforeTheNextMove()
    {
        var checkpoint = new OverworldState<Rover>((2, 0), 4, new(8, false));
        var session = Start(checkpoint);

        Assert.Equal(OverworldOutcome.ImpassableTerrain, session.TakeAction(OverworldAction.West));
        session.TakeStationaryTurn(new(15, true));

        Assert.Equal(new OverworldState<Rover>((2, 0), 5, new(19, true)), session.State);
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.West));
        Assert.Equal(new OverworldState<Rover>((1, 0), 6, new(18, true)), session.State);
    }

    [Fact]
    public void StationaryTurnKeepsThePreviousStateWhenTurnProcessingThrows()
    {
        var checkpoint = new OverworldState<Rover>((2, 0), 4, new(8, false));
        var replacement = new Rover(15, true);
        var session = new OverworldSession<Terrain, Rover>(Yard(), checkpoint, new((next, terrain, action) =>
        {
            Assert.Equal(checkpoint with { Turns = 5, Player = replacement }, next);
            Assert.Equal(Terrain.ChargingPad, terrain);
            Assert.Equal(OverworldAction.Wait, action);
            throw new InvalidOperationException();
        }) { CanEnter = CanEnter });

        Assert.Throws<InvalidOperationException>(() => session.TakeStationaryTurn(replacement));
        Assert.Equal(checkpoint, session.State);
    }

    [Fact]
    public void BoardingAndParkingCommitTravelMarkerAndCartTogether()
    {
        var pedestrian = new YardTravel(false, 'P', (0, 0));
        var rider = new YardTravel(true, 'R', null);
        var parked = pedestrian with { ParkedCart = (1, 0) };
        var seenOnTurn = new List<OverworldState<YardTravel>>();
        var failParking = true;
        var session = new OverworldSession<Terrain, YardTravel>(Yard(), new((0, 0), 0, pedestrian),
            new((next, _, action) =>
            {
                seenOnTurn.Add(next);
                if (action == OverworldAction.Wait && next.Player == parked && failParking)
                {
                    failParking = false;
                    throw new InvalidOperationException();
                }
                return next.Player;
            }) { CanEnter = (terrain, travel) => terrain != Terrain.Gate || travel.Riding });

        Assert.Equal(OverworldOutcome.ImpassableTerrain, session.TakeAction(OverworldAction.East));
        session.TakeStationaryTurn(rider);
        Assert.Equal(new OverworldState<YardTravel>((0, 0), 1, rider), session.State);
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.East));
        Assert.Throws<InvalidOperationException>(() => session.TakeStationaryTurn(parked));
        Assert.Equal(new OverworldState<YardTravel>((1, 0), 2, rider), session.State);

        session.TakeStationaryTurn(parked);

        Assert.Equal(new OverworldState<YardTravel>((1, 0), 3, parked), session.State);
        Assert.Equal(
            [new((0, 0), 1, rider), new((1, 0), 2, rider), new((1, 0), 3, parked), new((1, 0), 3, parked)],
            seenOnTurn);
    }

    [Fact]
    public void OccupancyChecksOnlyPassableDestinationsAndKeepsTheSnapshotByDefault()
    {
        var checkpoint = new OverworldState<Rover>((0, 0), 4, new(8, true));
        var checkedCells = new List<(int X, int Y)>();
        var session = new OverworldSession<Terrain, Rover>(Yard(), checkpoint, new(AdvanceTurn)
        {
            CanEnter = CanEnter,
            IsOccupied = (destination, rover) =>
            {
                Assert.Equal(checkpoint.Player, rover);
                checkedCells.Add(destination);
                return destination == (1, 0);
            }
        });

        Assert.Equal(OverworldOutcome.MapBoundary, session.TakeAction(OverworldAction.North));
        Assert.Equal(OverworldOutcome.ImpassableTerrain, session.TakeAction(OverworldAction.South));
        Assert.Equal(OverworldOutcome.Occupied, session.TakeAction(OverworldAction.East));
        Assert.Equal(checkpoint, session.State);
        Assert.Equal(OverworldOutcome.Waited, session.TakeAction(OverworldAction.Wait));
        Assert.Equal([(1, 0)], checkedCells);
    }

    [Fact]
    public void ABlockedTurnCanClearTheDestinationForTheNextMove()
    {
        var checkpoint = new OverworldState<bool>((0, 0), 0, true);
        var session = new OverworldSession<Terrain, bool>(Yard(), checkpoint, new((next, terrain, action) =>
            {
                Assert.Equal(OverworldAction.East, action);
                Assert.Equal(next.Player ? Terrain.Workshop : Terrain.Gate, terrain);
                return false;
            })
        {
            IsOccupied = (destination, gateOccupied) => destination == (1, 0) && gateOccupied,
            BlockedMovementAdvancesTurn = true
        });

        Assert.Equal(OverworldOutcome.Occupied, session.TakeAction(OverworldAction.East));
        Assert.Equal(new OverworldState<bool>((0, 0), 1, false), session.State);
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.East));
        Assert.Equal(new OverworldState<bool>((1, 0), 2, false), session.State);
    }

    [Fact]
    public void BoundaryExitTransfersStateWithoutRunningTheDepartingActorTurn()
    {
        var outsidePosition = (X: 2, Y: 0);
        var outsideBeforeEntry = new OverworldState<Rover>(outsidePosition, 5, new(8, true));
        var outside = Start(outsideBeforeEntry);
        var checkpoint = new OverworldState<bool>((0, 0), 6, true);
        var checkedExits = new List<(int X, int Y)>();
        var yard = new OverworldSession<Terrain, bool>(Yard(), checkpoint, new((next, _, _) => !next.Player)
        {
            IsOccupied = (destination, robotAtGate) => destination == (1, 0) && robotAtGate,
            BlockedMovementAdvancesTurn = true,
            CanExit = (destination, departure) =>
            {
                checkedExits.Add(destination);
                return destination == (-1, 0) && !departure.Player;
            }
        });

        Assert.Equal(OverworldOutcome.Occupied, yard.TakeAction(OverworldAction.East));
        Assert.Equal(new OverworldState<bool>((0, 0), 7, false), yard.State);
        Assert.Equal(OverworldOutcome.Moved, yard.TakeAction(OverworldAction.East));
        Assert.Equal(OverworldOutcome.MapBoundary, yard.TakeAction(OverworldAction.North));
        Assert.Equal(OverworldOutcome.Moved, yard.TakeAction(OverworldAction.West));
        Assert.Equal(OverworldOutcome.Waited, yard.TakeAction(OverworldAction.Wait));

        var departure = new OverworldState<bool>((0, 0), 11, false);
        Assert.Equal(OverworldOutcome.Exited, yard.TakeAction(OverworldAction.West));
        Assert.Equal(departure, yard.State);
        Assert.Equal([(1, -1), (-1, 0)], checkedExits);
        Assert.Equal(outsideBeforeEntry, outside.State);

        outside.TakeArrivalTurn(departure.Turns, outside.State.Player with { HasAccess = departure.Player });

        Assert.Equal(new OverworldState<Rover>(outsidePosition, 12, new(12, false)), outside.State);
        Assert.Equal(departure, yard.State);
    }

    [Fact]
    public void FailedArrivalLeavesTheDestinationReadyToRetry()
    {
        var suspended = new OverworldState<Rover>((2, 0), 5, new(8, false));
        var traveler = new Rover(15, true);
        var attempts = 0;
        var destination = new OverworldSession<Terrain, Rover>(Yard(), suspended, new((next, terrain, action) =>
        {
            Assert.Equal(new OverworldState<Rover>(suspended.Position, 12, traveler), next);
            Assert.Equal(Terrain.ChargingPad, terrain);
            Assert.Equal(OverworldAction.Wait, action);
            if (++attempts == 1)
                throw new InvalidOperationException();

            return AdvanceTurn(next, terrain, action);
        }) { CanEnter = CanEnter });

        Assert.Throws<ArgumentOutOfRangeException>(() => destination.TakeArrivalTurn(4, traveler));
        Assert.Throws<OverflowException>(() => destination.TakeArrivalTurn(long.MaxValue, traveler));
        Assert.Equal(0, attempts);
        Assert.Throws<InvalidOperationException>(() => destination.TakeArrivalTurn(11, traveler));
        Assert.Equal(suspended, destination.State);

        destination.TakeArrivalTurn(11, traveler);

        Assert.Equal(new OverworldState<Rover>(suspended.Position, 12, new(19, true)), destination.State);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public void AreaControllerDispatchesMovementAndReturnsToTheSuspendedArea()
    {
        var outsideBeforeEntry = new OverworldState<Rover>((2, 0), 5, new(8, true));
        var outside = Start(outsideBeforeEntry);
        var yard = new OverworldSession<Terrain, Rover>(Yard(), new((0, 0), 0, new(0, false)), new((next, _, action) =>
            new(next.Player.Charge - 1, next.Player.HasAccess || action == OverworldAction.East))
        {
            IsOccupied = (destination, rover) => destination == (1, 0) && !rover.HasAccess,
            BlockedMovementAdvancesTurn = true,
            CanExit = (destination, _) => destination == (-1, 0),
            AdvanceArrival = (next, _) => next.Player
        });
        var routes = 0;
        var areas = new OverworldAreaSession<Terrain, Rover>(outside, (source, action) =>
        {
            Assert.Same(yard, source);
            Assert.Equal(OverworldAction.West, action);
            routes++;
            return (outside, outside.State.Player with { Charge = source.State.Player.Charge });
        });

        areas.TravelTo(yard, yard.State.Player with { Charge = outside.State.Player.Charge });
        Assert.Same(yard, areas.ActiveArea);
        Assert.Equal(new OverworldState<Rover>((0, 0), 6, new(8, false)), yard.State);
        Assert.Equal(OverworldOutcome.Waited, areas.TakeAction(OverworldAction.Wait));
        Assert.Equal(new OverworldState<Rover>((0, 0), 7, new(7, false)), yard.State);
        Assert.Equal(OverworldOutcome.Occupied, areas.TakeAction(OverworldAction.East));
        Assert.Equal(OverworldOutcome.Moved, areas.TakeAction(OverworldAction.East));
        Assert.Equal(OverworldOutcome.MapBoundary, areas.TakeAction(OverworldAction.North));
        Assert.Equal(OverworldOutcome.Moved, areas.TakeAction(OverworldAction.West));
        Assert.Equal(0, routes);
        Assert.Equal(outsideBeforeEntry, outside.State);

        Assert.Equal(OverworldOutcome.Exited, areas.TakeAction(OverworldAction.West));

        Assert.Same(outside, areas.ActiveArea);
        Assert.Equal(new OverworldState<Rover>((0, 0), 11, new(3, true)), yard.State);
        Assert.Equal(new OverworldState<Rover>((2, 0), 12, new(7, true)), outside.State);
        Assert.Equal(1, routes);
        Assert.Equal(OverworldOutcome.Moved, areas.TakeAction(OverworldAction.South));
        Assert.Equal(new OverworldState<Rover>((2, 1), 13, new(6, true)), outside.State);
    }

    [Fact]
    public void AreaControllerCanRetryAfterRoutingOrArrivalFails()
    {
        var departure = new OverworldState<Rover>((0, 0), 9, new(8, true));
        var source = new OverworldSession<Terrain, Rover>(Yard(), departure,
            new((_, _, _) => throw new InvalidOperationException("Unexpected departure turn."))
        {
            CanEnter = CanEnter,
            CanExit = (position, _) => position == (-1, 0)
        });
        var suspended = new OverworldState<Rover>((2, 0), 4, new(3, true));
        var arrivals = 0;
        var destination = new OverworldSession<Terrain, Rover>(Yard(), suspended, new((next, terrain, action) =>
        {
            if (++arrivals == 1)
                throw new InvalidOperationException("Arrival failed.");
            return AdvanceTurn(next, terrain, action);
        }) { CanEnter = CanEnter });
        var routes = 0;
        var areas = new OverworldAreaSession<Terrain, Rover>(source, (area, _) =>
        {
            if (++routes == 1)
                throw new InvalidOperationException("Routing failed.");
            return (destination, area.State.Player);
        });

        Assert.Throws<ArgumentException>(() => areas.TravelTo(source, departure.Player));
        Assert.Equal("Routing failed.", Assert.Throws<InvalidOperationException>(
            () => areas.TakeAction(OverworldAction.West)).Message);
        Assert.Same(source, areas.ActiveArea);
        Assert.Equal(departure, source.State);
        Assert.Equal(suspended, destination.State);
        Assert.Equal(0, arrivals);

        Assert.Equal("Arrival failed.", Assert.Throws<InvalidOperationException>(
            () => areas.TakeAction(OverworldAction.West)).Message);
        Assert.Same(source, areas.ActiveArea);
        Assert.Equal(departure, source.State);
        Assert.Equal(suspended, destination.State);

        Assert.Equal(OverworldOutcome.Exited, areas.TakeAction(OverworldAction.West));
        Assert.Same(destination, areas.ActiveArea);
        Assert.Equal(departure, source.State);
        Assert.Equal(new OverworldState<Rover>((2, 0), 10, new(12, true)), destination.State);
        Assert.Equal(2, arrivals);
    }

    [Fact]
    public void AreaControllerCanResumeAtAnotherEntranceAndRetryFailedArrival()
    {
        var departure = new OverworldState<Rover>((0, 0), 9, new(12, true));
        var outside = Start(departure);
        var suspended = new OverworldState<Rover>((1, 1), 4, new(0, false));
        var arrivalPosition = (X: 2, Y: 0);
        var arrivalPlayer = suspended.Player with { Charge = departure.Player.Charge };
        var arrivals = 0;
        var yard = new OverworldSession<Terrain, Rover>(Yard(), suspended, new(AdvanceTurn)
        {
            CanEnter = CanEnter,
            AdvanceArrival = (next, terrain) =>
            {
                Assert.Equal(new OverworldState<Rover>(arrivalPosition, 10, arrivalPlayer), next);
                Assert.Equal(Terrain.ChargingPad, terrain);
                if (++arrivals == 1)
                    throw new InvalidOperationException("Arrival failed.");

                return next.Player with { Charge = next.Player.Charge + 2 };
            }
        });
        var areas = new OverworldAreaSession<Terrain, Rover>(outside,
            (_, _) => throw new InvalidOperationException("Unexpected boundary exit."));

        Assert.Throws<ArgumentOutOfRangeException>(() => areas.TravelTo(yard, arrivalPlayer, (3, 0)));
        Assert.Equal(0, arrivals);
        Assert.Throws<InvalidOperationException>(() => areas.TravelTo(yard, arrivalPlayer, arrivalPosition));
        Assert.Same(outside, areas.ActiveArea);
        Assert.Equal(departure, outside.State);
        Assert.Equal(suspended, yard.State);

        areas.TravelTo(yard, arrivalPlayer, arrivalPosition);

        Assert.Same(yard, areas.ActiveArea);
        Assert.Equal(new OverworldState<Rover>(arrivalPosition, 10, new(14, false)), yard.State);
        Assert.Equal(OverworldOutcome.Waited, areas.TakeAction(OverworldAction.Wait));
        Assert.Equal(new OverworldState<Rover>(arrivalPosition, 11, new(18, false)), yard.State);
        Assert.Equal(OverworldOutcome.ImpassableTerrain, areas.TakeAction(OverworldAction.West));
        Assert.Equal(departure, outside.State);
        Assert.Equal(2, arrivals);
    }

    [Fact]
    public void ExplicitMoveBlockerTakesPrecedenceOverBoundaryExit()
    {
        var checkpoint = new OverworldState<Rover>((0, 0), 4, new(8, true));
        var session = new OverworldSession<Terrain, Rover>(Yard(), checkpoint, new(AdvanceTurn)
        {
            ResolveMove = (destination, _) => (destination, OverworldOutcome.MapBoundary),
            CanExit = (_, _) => throw new InvalidOperationException()
        });

        Assert.Equal(OverworldOutcome.MapBoundary, session.TakeAction(OverworldAction.West));
        Assert.Equal(checkpoint, session.State);
    }

    [Fact]
    public void FailedTurnCanRetryFromTheSameSnapshot()
    {
        var checkpoint = new OverworldState<Rover>((0, 0), 4, new(8, true));
        var attempts = 0;
        var session = new OverworldSession<Terrain, Rover>(Yard(), checkpoint, new((next, terrain, action) =>
        {
            if (++attempts == 1)
                throw new InvalidOperationException();

            return AdvanceTurn(next, terrain, action);
        }) { CanEnter = CanEnter });

        Assert.Throws<InvalidOperationException>(() => session.TakeAction(OverworldAction.East));
        Assert.Equal(checkpoint, session.State);
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.East));
        Assert.Equal(new OverworldState<Rover>((1, 0), 5, new(7, true)), session.State);
    }

    [Fact]
    public void InvalidDimensionsAndStartingStatesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OverworldMap<Terrain>(0, 1, []));
        Assert.Throws<ArgumentException>(() => new OverworldMap<Terrain>(2, 2, [Terrain.Workshop]));
        Assert.Throws<ArgumentException>(() => Start(new((3, 0), 0, new(8, true))));
        Assert.Throws<ArgumentOutOfRangeException>(() => Start(new((0, 0), -1, new(8, true))));
    }

    private static OverworldMap<Terrain> Yard() =>
        new(3, 2, [Terrain.Workshop, Terrain.Gate, Terrain.ChargingPad, Terrain.Fence, Terrain.Track, Terrain.Track]);

    private static OverworldSession<Terrain, Rover> Start(OverworldState<Rover> state) =>
        new(Yard(), state, new(AdvanceTurn) { CanEnter = CanEnter });

    private static bool CanEnter(Terrain terrain, Rover rover) =>
        terrain != Terrain.Fence && (terrain != Terrain.Gate || rover.HasAccess);

    private static Rover AdvanceTurn(OverworldState<Rover> next, Terrain terrain, OverworldAction action) =>
        next.Player with
        {
            Charge = (action, terrain) switch
            {
                (OverworldAction.Wait, Terrain.ChargingPad) => next.Player.Charge + 4,
                (OverworldAction.Wait, _) => next.Player.Charge,
                _ => next.Player.Charge - 1
            }
        };
}
