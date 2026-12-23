using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>
/// How long the original takes to draw what the game reports, in seconds: measured on a 10 MHz AT with an EGA. See
/// docs/re/ultima4/measuring.md. Reading a picture's file is up to the disk and is not counted.
/// </summary>
internal static class Ultima4DrawingTime
{
    /// <summary>How much of a redraw's time one in a fight takes, which has no moons and no wind to draw.</summary>
    private const double FightShare = 0.72;
    private const double Character = 0.000105, Scroll = 0.0035, ClearView = 0.0047, ClearParty = 0.002, InvertView = 0.0175, InvertMember = 0.0006,
        Map = 0.22;
    /// <summary>Calls that draw parts of the dungeon: a point, a row of a tile plain or doubled, a tile, and a column of a wall.</summary>
    private const double Point = 0.00005, TileRow = 0.00012, DoubledTileRow = 0.00029, Tile = 0.00024, WallColumn = 0.000038, WallPoint = 0.0000051;

    internal static double Of(Ultima4Event value, Ultima4Scene scene, double viewTime) => value switch
    {
        Ultima4ViewEvent => scene is Ultima4Scene.Combat or Ultima4Scene.Camp or Ultima4Scene.DungeonRoom ? viewTime * FightShare : viewTime,
        Ultima4DungeonViewEvent dungeon => dungeon.Parts.Sum(Part) + WaitAfterThing(dungeon.Parts),
        Ultima4PeerEvent => Map,
        Ultima4TextEvent text => text.Text.Length * Character,
        Ultima4ScrollEvent => Scroll,
        Ultima4ClearViewEvent => ClearView,
        Ultima4ClearPartyEvent => ClearParty,
        Ultima4InvertViewEvent => InvertView,
        Ultima4InvertMemberEvent => InvertMember,
        _ => 0
    };

    private static double Part(Ultima4DungeonPart part)
    {
        var at = part.Arguments;
        return part.Operation switch
        {
            0x02 => at[4] == 1 ? TileRow : DoubledTileRow,
            0x04 => at[0] * at[1] * Tile,
            0x0C or 0x1C => Point,
            0x14 => ClearView,
            // From one x to another, with the top and bottom at both ends.
            0x24 => Math.Abs(at[1] - at[0]) * (WallColumn + WallPoint * ((at[3] - at[2] + at[5] - at[4]) / 2.0 + 1)),
            _ => 0
        };
    }

    /// <summary>
    /// The program waits after it has drawn a creature or a thing before the party, longer the farther it is: at the four distances
    /// it takes 48 and 32 rows, one tile and 8 rows.
    /// </summary>
    private static double WaitAfterThing(IReadOnlyList<Ultima4DungeonPart> parts) => parts.Count(part => part.Operation == 0x02) switch
    {
        48 => 0.0392,
        32 => 0.0471,
        8 => 0.0961,
        _ => parts.Any(part => part.Operation == 0x04 && part.Arguments[0] * part.Arguments[1] == 1) ? 0.0826 : 0
    };
}
