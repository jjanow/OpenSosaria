namespace OpenSosaria.Core;

/// <summary>Dispatches actions to the active area and runs arrival turns when changing areas.</summary>
public sealed class OverworldAreaSession<TTerrain, TPlayer>
{
    private readonly Func<OverworldSession<TTerrain, TPlayer>, OverworldAction,
        (OverworldSession<TTerrain, TPlayer> Destination, TPlayer Player)> routeExit;

    public OverworldAreaSession(OverworldSession<TTerrain, TPlayer> initialArea,
        Func<OverworldSession<TTerrain, TPlayer>, OverworldAction,
            (OverworldSession<TTerrain, TPlayer> Destination, TPlayer Player)> routeExit)
    {
        ArgumentNullException.ThrowIfNull(initialArea);
        ArgumentNullException.ThrowIfNull(routeExit);
        ActiveArea = initialArea;
        this.routeExit = routeExit;
    }

    public OverworldSession<TTerrain, TPlayer> ActiveArea { get; private set; }

    public OverworldOutcome TakeAction(OverworldAction action)
    {
        var outcome = ActiveArea.TakeAction(action);
        if (outcome == OverworldOutcome.Exited)
        {
            var (destination, player) = routeExit(ActiveArea, action);
            TravelTo(destination, player);
        }

        return outcome;
    }

    /// <summary>Applies transferred state on arrival and switches areas after that turn completes.</summary>
    public void TravelTo(OverworldSession<TTerrain, TPlayer> destination, TPlayer player) =>
        TravelTo(destination, player, null);

    /// <summary>Travels to the given position, or resumes the destination's saved position when null.</summary>
    public void TravelTo(OverworldSession<TTerrain, TPlayer> destination, TPlayer player,
        (int X, int Y)? arrivalPosition)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (destination == ActiveArea)
            throw new ArgumentException("The destination must be a different area.", nameof(destination));

        destination.TakeArrivalTurn(ActiveArea.State.Turns, player, arrivalPosition ?? destination.State.Position);
        ActiveArea = destination;
    }
}
