namespace OpenSosaria.Core;

/// <summary>A map of its own: a world, a towne, or one level of a dungeon.</summary>
/// <param name="Id">Names it in the record, for as long as the game is played.</param>
/// <param name="Look">Which of the game's sets of tiles it is drawn with, where there are several.</param>
/// <param name="Level">The level of a dungeon as the game counts it, from 1, or 0 for a place that is no dungeon.</param>
public sealed record AutomapPlace(string Id, int Width, int Height, int Look = 0, int Level = 0)
{
    public bool IsDungeon => Level > 0;
    public bool Contains(int x, int y) => (uint)x < Width && (uint)y < Height;
}

/// <summary>What was seen of a dungeon's cell. A solid cell has <see cref="Wall"/> or <see cref="Door"/> and an open one <see cref="Floor"/>.</summary>
[Flags]
public enum AutomapCell : ushort
{
    None = 0, Floor = 1, Wall = 2, Door = 4, LadderUp = 8, LadderDown = 0x10, Chest = 0x20, Coffin = 0x40, Fountain = 0x80, Field = 0x100, Altar = 0x200,
    Orb = 0x400, HoleAbove = 0x800, HoleBelow = 0x1000
}

/// <summary>Where the party is on the map.</summary>
/// <param name="Facing">0 north, 1 east, 2 south, 3 west, or null where it looks to no side.</param>
public sealed record AutomapPosition(AutomapPlace Place, int X, int Y, int? Facing = null);
