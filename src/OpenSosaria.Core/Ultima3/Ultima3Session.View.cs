namespace OpenSosaria.Core;

/// <summary>The eleven by eleven view and what it hides. See docs/re/ultima3/movement-and-places.md.</summary>
public sealed partial class Ultima3Session
{
    private const byte ViewSize = 11, ViewMiddle = 5, ViewCentre = ViewMiddle * ViewSize + ViewMiddle;
    private const byte WaterTile = 0, GrassTile = 1, BrushTile = 2, ForestTile = 3, MountainTile = 4, DungeonTile = 5, TowneTile = 6,
        CastleTile = 7, FloorTile = 8, ForceFieldTile = 32, LavaTile = 33, MoonGateTile = 34, WallTile = 35, VoidTile = 36,
        Explosion = 61, ShrineTile = 62;

    private readonly byte[] view = new byte[ViewSize * ViewSize];
    /// <summary>Sosaria and Ambrosia join at their edges. Around a towne or castle there is grass.</summary>
    private bool edgeless = true;
    // The tiles under and beside the party, taken before anything is hidden.
    private byte tileHere, tileNorth, tileSouth, tileEast, tileWest;

    /// <summary>
    /// The tile numbers in the view, row by row, or the combat field. What changed since the view was last shown appears
    /// when the host draws it again while it waits.
    /// </summary>
    public IReadOnlyList<byte> View => Battlefield?.Cells ?? view;

    /// <summary>Builds the view around the party, hides what cannot be seen, and shows it.</summary>
    private void DrawView()
    {
        for (byte row = 0; row < ViewSize; row++)
            for (byte column = 0; column < ViewSize; column++)
            {
                var (x, y) = ((byte)(X - ViewMiddle + column), (byte)(Y - ViewMiddle + row));
                view[row * ViewSize + column] = edgeless || x < Ultima3Map.Width && y < Ultima3Map.Width
                    ? (byte)(map[x, y] >> 2) : GrassTile;
            }
        tileNorth = view[ViewCentre - ViewSize];
        tileSouth = view[ViewCentre + ViewSize];
        tileEast = view[ViewCentre + 1];
        tileWest = view[ViewCentre - 1];
        tileHere = view[ViewCentre];
        view[ViewCentre] = (byte)Party.Transport;
        // From the last cell to the first, in place: a cell already hidden blocks the ones behind it.
        for (var cell = view.Length - 1; cell >= 0; cell--)
            if (IsHidden(cell))
                view[cell] = VoidTile;
        ObserveView();
        ShowView();
    }

    /// <summary>Walks towards the party, diagonally while both distances remain. The cell itself never blocks.</summary>
    private bool IsHidden(int cell)
    {
        var (column, row) = (cell % ViewSize, cell / ViewSize);
        while (true)
        {
            column += Math.Sign(ViewMiddle - column);
            row += Math.Sign(ViewMiddle - row);
            var next = row * ViewSize + column;
            if (next == ViewCentre)
                return false;
            if (view[next] is ForestTile or MountainTile or WallTile or VoidTile)
                return true;
        }
    }

    private void ShowView() => Report(new Ultima3ViewEvent([.. view]));
}
