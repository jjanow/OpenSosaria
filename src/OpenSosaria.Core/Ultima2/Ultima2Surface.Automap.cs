namespace OpenSosaria.Core;

/// <summary>How far an edition of Ultima II shows its map and its corridors.</summary>
/// <param name="FirstRow">The first row of the Sierra DOS edition's view that it shows.</param>
/// <param name="CorridorCells">The cells of a corridor that it draws.</param>
/// <param name="LooksPastDoors">Whether the corridor goes on behind a door.</param>
public sealed record Ultima2Sight(int Columns, int FirstRow, int Rows, int CorridorCells, bool LooksPastDoors)
{
    public static Ultima2Sight Dos { get; } = new(Ultima2EndingFrame.ViewWidth, 0, Ultima2EndingFrame.ViewHeight, 7, false);
    public static Ultima2Sight Pc98 { get; } = new(19, 1, 9, 5, true);
}

/// <summary>What the player sees of the worlds, the places, and the towers and dungeons, for the map. See docs/automap.md.</summary>
internal sealed partial class Ultima2Surface
{
    /// <summary>What tells one character from another.</summary>
    internal string AutomapOwner => FormattableString.Invariant($"{playerName}/{race}/{Trade.Profession}");

    /// <summary>Records what the view shows. It changes nothing in the game.</summary>
    internal void Observe(Automap map, Ultima2Sight sight)
    {
        if (flight is not null || IsVictorious)
        {
            map.LeaveMap();
            return;
        }
        if (IsDead)
            return;
        var name = $"{Planet}/{World}/{Area}";
        if (InteriorMap is { } interior)
        {
            Observe(interior, name, map, sight);
            return;
        }
        var place = new AutomapPlace(name, Ultima2SurfaceMap.Width, Ultima2SurfaceMap.Width, Look: Planet);
        var view = (Ultima2SurfaceView)SurfaceView();
        for (var row = sight.FirstRow; row < sight.FirstRow + sight.Rows; row++)
            for (var column = 0; column < sight.Columns; column++)
            {
                if (view.IsOutside(column, row))
                    continue;
                map.SeeTile(place, Turn(X + column - Ultima2SurfaceView.CenterColumn), Turn(Y + row - Ultima2SurfaceView.CenterRow), view.GroundAt(column, row));
            }
        map.Arrive(place, X, Y);

        static int Turn(int cell) => cell & (Ultima2SurfaceMap.Width - 1);
    }

    /// <summary>The corridor as docs/re/ultima2/interiors.md has it. Without light there is none.</summary>
    private void Observe(Ultima2InteriorMap interior, string name, Automap map, Ultima2Sight sight)
    {
        var place = new AutomapPlace($"{name}/{Floor}", Ultima2InteriorMap.Width, Ultima2InteriorMap.Width, Level: Floor + 1);
        map.Arrive(place, X, Y, Facing switch
        {
            Ultima2InteriorDirection.North => 0,
            Ultima2InteriorDirection.East => 1,
            Ultima2InteriorDirection.South => 2,
            _ => 3
        });
        if (LightTurns == 0)
        {
            map.Stand(place, X, Y);
            return;
        }
        var (dx, dy) = Forward;
        for (var distance = 0; distance < sight.CorridorCells; distance++)
        {
            var (x, y) = (X + dx * distance, Y + dy * distance);
            if (!place.Contains(x, y))
                return;
            var cell = interior.Cell(Floor, x, y);
            if ((cell & Wall) != 0)
            {
                map.See(place, x, y, Solid(cell));
                if (!IsSeenDoor(cell) || distance != 0 && !sight.LooksPastDoors)
                    return;
                continue;
            }
            // A ladder up hides a chest in the same cell.
            map.See(place, x, y, AutomapCell.Floor | ((cell & DownLadder) != 0 ? AutomapCell.LadderDown : 0) |
                ((cell & UpLadder) != 0 ? AutomapCell.LadderUp : (cell & Chest) != 0 ? AutomapCell.Chest : 0));
            Side(x + dy, y - dx);
            Side(x - dy, y + dx);
        }

        void Side(int x, int y)
        {
            if (!place.Contains(x, y))
                return;
            var cell = interior.Cell(Floor, x, y);
            if ((cell & Wall) != 0)
                map.See(place, x, y, Solid(cell));
            else
                map.Glimpse(place, x, y);
        }

        // A wall that gives way looks like any other.
        static AutomapCell Solid(byte cell) => IsSeenDoor(cell) ? AutomapCell.Door : AutomapCell.Wall;
        static bool IsSeenDoor(byte cell) => (cell & (Wall | Chest | DownLadder)) == (Wall | Chest);
    }
}
