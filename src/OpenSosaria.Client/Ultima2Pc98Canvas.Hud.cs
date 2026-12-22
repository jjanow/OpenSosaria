using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>The PC-9801 play screen around the map: frame, title bars, text cells, map view, dialogue box and space.</summary>
internal sealed partial class Ultima2Pc98Canvas
{
    private const int Cell = Ultima2Pc98Art.GlyphSize;
    private const byte Blue = 1;
    private const byte White = 7;
    private const int BottomBarRow = 19;
    private const int DialogueRow = 8;
    private const int DialogueRows = 4;
    private const int ScreenColumns = 40;
    internal const int DialogueColumns = 29;
    private static readonly int[] CornerInset = [12, 12, 8, 8, 6, 6, 4, 4, 2, 2, 2, 2];

    /// <summary>Set while the graphics planes are inverted. Glyphs are on the text layer and keep their colours.</summary>
    internal bool Inverted { get; set; }

    private void PlayFrame(SKCanvas canvas)
    {
        Rect(canvas, 0, 0, 640, 318, Palette[Blue]);
        Rect(canvas, 16, 14, 608, 2, Palette[White]);
        Rect(canvas, 14, 16, 2, 288, Palette[White]);
        Rect(canvas, 624, 16, 2, 288, Palette[White]);
        Rect(canvas, 16, 304, 608, 2, Palette[White]);
        Rect(canvas, 0, 318, 640, 2, Palette[White]);
        Rect(canvas, 16, 16, 608, 288, Palette[0]);
        for (var y = 0; y < CornerInset.Length; y++)
        {
            Rect(canvas, 0, y, CornerInset[y], 1, Palette[0]);
            Rect(canvas, 640 - CornerInset[y], y, CornerInset[y], 1, Palette[0]);
        }
        Rect(canvas, 484, 318, 8, 82, Palette[Blue]);
        Rect(canvas, 482, 318, 2, 82, Palette[White]);
        Rect(canvas, 492, 318, 2, 82, Palette[White]);
    }

    /// <summary>Draws a title inside the top or bottom bar, between the two arrows.</summary>
    internal void BarTitle(SKCanvas canvas, bool top, int leftArrow, int rightArrow, string text)
    {
        var row = top ? 0 : BottomBarRow;
        var width = rightArrow - leftArrow - 1;
        Text(canvas, text.PadLeft((width + text.Length + 1) / 2).PadRight(width)[..width], leftArrow + 1, row, White);
        Arrow(canvas, leftArrow, row);
        Arrow(canvas, rightArrow, row, right: true);
    }

    internal void Arrow(SKCanvas canvas, int column, int row, bool right = false)
    {
        if (art.PromptArrows is { } arrows)
            Pixels(canvas, arrows[right ? 1 : 0], column * Cell, row * Cell);
    }

    internal void Cursor(SKCanvas canvas, int column, int row, int frame)
    {
        if (art.CursorFrames is { } frames)
            Pixels(canvas, frames[frame % frames.Length], column * Cell, row * Cell);
    }

    /// <summary>Prints full-width characters. Each one blanks the picture behind it, as in the original.</summary>
    internal void Text(SKCanvas canvas, string text, int column, int row, byte color)
    {
        for (var index = 0; index < text.Length; index++)
        {
            var x = (column + index) * Cell;
            Rect(canvas, x, row * Cell, Cell, Cell, Palette[Inverted ? White : 0]);
            DrawGlyph(canvas, text[index], x, row * Cell, Palette[color]);
        }
    }

    /// <summary>The helm's view: one eight by four block for each map square, with everyone on it in cyan.</summary>
    internal void MapView(SKCanvas canvas, Ultima2DosMap map, IEnumerable<(int X, int Y)> occupied)
    {
        PlayFrame(canvas);
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
            MapViewCell(canvas, x, y, MapViewColor(Ultima2Pc98SurfaceTiles.MapRecord(map, x, y)));
        foreach (var (x, y) in occupied)
            MapViewCell(canvas, x, y, 5);
    }

    internal void MapViewCell(SKCanvas canvas, int x, int y, byte color) =>
        Rect(canvas, 64 + x * 8, 32 + y * 4, 8, 4, Palette[color]);

    internal static byte MapViewColor(int tile) => tile switch
    {
        0 or >= 100 => 1,
        2 => 4,
        1 => 3,
        6 => 2,
        3 => 6,
        4 or >= 14 and <= 42 => 7,
        _ => 5
    };

    internal void DialogueBox(SKCanvas canvas, string text)
    {
        Rect(canvas, 62, 46, 514, 210, Palette[0]);
        Rect(canvas, 68, 52, 502, 2, Palette[Blue]);
        Rect(canvas, 68, 248, 502, 2, Palette[Blue]);
        Rect(canvas, 68, 52, 2, 198, Palette[Blue]);
        Rect(canvas, 568, 52, 2, 198, Palette[Blue]);
        var lines = DialogueLines(text);
        var step = lines.Count > DialogueRows ? 1 : 2;
        var row = lines.Count > DialogueRows ? DialogueRow - lines.Count / 2 + 1 : DialogueRow;
        foreach (var line in lines)
        {
            Text(canvas, line, ScreenColumns / 2 - line.Length / 2, row, White);
            row += step;
        }
    }

    internal static IReadOnlyList<string> DialogueLines(string text) => text.Trim('\r', '\n', ' ')
        .Split('\r').SelectMany(line => PreviewTextGrid.Wrap(line.Trim(), DialogueColumns, atWords: true)).ToArray();

    internal void Space(SKCanvas canvas, Ultima2Pc98Starfield stars)
    {
        PlayFrame(canvas);
        for (var y = 0; y < Ultima2Pc98Starfield.Height; y++)
        for (var x = 0; x < Ultima2Pc98Starfield.Width; x++)
            if (stars[x, y])
                Rect(canvas, x * 2, y * 2, 2, 2, Palette[White]);
    }

    private void Pixels(SKCanvas canvas, byte[] pixels, int x, int y)
    {
        for (var index = 0; index < pixels.Length; index++)
            Rect(canvas, x + index % Cell, y + index / Cell, 1, 1, Palette[Inverted ? White - pixels[index] : pixels[index]]);
    }
}
