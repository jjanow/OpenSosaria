namespace OpenSosaria.Core;

/// <summary>What the player sees, for the map. See docs/automap.md.</summary>
public sealed partial class Ultima4Session
{
    private const int BritanniaSide = 256;

    /// <summary>The map of what is seen, or null when the player does without. It changes nothing in the game.</summary>
    public Automap? Automap { get; private set; }

    /// <summary>Takes a map to record on from here on, with what was kept beside the saved game, or none.</summary>
    public void UseAutomap(Automap? map)
    {
        Automap = map;
        LoadAutomap();
    }

    internal static string AutomapOwner(Ultima4Party party) => party.Members[0].Name;
    private void LoadAutomap() => Automap?.Load("", [AutomapOwner(Party)], Party.Moves);
    private void SaveAutomap() => Automap?.Save("", [AutomapOwner(Party)], Party.Moves);
    /// <summary>The map of this moment for a copy of the saved game (<see cref="SaveCopy"/>), or null without one.</summary>
    public byte[]? CopyAutomap() => Automap?.Copy("", [AutomapOwner(Party)], Party.Moves);

    /// <summary>The file of the towne or castle floor the party is in, which names its map.</summary>
    private string placeFile = "";

    /// <summary>The view around the party has been built, and what is out of sight is black.</summary>
    private void ObserveView()
    {
        if (Automap is null || Scene is not (Ultima4Scene.Outdoors or Ultima4Scene.Building))
            return;
        var isOutdoors = Scene == Ultima4Scene.Outdoors;
        var place = isOutdoors ? new AutomapPlace("britannia", BritanniaSide, BritanniaSide) : new(placeFile, MapSize, MapSize);
        for (var row = 0; row < ViewSize; row++)
            for (var column = 0; column < ViewSize; column++)
            {
                if (Shown[row * ViewSize + column] == Unseen)
                    continue;
                // The land under creatures, people, craft and the moongate.
                var (x, y) = (Party.X - ViewSize / 2 + column, Party.Y - ViewSize / 2 + row);
                if (isOutdoors)
                    Automap.SeeTile(place, (byte)x, (byte)y, Cells[(Local.Y - ViewSize / 2 + row) * MapSize + Local.X - ViewSize / 2 + column]);
                else if (place.Contains(x, y))
                    Automap.SeeTile(place, x, y, CellAt(x, y));
            }
        Automap.Arrive(place, Party.X, Party.Y);
    }

    /// <summary>The corridor has been drawn, by the rules of the walls and of the things before the party.</summary>
    private void ObserveDungeon()
    {
        if (Automap is null || HasLeftDungeon)
            return;
        var place = new AutomapPlace($"dungeon {Party.Location}/{Party.Level}", DungeonSide, DungeonSide, Level: Party.Level + 1);
        var step = rules.DungeonStep(Party.Facing);
        Automap.Arrive(place, Party.X, Party.Y, step switch { (0, < 0) => 0, ( > 0, 0) => 1, (0, > 0) => 2, _ => 3 });
        if (Party.Lit == 0)
        {
            Automap.Stand(place, Party.X, Party.Y);
            return;
        }
        // A creature or a thing hides the things behind it, but not the walls.
        var showsThings = true;
        for (var distance = 0; distance <= FarthestDepth; distance++)
        {
            var (x, y) = Beside(distance, 0);
            var cell = DungeonCell(x, y);
            var kind = cell & 0xF0;
            var solid = Solid(kind);
            // Of the last cell only a wall is drawn.
            if (distance == FarthestDepth && solid != AutomapCell.Wall)
                return;
            if (solid != AutomapCell.None)
            {
                Automap.See(place, x, y, solid);
                if (kind != DungeonDoorway || distance != 0)
                    return;
                continue;
            }
            var isCreature = (cell & 0xF) != 0 && kind is not (DungeonTrap or DungeonFountain or DungeonField);
            var hangsOrLies = kind switch
            {
                0x10 => AutomapCell.LadderUp,
                DungeonLadderDown => AutomapCell.LadderDown,
                0x30 => AutomapCell.LadderUp | AutomapCell.LadderDown,
                0x50 => AutomapCell.HoleAbove,
                0x60 => AutomapCell.HoleBelow,
                DungeonField => AutomapCell.Field,
                _ => AutomapCell.None
            };
            var thing = kind switch
            {
                DungeonChest => AutomapCell.Chest,
                DungeonOrb => AutomapCell.Orb,
                DungeonFountain => AutomapCell.Fountain,
                DungeonAltar => AutomapCell.Altar,
                _ => AutomapCell.None
            };
            if (hangsOrLies != AutomapCell.None || showsThings && !isCreature)
                Automap.See(place, x, y, AutomapCell.Floor | hangsOrLies | thing);
            else
                Automap.Glimpse(place, x, y);
            if (kind == DungeonField)
                return;
            showsThings &= !isCreature && thing == AutomapCell.None;
            foreach (var side in (ReadOnlySpan<int>)[-1, 1])
            {
                (x, y) = Beside(distance, side);
                if (Solid(DungeonCell(x, y) & 0xF0) is not AutomapCell.None and var beside)
                    Automap.See(place, x, y, beside);
                else
                    Automap.Glimpse(place, x, y);
            }
        }

        (int X, int Y) Beside(int distance, int side) => (Party.X + step.X * distance - step.Y * side & DungeonSide - 1,
            Party.Y + step.Y * distance + step.X * side & DungeonSide - 1);

        // A hidden door looks like a wall.
        static AutomapCell Solid(int kind) => kind switch
        {
            DungeonHiddenDoor or DungeonWall => AutomapCell.Wall,
            DungeonDoorway or DungeonRoomDoor => AutomapCell.Door,
            _ => AutomapCell.None
        };
    }
}
