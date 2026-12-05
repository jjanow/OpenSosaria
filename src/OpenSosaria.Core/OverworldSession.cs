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

/// <summary>The caller's movement and turn rules for an overworld session.</summary>
/// <param name="AdvanceTurn">Returns the next player state given the next position and turn number,
/// current player state, terrain at the next position and action.</param>
public sealed record OverworldRules<TTerrain, TPlayer>(
    Func<OverworldState<TPlayer>, TTerrain, OverworldAction, TPlayer> AdvanceTurn)
{
    /// <summary>Checks the destination terrain against the current player state. Null admits every terrain.</summary>
    public Func<TTerrain, TPlayer, bool>? CanEnter { get; init; }

    /// <summary>An additional occupancy check for passable destinations.</summary>
    public Func<(int X, int Y), TPlayer, bool>? IsOccupied { get; init; }

    /// <summary>Supplies the final position and any blocker for a requested cardinal destination.</summary>
    public Func<(int X, int Y), TPlayer, ((int X, int Y) Position, OverworldOutcome? Blocked)>? ResolveMove { get; init; }

    /// <summary>Checks whether a step beyond the grid may leave the session without taking a local turn.</summary>
    public Func<(int X, int Y), OverworldState<TPlayer>, bool>? CanExit { get; init; }

    /// <summary>Processes an arrival turn. Null uses <see cref="AdvanceTurn"/> with the Wait action.</summary>
    public Func<OverworldState<TPlayer>, TTerrain, TPlayer>? AdvanceArrival { get; init; }

    /// <summary>Whether failed movement attempts spend a turn at the current position.</summary>
    public bool BlockedMovementAdvancesTurn { get; init; }
}

/// <summary>Runs movement and turns on a supplied map using caller-provided rules.</summary>
public sealed class OverworldSession<TTerrain, TPlayer>
{
    private readonly OverworldRules<TTerrain, TPlayer> rules;

    /// <param name="map">The terrain grid. Terrain values should be immutable.</param>
    /// <param name="startingState">A position on the map, turn count and immutable player state.</param>
    /// <param name="rules">The movement and turn rules.</param>
    public OverworldSession(OverworldMap<TTerrain> map, OverworldState<TPlayer> startingState,
        OverworldRules<TTerrain, TPlayer> rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(rules.AdvanceTurn, nameof(rules));
        ArgumentOutOfRangeException.ThrowIfNegative(startingState.Turns, nameof(startingState));
        if (!map.TryGetTerrain(startingState.Position, out _))
            throw new ArgumentException("The starting position must be on the map.", nameof(startingState));

        Map = map;
        State = startingState;
        this.rules = rules;
    }

    public OverworldMap<TTerrain> Map { get; }
    public OverworldState<TPlayer> State { get; private set; }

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

        if (rules.ResolveMove is { } resolveMove)
        {
            var move = resolveMove(destination, State.Player);
            if (move.Blocked is { } blocked)
                return BlockMovement(action, blocked);
            destination = move.Position;
        }

        if (!Map.TryGetTerrain(destination, out var terrain))
        {
            return rules.CanExit?.Invoke(destination, State) == true
                ? OverworldOutcome.Exited
                : BlockMovement(action, OverworldOutcome.MapBoundary);
        }

        if (rules.CanEnter?.Invoke(terrain, State.Player) == false)
            return BlockMovement(action, OverworldOutcome.ImpassableTerrain);
        if (rules.IsOccupied?.Invoke(destination, State.Player) == true)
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

        AdvanceTurn(new(arrivalPosition, departureTurns, player), terrain, OverworldAction.Wait,
            rules.AdvanceArrival);
    }

    private OverworldOutcome BlockMovement(OverworldAction action, OverworldOutcome outcome)
    {
        if (rules.BlockedMovementAdvancesTurn)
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
        var player = arrivalRule is null ? rules.AdvanceTurn(next, terrain, action) : arrivalRule(next, terrain);
        State = next with { Player = player };
    }
}
