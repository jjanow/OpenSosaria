using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed partial class Ultima2Pc98Canvas
{
    private static readonly Lazy<SKTypeface> LatinFallback = new(() =>
        SKTypeface.FromFamilyName("monospace") ?? SKTypeface.Default);
    private readonly Dictionary<char, SKTypeface?> fallbackFaces = new();

    /// <summary>The player's PC-9801 font ROM, or null to draw missing glyphs with a system font.</summary>
    internal Pc98FontRom? FontRom { get; init; }

    /// <summary>
    /// Draws one character in the 16 by 16 cell at (x, y): the game's italic letters and digits, then the font ROM,
    /// then our own punctuation, then a system font fitted to the cell. ASCII punctuation becomes its double-width form, as the original
    /// programs print it. The cell's background is left alone. Returns false, having drawn nothing, only when
    /// <paramref name="systemFont"/> is false and neither bitmap source has the character.
    /// </summary>
    internal bool DrawGlyph(SKCanvas canvas, char character, int x, int y, SKColor color, bool systemFont = true)
    {
        var wide = Pc98FontRom.Widen(character);
        if (wide == '\u3000')
            return true;
        fill.Color = color;
        if (art.Glyph(PackCharacter(wide)) is { } glyph)
        {
            for (var row = 0; row < Ultima2Pc98Art.GlyphSize; row++)
            for (var column = 0; column < Ultima2Pc98Art.GlyphSize; column++)
                if (glyph[row * Ultima2Pc98Art.GlyphSize + column] != 0)
                    canvas.DrawRect(x + column, y + row, 1, 1, fill);
            return true;
        }
        if (FontRom?.Wide(wide) is { } rows)
        {
            DrawRows(canvas, Array.ConvertAll(rows, row => (int)row), Pc98FontRom.WideCell, x, y);
            return true;
        }
        if (Ultima2Pc98Punctuation.Glyph(character) is { } punctuation)
        {
            for (var row = 0; row < Ultima2Pc98Art.GlyphSize; row++)
            for (var column = 0; column < Ultima2Pc98Art.GlyphSize; column++)
                if (punctuation[row * Ultima2Pc98Art.GlyphSize + column] != 0)
                    canvas.DrawRect(x + column, y + row, 1, 1, fill);
            return true;
        }
        if (!systemFont)
            return false;
        DrawSystemGlyph(canvas, wide, x, y, Pc98FontRom.WideCell);
        return true;
    }

    /// <summary>Draws one ASCII or half-width katakana character in the 8 by 16 cell at (x, y), from the font ROM
    /// or a system font. The game's own set has no glyphs of this width.</summary>
    internal void DrawNarrowGlyph(SKCanvas canvas, char character, int x, int y, SKColor color)
    {
        if (character == ' ')
            return;
        fill.Color = color;
        if (FontRom?.Narrow(character) is { } rows)
            DrawRows(canvas, Array.ConvertAll(rows, row => (int)row), Pc98FontRom.NarrowCell, x, y);
        else
            DrawSystemGlyph(canvas, character, x, y, Pc98FontRom.NarrowCell);
    }

    internal static char PackCharacter(char wide) =>
        wide is >= '\uff10' and <= '\uff19' or >= '\uff21' and <= '\uff3a' or >= '\uff41' and <= '\uff5a'
            ? (char)(wide - 0xfee0) : wide;

    private void DrawRows(SKCanvas canvas, int[] rows, int width, int x, int y)
    {
        for (var row = 0; row < rows.Length; row++)
        for (var column = 0; column < width; column++)
            if ((rows[row] & 1 << width - 1 - column) != 0)
                canvas.DrawRect(x + column, y + row, 1, 1, fill);
    }

    private void DrawSystemGlyph(SKCanvas canvas, char character, int x, int y, int width)
    {
        if (!fallbackFaces.TryGetValue(character, out var face))
        {
            face = IsNoncharacter(character) ? null :
                LatinFallback.Value.ContainsGlyph(character) ? LatinFallback.Value :
                SKFontManager.Default.MatchCharacter("sans-serif", ["ja"], character);
            if (face?.ContainsGlyph(character) != true || IsLastResort(face.FamilyName))
                face = null;
            fallbackFaces.Add(character, face);
        }
        if (face is null)
        {
            // No installed font has the character: a plain box keeps the text's length and layout readable.
            canvas.DrawRect(x + 2, y + 2, width - 4, 1, fill);
            canvas.DrawRect(x + 2, y + 13, width - 4, 1, fill);
            canvas.DrawRect(x + 2, y + 3, 1, 10, fill);
            canvas.DrawRect(x + width - 3, y + 3, 1, 10, fill);
            return;
        }
        using var font = new SKFont(face, Pc98FontRom.CellHeight);
        var text = character.ToString();
        var advance = font.MeasureText(text);
        if (advance > width)
            font.ScaleX = width / advance;
        var metrics = font.Metrics;
        var height = metrics.Descent - metrics.Ascent;
        if (height > Pc98FontRom.CellHeight)
            font.Size *= Pc98FontRom.CellHeight / height;
        var left = x + Math.Max(0, (width - font.MeasureText(text)) / 2);
        canvas.Save();
        canvas.ClipRect(new SKRect(x, y, x + width, y + Pc98FontRom.CellHeight));
        canvas.DrawText(text, left, y - font.Metrics.Ascent, SKTextAlign.Left, font, fill);
        canvas.Restore();
    }

    /// <summary>macOS ends its font search with a font that claims every code point and draws a generic symbol.</summary>
    internal static bool IsLastResort(string familyName) =>
        familyName.Replace(" ", "").TrimStart('.').StartsWith("LastResort", StringComparison.OrdinalIgnoreCase);

    /// <summary>Code points Unicode reserves as never assigned, which no real font can draw.</summary>
    private static bool IsNoncharacter(char character) => character is >= '\ufdd0' and <= '\ufdef' or >= '\ufffe';

    private void DisposeText()
    {
        foreach (var face in fallbackFaces.Values.Where(face => face is not null && face != LatinFallback.Value).Distinct())
            face!.Dispose();
    }
}
