using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Core;

/// <summary>What the player sees of the four continents, the places and the dungeons, for the map. See docs/automap.md.</summary>
public sealed partial class Ultima1Session
{
    /// <summary>How far the corridor is drawn: five cells in the DOS edition. The Vitesse edition draws all of it.</summary>
    public const int DosSight = 5, VitesseSight = Side;
    private const short InvisibleSeeker = 20;

    /// <summary>What tells one character from another in the same place of the roster.</summary>
    public string AutomapOwner => FormattableString.Invariant($"{Character.Name}/{Character.Seed}");

    /// <summary>Records what the view shows. It changes nothing in the game.</summary>
    /// <param name="sight">How many cells ahead a corridor is drawn.</param>
    public void Observe(Automap map, int sight = DosSight)
    {
        if (OverlayTransfer is not null || Space is not null || Mondain is not null)
        {
            map.LeaveMap();
            return;
        }
        // The picture of death takes the place of the view.
        if (!IsAlive)
            return;
        if (AreaEntry is Ultima1DungeonEntry dungeon)
            Observe(dungeon, map, sight);
        else if (CurrentSettlement is { } inside)
        {
            var place = new AutomapPlace($"place {AreaEntry!.Landmark.Id}", inside.Layout.Width, inside.Layout.Height, Look: 1);
            for (var i = 0; i < inside.Layout.Tiles.Length; i++)
                map.SeeTile(place, i % place.Width, i / place.Width, Ultima1Settlement.LooksLike(inside.Layout.Tiles[i]));
            map.Arrive(place, inside.Position.X, inside.Position.Y);
        }
        else
        {
            var land = new AutomapPlace("land", Map.Width, Map.Height);
            for (var row = -ViewportHeight / 2; row <= ViewportHeight / 2; row++)
                for (var column = -ViewportWidth / 2; column <= ViewportWidth / 2; column++)
                {
                    var cell = Wrap((Position.X + column, Position.Y + row));
                    TryGetGroundFrame(cell, out var ground);
                    map.SeeTile(land, cell.X, cell.Y, ground);
                }
            map.Arrive(land, Position.X, Position.Y);
        }
    }

    /// <summary>The corridor as docs/re/ultima1/dos-dungeon-view.md has it.</summary>
    internal static void Observe(Ultima1DungeonEntry dungeon, Automap map, int sight)
    {
        var place = new AutomapPlace($"dungeon {dungeon.Landmark.Id}/{dungeon.Depth}", Side, Side, Level: dungeon.Depth);
        ((int X, int Y) step, int facing) = dungeon.Facing switch
        {
            OverworldAction.North => ((0, -1), 0),
            OverworldAction.South => ((0, 1), 2),
            OverworldAction.West => ((-1, 0), 3),
            _ => ((1, 0), 1)
        };
        map.Arrive(place, dungeon.Position.X, dungeon.Position.Y, facing);
        var own = At(0);
        if (own.Geometry is Wall or ConcealedDoor)
        {
            map.Stand(place, dungeon.Position.X, dungeon.Position.Y);
            return;
        }
        var isInDoorway = own.Geometry == Doorway;
        if (isInDoorway && At(1).Geometry is (Wall or ConcealedDoor or Doorway))
        {
            SeeAhead(0, own);
            // From a doorway even another door before the party looks like a wall, so nothing of that one is told.
            if (At(1).Geometry != Doorway)
                SeeAhead(1, At(1));
            return;
        }
        for (var distance = 0; distance <= sight; distance++)
        {
            var cell = At(distance);
            // The farthest doorway is not drawn.
            if (distance == sight && cell.Geometry == Doorway)
                return;
            SeeAhead(distance, cell);
            if (distance > 0 && cell.Geometry is (Wall or ConcealedDoor or Doorway))
                return;
            if (distance < sight && (!isInDoorway || distance > 0))
            {
                SeeSide(distance, -1);
                SeeSide(distance, 1);
            }
            if (distance > 0 && IsSeenCreature(cell.CreatureIndex))
                return;
        }

        (int X, int Y) Place(int distance, int side) => (dungeon.Position.X + step.X * distance - step.Y * side, dungeon.Position.Y + step.Y * distance + step.X * side);

        Ultima1DungeonCell At(int distance, int side = 0) =>
            dungeon.Floor.TryGetTerrain(Place(distance, side), out var cell) ? cell : new(Wall, NoCreature, NoFixture, 0);

        void SeeSide(int distance, int side)
        {
            var (x, y) = Place(distance, side);
            switch (At(distance, side).Geometry)
            {
                case Wall or ConcealedDoor: map.See(place, x, y, AutomapCell.Wall); break;
                case Doorway: map.See(place, x, y, AutomapCell.Door); break;
                default: map.Glimpse(place, x, y); break;
            }
        }

        void SeeAhead(int distance, Ultima1DungeonCell cell)
        {
            var (x, y) = Place(distance, 0);
            // A cube looks like a wall, and a mimic like a chest.
            var looks = cell.CreatureIndex == GelatinousCube && distance > 0 ? AutomapCell.Wall : cell.Geometry switch
            {
                Wall or ConcealedDoor => AutomapCell.Wall,
                Doorway => AutomapCell.Door,
                DownLadder when distance < sight => AutomapCell.Floor | AutomapCell.LadderDown,
                UpLadder when distance < sight => AutomapCell.Floor | AutomapCell.LadderUp,
                ForceField when cell.CreatureIndex == NoCreature => AutomapCell.Floor | AutomapCell.Field,
                _ => AutomapCell.Floor
            };
            looks |= cell.Fixture switch
            {
                Coffin => AutomapCell.Coffin,
                Chest => AutomapCell.Chest,
                _ when cell.CreatureIndex == Mimic => AutomapCell.Chest,
                _ => AutomapCell.None
            };
            map.See(place, x, y, looks);
        }
    }

    private static bool IsSeenCreature(short creature) => creature != NoCreature && creature is not (GelatinousCube or Mimic or InvisibleSeeker);
}
