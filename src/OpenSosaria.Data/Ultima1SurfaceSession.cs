using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>Headless on-foot movement, food and slot saving over the imported DOS ground grid.</summary>
public sealed class Ultima1SurfaceSession
{
    private readonly OverworldSession<byte, FootTravel> session;
    private readonly Action<Ultima1DosSave> writeSlot;
    private IReadOnlyList<Ultima1DosSurfaceObject>? savedObjects;
    private bool moved;

    internal Ultima1SurfaceSession(OverworldMap<byte> map, Ultima1DosSave character, Action<Ultima1DosSave> writeSlot)
    {
        if (character.TransportIndex != 0)
            throw new NotSupportedException("Headless surface movement currently supports travel on foot.");

        Character = character;
        this.writeSlot = writeSlot;
        session = new(map,
            new((character.SurfaceX, character.SurfaceY), character.SurfaceTurns, new(character.Food, false)),
            (ground, _) => ground is not (0 or 3),
            (state, _, _) => state.Player.SpendTurn(),
            blockedMovementAdvancesTurn: true);
    }

    public Ultima1DosSave Character { get; }
    public OverworldMap<byte> Map => session.Map;
    public (int X, int Y) Position => session.State.Position;
    public uint Turns => unchecked((uint)session.State.Turns);
    public ushort Food => session.State.Player.Food;
    public bool IsAlive => unchecked((short)Character.HitPoints) > 0 && unchecked((short)Food) > 0;
    public bool HasQuit { get; private set; }
    public Exception? SaveError { get; private set; }

    public bool TryGetGroundFrame((int X, int Y) position, out byte frame)
    {
        if (!Map.TryGetTerrain(position, out var ground))
        {
            frame = 0;
            return false;
        }

        frame = (byte)(ground switch
        {
            <= 4 => ground,
            <= 6 => ground + 1,
            _ => ground + 2
        });
        return true;
    }

    /// <summary>Looks up the first object frame at a map cell, falling back to its ground frame.</summary>
    public bool TryGetSurfaceFrame((int X, int Y) position, out ushort frame)
    {
        if (!TryGetGroundFrame(position, out var ground))
        {
            frame = 0;
            return false;
        }

        var objects = savedObjects ??= Character.ReadSurfaceObjects();
        for (var index = 0; index < objects.Count; index++)
        {
            var item = objects[index];
            var objectPosition = index == 0 && moved ? Position : (item.X, item.Y);
            if (objectPosition == position)
            {
                frame = item.Frame;
                return true;
            }
        }

        frame = ground;
        return true;
    }

    public OverworldOutcome TakeAction(OverworldAction action)
    {
        RequireActive();
        var outcome = session.TakeAction(action);
        moved |= outcome == OverworldOutcome.Moved;
        return outcome;
    }

    /// <summary>Writes the current turn's state and quits when the write succeeds.</summary>
    public bool TrySaveAndQuit()
    {
        RequireActive();
        try
        {
            writeSlot(Character.WithSurfaceProgress(Position, Turns, Food, moved));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SaveError = exception;
            return false;
        }

        SaveError = null;
        HasQuit = true;
        return true;
    }

    private void RequireActive()
    {
        if (HasQuit || !IsAlive)
            throw new InvalidOperationException("The surface session has ended.");
    }

    private readonly record struct FootTravel(ushort Food, bool FoodDue)
    {
        internal FootTravel SpendTurn() => new(FoodDue ? (ushort)(Food - 1) : Food, !FoodDue);
    }
}
