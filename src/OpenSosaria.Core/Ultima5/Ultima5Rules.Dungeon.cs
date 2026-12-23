namespace OpenSosaria.Core;

/// <summary>Tables of dungeons.</summary>
public sealed partial class Ultima5Rules
{
    /// <summary>Who wanders in corridors, by the number of its picture (173c), and how it moves there at first (1744).</summary>
    internal ReadOnlySpan<byte> WandererKinds => Table("wanderer-kinds");
    internal ReadOnlySpan<byte> WandererLooks => Table("wanderer-looks");
    /// <summary>Rooms whose foes come back each time: the location's low digit and the room (383a).</summary>
    internal ReadOnlySpan<byte> RestlessRooms => Table("restless-rooms");

    /// <summary>What stands in the middle of a corridor's battlefield, by the kind of the cell (244a).</summary>
    internal ReadOnlySpan<byte> LadderTiles => Table("ladder-tiles");
    /// <summary>Where the party lies in a camp (2452, 2458), and where its night's foes stand (24b6, 24c6).</summary>
    internal ReadOnlySpan<byte> CampColumns => Table("camp-columns");
    internal ReadOnlySpan<byte> CampRows => Table("camp-rows");
    internal ReadOnlySpan<byte> CampFoeColumns => Table("camp-foe-columns");
    internal ReadOnlySpan<byte> CampFoeRows => Table("camp-foe-rows");
    /// <summary>Four lists of columns or rows where the party stands (245e to 2475), and four where its foes do (2476 to 24b5).</summary>
    internal ReadOnlySpan<byte> PartyPlaces(int list) => Table("party-places").Slice(list * Ultima5State.PartySize, Ultima5State.PartySize);
    internal ReadOnlySpan<byte> FoePlaces(int list) => Table("foe-places").Slice(list * Ultima5State.FoeEntries, Ultima5State.FoeEntries);
    /// <summary>The foes that a room leaves to chance (385e), and the qualities of its things from kind 3 on: how many there are (3842) and the first (3850).</summary>
    internal ReadOnlySpan<byte> RoomFoes => Table("room-foes");
    internal ReadOnlySpan<byte> RoomSpreads => Table("room-spreads");
    internal ReadOnlySpan<byte> RoomQualities => Table("room-qualities");

    /// <summary>The first sign of each dungeon (2de8) and how many it has (2df0). Each has a place on the screen (2df8, 2e04).</summary>
    internal ReadOnlySpan<byte> SignStarts => Table("sign-starts");
    internal ReadOnlySpan<byte> SignCounts => Table("sign-counts");
    internal ReadOnlySpan<byte> SignColumns => Table("sign-columns");
    internal ReadOnlySpan<byte> SignRows => Table("sign-rows");

    /// <summary>Which wings are up in each step of a flight: 2 for the left one, 1 for the right one (2e26).</summary>
    internal ReadOnlySpan<byte> WingBeats => Table("wing-beats");
    /// <summary>Where a wanderer's left half stands by its distance (2e2a), and its top, first on the ground and then at the ceiling (2e32).</summary>
    internal int WandererLeft(int distance) => Word("wanderer-lefts", distance);
    internal int WandererTop(bool hangs, int distance) => Word("wanderer-tops", (hangs ? 4 : 0) + distance);
    /// <summary>The square that a field's sparks fill (2e42, 2e4a), their number (2e52) and their width (2e5a), by the distance.</summary>
    internal (int Start, int End, int Number, int Width) Sparks(int distance) =>
        (Word("spark-starts", distance), Word("spark-ends", distance), Word("spark-numbers", distance), Word("spark-widths", distance));
    /// <summary>Where walls stand by their distance, first on the left and then on the right (2e62).</summary>
    internal int WallLeft(int side, int distance) => Word("wall-lefts", side * 4 + distance);
    /// <summary>Where the left halves of things stand (2e72), and their tops, first on the ground and then at the ceiling (2e7a).</summary>
    internal int ItemLeft(int distance) => Word("item-lefts", distance);
    internal int ItemTop(bool hangs, int distance) => Word("item-tops", (hangs ? 4 : 0) + distance);
    /// <summary>The picture of a wall in front, by the kind of cell from A0 on (2e8a).</summary>
    internal ReadOnlySpan<byte> FrontWalls => Table("front-walls");
    /// <summary>How far a drop has fallen in each step: from the front, one and two cells away (2e90), and at the side, here and one cell away (2e9a).</summary>
    internal ReadOnlySpan<byte> DropRows => Table("drop-rows");
    internal ReadOnlySpan<byte> SideDropRows => Table("side-drop-rows");
    /// <summary>What hangs from the ceiling (2f16) and what stands on the ground (2f1e), by the kind of cell. 0 for nothing.</summary>
    /// <summary>What the program finds for the cells of floor FF.</summary>
    internal ReadOnlySpan<byte> CellsOfNoFloor => Table("cells-of-no-floor");
    internal ReadOnlySpan<byte> UpperItems => Table("upper-items");
    internal ReadOnlySpan<byte> LowerItems => Table("lower-items");
    /// <summary>The points of a fountain's water, by the distance and the step (2ea4, 2ed4, 2ef2, 2f0a), and the one more that it has near by (2f10).</summary>
    internal ReadOnlySpan<byte> Spray(int distance, int step)
    {
        const int steps = 3;
        var points = Table($"spray-{distance}");
        return points.Slice(step * points.Length / steps, points.Length / steps);
    }
    internal ReadOnlySpan<byte> SprayTop(int step) => Table("spray-top").Slice(step * 2, 2);
}
