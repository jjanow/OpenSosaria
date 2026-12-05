namespace OpenSosaria.Core;

public enum OverworldAction
{
    North,
    East,
    South,
    West,
    Wait
}

public enum OverworldOutcome
{
    Moved,
    Waited,
    MapBoundary,
    ImpassableTerrain,
    Occupied,
    Exited,
    Turned
}

/// <summary>A position, the number of completed turns and the caller's immutable player state.</summary>
public readonly record struct OverworldState<TPlayer>((int X, int Y) Position, long Turns, TPlayer Player);

/// <summary>Runs movement and turns on a supplied map using caller-provided rules.</summary>
public sealed class OverworldSession<TTerrain, TPlayer>
{
    private readonly Func<TTerrain, TPlayer, bool> canEnter;
    private readonly Func<OverworldState<TPlayer>, TTerrain, OverworldAction, TPlayer> advanceTurn;
    private readonly Func<OverworldState<TPlayer>, TTerrain, TPlayer>? advanceArrival;
    private readonly Func<(int X, int Y), TPlayer, bool>? isOccupied;
    private readonly Func<(int X, int Y), TPlayer, ((int X, int Y) Position, OverworldOutcome? Blocked)>? resolveMove;
    private readonly Func<(int X, int Y), OverworldState<TPlayer>, bool>? canExit;
    private readonly bool blockedMovementAdvancesTurn;

    /// <param name="map">The terrain grid. Terrain values should be immutable.</param>
    /// <param name="startingState">A position on the map, turn count and immutable player state.</param>
    /// <param name="canEnter">Checks the destination terrain against the current player state.</param>
    /// <param name="advanceTurn">Returns the next player state given the next position and turn number,
    /// current player state, terrain at the next position and action.</param>
    /// <param name="blockedMovementAdvancesTurn">Whether failed movement attempts spend a turn at the current position.</param>
    /// <param name="canExit">Checks whether a step beyond the grid may leave this session without taking a local turn.</param>
    /// <param name="advanceArrival">Processes an arrival turn. Defaults to the regular turn rule with the Wait action.</param>
    public OverworldSession(
        OverworldMap<TTerrain> map,
        OverworldState<TPlayer> startingState,
        Func<TTerrain, TPlayer, bool> canEnter,
        Func<OverworldState<TPlayer>, TTerrain, OverworldAction, TPlayer> advanceTurn,
        bool blockedMovementAdvancesTurn = false,
        Func<(int X, int Y), OverworldState<TPlayer>, bool>? canExit = null,
        Func<OverworldState<TPlayer>, TTerrain, TPlayer>? advanceArrival = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(canEnter);
        ArgumentNullException.ThrowIfNull(advanceTurn);
        ArgumentOutOfRangeException.ThrowIfNegative(startingState.Turns, nameof(startingState));
        if (!map.TryGetTerrain(startingState.Position, out _))
            throw new ArgumentException("The starting position must be on the map.", nameof(startingState));

        Map = map;
        State = startingState;
        this.canEnter = canEnter;
        this.advanceTurn = advanceTurn;
        this.advanceArrival = advanceArrival;
        this.blockedMovementAdvancesTurn = blockedMovementAdvancesTurn;
        this.canExit = canExit;
    }

    /// <summary>Runs the session with an additional occupancy check for passable destinations.</summary>
    public OverworldSession(
        OverworldMap<TTerrain> map,
        OverworldState<TPlayer> startingState,
        Func<TTerrain, TPlayer, bool> canEnter,
        Func<OverworldState<TPlayer>, TTerrain, OverworldAction, TPlayer> advanceTurn,
        Func<(int X, int Y), TPlayer, bool> isOccupied,
        bool blockedMovementAdvancesTurn = false,
        Func<(int X, int Y), OverworldState<TPlayer>, bool>? canExit = null,
        Func<OverworldState<TPlayer>, TTerrain, TPlayer>? advanceArrival = null)
        : this(map, startingState, canEnter, advanceTurn, blockedMovementAdvancesTurn, canExit, advanceArrival)
    {
        ArgumentNullException.ThrowIfNull(isOccupied);
        this.isOccupied = isOccupied;
    }

