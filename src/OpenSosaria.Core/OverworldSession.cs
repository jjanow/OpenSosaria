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
    ImpassableTerrain
}

/// <summary>A position, the number of completed turns and the caller's immutable player state.</summary>
public readonly record struct OverworldState<TPlayer>((int X, int Y) Position, long Turns, TPlayer Player);

/// <summary>Runs movement and turns on a supplied map using caller-provided rules.</summary>
public sealed class OverworldSession<TTerrain, TPlayer>
{
    private readonly Func<TTerrain, TPlayer, bool> canEnter;
    private readonly Func<OverworldState<TPlayer>, TTerrain, OverworldAction, TPlayer> advanceTurn;

    /// <param name="map">The terrain grid. Terrain values should be immutable.</param>
    /// <param name="startingState">A position on the map, turn count and immutable player state.</param>
    /// <param name="canEnter">Checks the destination terrain against the current player state.</param>
    /// <param name="advanceTurn">Returns the next player state given the next position and turn number,
    /// current player state, terrain at the next position and action.</param>
    public OverworldSession(
        OverworldMap<TTerrain> map,
        OverworldState<TPlayer> startingState,
        Func<TTerrain, TPlayer, bool> canEnter,
        Func<OverworldState<TPlayer>, TTerrain, OverworldAction, TPlayer> advanceTurn)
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
    }

    public OverworldMap<TTerrain> Map { get; }
    public OverworldState<TPlayer> State { get; private set; }

    /// <summary>Applies an action. A successful move or wait advances one turn.</summary>
    public OverworldOutcome TakeAction(OverworldAction action)
    {
        var (x, y) = State.Position;
        var destination = action switch
        {
            OverworldAction.North => (x, y - 1),
            OverworldAction.East => (x + 1, y),
            OverworldAction.South => (x, y + 1),
            OverworldAction.West => (x - 1, y),
            OverworldAction.Wait => (x, y),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        if (!Map.TryGetTerrain(destination, out var terrain))
            return OverworldOutcome.MapBoundary;

        if (action != OverworldAction.Wait && !canEnter(terrain, State.Player))
            return OverworldOutcome.ImpassableTerrain;

        var next = State with { Position = destination, Turns = checked(State.Turns + 1) };
        State = next with { Player = advanceTurn(next, terrain, action) };
        return action == OverworldAction.Wait ? OverworldOutcome.Waited : OverworldOutcome.Moved;
    }
}
