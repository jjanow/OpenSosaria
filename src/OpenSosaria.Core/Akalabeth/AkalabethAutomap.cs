namespace OpenSosaria.Core;

/// <summary>What the player sees of Akalabeth's land and dungeons, for the map. See docs/automap.md.</summary>
public static class AkalabethAutomap
{
    private const int Mimic = 8;
    private static readonly AutomapPlace land = new("land", AkalabethOverworld.Size, AkalabethOverworld.Size);

    /// <summary>What tells one game from another: the lucky number and the difficulty that made its world.</summary>
    public static string OwnerOf(AkalabethSurface surface) => surface.WorldName;

    /// <summary>
    /// Records what the view shows while the game waits for a command: nine cells of the land, or the corridor. Fights, shops and the castle leave the
    /// party where it was.
    /// </summary>
    public static void Observe(this AkalabethSurface surface, Automap map)
    {
        switch (surface.Step)
        {
            case AkalabethSurfaceStep.Command:
                var (x, y) = surface.Position;
                for (var row = y - 1; row <= y + 1; row++)
                    for (var column = x - 1; column <= x + 1; column++)
                        if (land.Contains(column, row))
                            map.SeeTile(land, column, row, (int)surface.World[column, row]);
                map.Arrive(land, x, y);
                break;
            case AkalabethSurfaceStep.DungeonCommand when surface.Dungeon is { Depth: > 0 } dungeon:
                Observe(dungeon, surface.Position, map);
                break;
        }
    }

    internal static void Observe(AkalabethDungeon dungeon, (int X, int Y) entrance, Automap map)
    {
        var place = new AutomapPlace($"dungeon {entrance.X},{entrance.Y}/{dungeon.Depth}", AkalabethDungeon.Size, AkalabethDungeon.Size, Level: dungeon.Depth);
        var ((x, y), (dx, dy)) = (dungeon.Position, dungeon.Facing);
        for (var distance = 0; place.Contains(x, y); distance++, x += dx, y += dy)
        {
            var tile = dungeon[x, y];
            var cell = Fixed(tile % 10);
            var isSolid = cell is AutomapCell.Wall or AutomapCell.Door;
            if (distance == 0)
                // The floor under the party shows its ladders and holes. A door is passed without being seen from within.
                cell = isSolid ? cell : cell & ~AutomapCell.Chest;
            else if (isSolid)
            {
                map.See(place, x, y, cell);
                break;
            }
            else if (tile / 10 == Mimic)
                cell |= AutomapCell.Chest;
            map.See(place, x, y, cell);
            Side(x + dy, y - dx);
            Side(x - dy, y + dx);
        }
        map.Arrive(place, dungeon.Position.X, dungeon.Position.Y, (dx, dy) switch { (0, -1) => 0, (1, 0) => 1, (0, 1) => 2, _ => 3 });

        void Side(int column, int row)
        {
            if (!place.Contains(column, row))
                return;
            if (Fixed(dungeon[column, row] % 10) is (AutomapCell.Wall or AutomapCell.Door) and var solid)
                map.See(place, column, row, solid);
            else
                map.Glimpse(place, column, row);
        }
    }

    /// <summary>A cell as it looks: a hidden passage as a wall, a trap as floor.</summary>
    private static AutomapCell Fixed(int tile) => tile switch
    {
        1 or 3 => AutomapCell.Wall,
        4 => AutomapCell.Door,
        5 => AutomapCell.Floor | AutomapCell.Chest,
        7 => AutomapCell.Floor | AutomapCell.LadderDown,
        8 => AutomapCell.Floor | AutomapCell.LadderUp,
        9 => AutomapCell.Floor | AutomapCell.HoleBelow,
        _ => AutomapCell.Floor
    };
}