    public OverworldMap<TTerrain> Map { get; }
    public OverworldState<TPlayer> State { get; private set; }

    /// <summary>Supplies the final position and any blocker for a requested cardinal destination.</summary>
    public OverworldSession(
        OverworldMap<TTerrain> map,
        OverworldState<TPlayer> startingState,
        Func<OverworldState<TPlayer>, TTerrain, OverworldAction, TPlayer> advanceTurn,
        Func<(int X, int Y), TPlayer, ((int X, int Y) Position, OverworldOutcome? Blocked)> resolveMove,
        bool blockedMovementAdvancesTurn = false,
        Func<(int X, int Y), OverworldState<TPlayer>, bool>? canExit = null,
        Func<OverworldState<TPlayer>, TTerrain, TPlayer>? advanceArrival = null)
        : this(map, startingState, (_, _) => true, advanceTurn, blockedMovementAdvancesTurn, canExit, advanceArrival)
    {
        ArgumentNullException.ThrowIfNull(resolveMove);
        this.resolveMove = resolveMove;
    }

    /// <summary>Applies an action according to the session's movement and turn rules.</summary>
    public OverworldOutcome TakeAction(OverworldAction action)
    {
        if (action == OverworldAction.Wait)
        {
            TakeStationaryTurn(State.Player);
            return OverworldOutcome.Waited;
        }

        var (x, y) = State.Position;
        var destination = action switch
        {
            OverworldAction.North => (x, y - 1),
            OverworldAction.East => (x + 1, y),
            OverworldAction.South => (x, y + 1),
            OverworldAction.West => (x - 1, y),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        if (resolveMove is not null)
        {
            var move = resolveMove(destination, State.Player);
            if (move.Blocked is { } blocked)
                return BlockMovement(action, blocked);
            destination = move.Position;
        }

        if (!Map.TryGetTerrain(destination, out var terrain))
        {
            return canExit?.Invoke(destination, State) == true
                ? OverworldOutcome.Exited
                : BlockMovement(action, OverworldOutcome.MapBoundary);
        }

        if (!canEnter(terrain, State.Player))
            return BlockMovement(action, OverworldOutcome.ImpassableTerrain);
        if (isOccupied?.Invoke(destination, State.Player) == true)
            return BlockMovement(action, OverworldOutcome.Occupied);

        AdvanceTurn(State with { Position = destination }, terrain, action);
        return OverworldOutcome.Moved;
    }

    /// <summary>Spends a turn at the current position using the supplied player state and the Wait action.</summary>
    public void TakeStationaryTurn(TPlayer player)
    {
        Map.TryGetTerrain(State.Position, out var terrain);
        AdvanceTurn(State with { Player = player }, terrain!, OverworldAction.Wait);
    }

    /// <summary>Processes arrival at this session's current position using the completed turn count from the departing area.</summary>
    public void TakeArrivalTurn(long departureTurns, TPlayer player) =>
        TakeArrivalTurn(departureTurns, player, State.Position);

    /// <summary>Processes arrival at a caller-selected position on this map.</summary>
    public void TakeArrivalTurn(long departureTurns, TPlayer player, (int X, int Y) arrivalPosition)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(departureTurns, State.Turns);
        if (!Map.TryGetTerrain(arrivalPosition, out var terrain))
            throw new ArgumentOutOfRangeException(nameof(arrivalPosition), "The arrival position must be on the map.");

        AdvanceTurn(new(arrivalPosition, departureTurns, player), terrain, OverworldAction.Wait, advanceArrival);
    }

    private OverworldOutcome BlockMovement(OverworldAction action, OverworldOutcome outcome)
    {
        if (blockedMovementAdvancesTurn)
        {
            Map.TryGetTerrain(State.Position, out var terrain);
            AdvanceTurn(State, terrain!, action);
        }
        return outcome;
    }

    private void AdvanceTurn(OverworldState<TPlayer> next, TTerrain terrain, OverworldAction action,
        Func<OverworldState<TPlayer>, TTerrain, TPlayer>? arrivalRule = null)
    {
        next = next with { Turns = checked(next.Turns + 1) };
        var player = arrivalRule is null ? advanceTurn(next, terrain, action) : arrivalRule(next, terrain);
        State = next with { Player = player };
    }
}
