using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>A place seen from above, four points square to a cell. See docs/re/ultima4/amiga-screen.md, "Maps from above".</summary>
internal sealed class Ultima4AmigaGem(Ultima4AmigaScreen screen, Ultima4AmigaArt art)
{
    private const int Left = 32, Top = 32, Cells = 32, CellPoints = 4, LastPoint = 0x80;
    /// <summary>Where the list of the marker's points begins, after those of the patterns.</summary>
    private const int MarkerPoints = 57, MarkerCount = 16;
    private const int DeepWater = 12, Speckled = 5;
    /// <summary>
    /// Where the lists of points begin that make up each pattern. The program marks that its colours are known in the first
    /// byte of the second list, which ends that list there, and the first, which goes on into it. So the first two patterns
    /// are the same. Deep water has one point, which depends on the column.
    /// </summary>
    private static readonly int[][] patterns = [[], [0], [0, LastOfFirst], [8], [16], [24], [16, 28], [24, 16, 28], [32], [40], [46], [50], [], [52]];
    private const int LastOfFirst = 4;
    private readonly byte[] colours = [.. Enumerable.Range(0, Ultima4AmigaArt.GemKindCount).Select(tile => MainColourOf(tile, screen))];
    private readonly int[] shown = new int[2];
    private (int X, int Y)? marker;
    private int frame, visible;
    private double time;

    /// <summary>The fields have changed from what the file holds before anyone looks from above.</summary>
    private static byte MainColourOf(int tile, Ultima4AmigaScreen screen) => tile - Ultima4AmigaScreen.FirstField is var field and >= 0 &&
        field < Ultima4AmigaScreen.FieldColours.Length ? Ultima4AmigaScreen.FieldColours[field] : MainColour(screen.TilePixels(tile));

    /// <summary>
    /// The colour that most of a tile's points have. Black does not count, and of equals the first wins, with the lowest plane
    /// as the highest bit. The counts are bytes, so that a tile of one colour has none of it.
    /// </summary>
    internal static byte MainColour(ReadOnlySpan<byte> points)
    {
        Span<byte> counts = stackalloc byte[Ultima4AmigaArt.Colours];
        foreach (var point in points)
            counts[Turned(point)]++;
        var best = 1;
        for (var i = 2; i < counts.Length; i++)
            if (counts[i] > counts[best])
                best = i;
        return Turned((byte)best);

        static byte Turned(byte colour) => (byte)((colour & 1) << 3 | (colour & 2) << 1 | (colour & 4) >> 1 | (colour & 8) >> 3);
    }

    internal void Open(Ultima4PeerEvent peer)
    {
        const int evenPoint = 0x22, oddPoint = 0x20;
        byte colour = 0;
        // Column by column, which matters for the colour of whoever stands in a cell: it is that of the cell before.
        for (var x = 0; x < Cells; x++)
            for (var y = 0; y < Cells; y++)
            {
                var (cell, pattern) = (peer.Cells[y * Cells + x], Speckled);
                if (cell < Ultima4AmigaArt.GemKindCount)
                    (pattern, colour) = (art.GemKinds[cell] & 15, colours[cell]);
                if (pattern == DeepWater)
                    Point(x, y, x % 2 == 0 ? evenPoint : oddPoint, colour);
                foreach (var list in patterns[pattern])
                    for (var at = list; ; at++)
                    {
                        Point(x, y, art.GemPatterns[at], colour);
                        if (at == LastOfFirst || art.GemPatterns[at] >= LastPoint)
                            break;
                    }
            }
        (marker, frame, visible, time) = (peer.Marker, 0, 0, 0);
        Array.Clear(shown);
    }

    internal void Close() => marker = null;

    private static (int X, int Y) At(int x, int y, int point) =>
        (Left + x * CellPoints + (point >> 4 & 3), Top + y * CellPoints + (point & 3));

    private void Point(int x, int y, int point, byte colour)
    {
        var (left, top) = At(x, y, point);
        screen[left, top] |= colour;
    }

    /// <summary>
    /// The party's cell turns over a point at a time, in the one and the other of the two screens in turn, so that it
    /// flickers.
    /// </summary>
    internal void Advance(double seconds)
    {
        if (marker is not var (x, y))
            return;
        const double frameTime = 1 / Ultima4AmigaDisplay.FrameRate;
        time += seconds;
        for (; time >= frameTime; time -= frameTime)
        {
            shown[frame % 2] ^= 1 << frame % MarkerCount;
            var changed = visible ^ shown[frame % 2];
            visible = shown[frame++ % 2];
            for (var i = 0; i < MarkerCount; i++)
                if ((changed >> i & 1) != 0)
                {
                    var (left, top) = At(x, y, art.GemPatterns[MarkerPoints + i]);
                    screen[left, top] ^= Ultima4AmigaScreen.White;
                }
        }
    }
}
