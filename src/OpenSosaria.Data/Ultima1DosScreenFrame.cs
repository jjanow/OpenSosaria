using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>
/// The blue frame GEN draws around the DOS outdoor, settlement and dungeon views, and the tabs OUT cuts into it for
/// the dungeon's level and facing. Follows "DOS screen frame" in <c>docs/re/ultima1/client-surface.md</c>; all
/// coordinates are inclusive pixels of the 320 by 200 screen, colours EGA and Tandy indices.
/// </summary>
public static class Ultima1DosScreenFrame
{
    public const int ScreenWidth = 320;
    /// <summary>The frame's rows 0–159: everything above the message window and status panel.</summary>
    public const int Height = 160;
    /// <summary>Colour word 3a72 on EGA and Tandy: the frame and the tabs' triangles.</summary>
    public const byte FrameColor = 1;
    /// <summary>Colour word 3a70 on EGA and Tandy: the frame's inner edge and the tabs' slanted lines.</summary>
    public const byte EdgeColor = 15;
    public const byte Black = 0;
    /// <summary>Colour word 3a76: the text printed between two tabs.</summary>
    public const int TabTextColor = Ultima1DosStatus.NormalColor;
    /// <summary>The view inside the frame (304 by 144 from (8, 8)).</summary>
    public static readonly Ultima1DosScreenRect View = new(8, 8, 311, 151);

    public const int CellSize = 8;
    /// <summary>The adapter characters a tab prints before its lines: right- and left-pointing triangles.</summary>
    public const int OpeningTabCharacter = 16;
    public const int ClosingTabCharacter = 17;

    /// <summary>OUT 456d: the level tab opens at column 15 of row 0; the depth sits in columns 23–24.</summary>
    public const int LevelRow = 0;
    public const int LevelTabColumn = 15;
    /// <summary>OUT 3ce8: the facing tab opens at column 16 of row 19.</summary>
    public const int FacingRow = 19;
    public const int FacingTabColumn = 16;

    // GEN 3ad7, in drawing order.
    private static readonly Ultima1DosScreenRect[] Fills =
    [
        new(0, 0, 316, 6), new(0, 7, 7, 158), new(312, 2, 319, 158), new(0, 152, 319, 158)
    ];
    private static readonly Ultima1DosScreenRect[] Edges =
    [
        new(8, 7, 311, 7), new(7, 8, 7, 151), new(312, 8, 312, 151), new(8, 152, 311, 152), new(0, 159, 319, 159)
    ];
    private const int CornerDiagonals = 4;
    private static readonly (int X, int Y)[] CornerPixels = [(0, 0), (0, 5), (5, 0), (319, 0), (314, 0), (319, 5)];

    /// <summary>
    /// The frame's rows 0–159 as colour indices, row first, black inside. The divider GEN draws below row 159
    /// (x 241–246) is not part of this area, and its first row is left as the white edge line.
    /// </summary>
    public static byte[] Compose()
    {
        var pixels = new byte[ScreenWidth * Height];
        foreach (var fill in Fills)
            Fill(pixels, fill, FrameColor);
        foreach (var edge in Edges)
            Fill(pixels, edge, EdgeColor);
        for (var k = 1; k <= CornerDiagonals; k++)
        {
            foreach (var (x, y) in Line(k, 0, 0, k))
                Set(pixels, x, y, Black);
            foreach (var (x, y) in Line(ScreenWidth - 1 - k, 0, ScreenWidth - 1, k))
                Set(pixels, x, y, Black);
        }
        foreach (var (x, y) in CornerPixels)
            Set(pixels, x, y, Black);
        return pixels;
    }

    /// <summary>A tab's strokes after its triangle character: two slanted edge lines and one frame-colour line.</summary>
    public static IReadOnlyList<(byte Color, (int X, int Y)[] Pixels)> TabStrokes(int column, int row, bool opening)
    {
        var (left, top) = (column * CellSize, row * CellSize);
        var (tip, back) = opening ? (left + CellSize - 1, left) : (left, left + CellSize - 1);
        return
        [
            (EdgeColor, Line(back, top, tip, top + 3)),
            (EdgeColor, Line(tip, top + 3, back, top + CellSize - 1)),
            (FrameColor, Line(back, top + 1, back, top + CellSize - 2))
        ];
    }

    /// <summary>The level tab's text: " Level ", the depth right-aligned in two cells, and a closing space.</summary>
    public static string LevelText(string label, int depth) => $" {label} {depth,2} ";

    /// <summary>The facing tab's text: the direction padded to five cells between two spaces.</summary>
    public static string FacingText(string direction) => $" {direction,-5} ";

    /// <summary>
    /// The pixels of a line: one per step along the longer axis, the other coordinate rounded to the nearest pixel.
    /// </summary>
    public static (int X, int Y)[] Line(int x0, int y0, int x1, int y1)
    {
        var (dx, dy) = (x1 - x0, y1 - y0);
        var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (steps == 0)
            return [(x0, y0)];
        var pixels = new (int, int)[steps + 1];
        for (var i = 0; i <= steps; i++)
            pixels[i] = (x0 + Nearest(dx * i, steps), y0 + Nearest(dy * i, steps));
        return pixels;
    }

    private static int Nearest(int numerator, int denominator) =>
        (int)Math.Round((double)numerator / denominator, MidpointRounding.AwayFromZero);

    private static void Fill(byte[] pixels, Ultima1DosScreenRect rect, byte color)
    {
        for (var y = rect.Top; y <= Math.Min(rect.Bottom, Height - 1); y++)
            for (var x = rect.Left; x <= rect.Right; x++)
                pixels[y * ScreenWidth + x] = color;
    }

    private static void Set(byte[] pixels, int x, int y, byte color) => pixels[y * ScreenWidth + x] = color;
}
