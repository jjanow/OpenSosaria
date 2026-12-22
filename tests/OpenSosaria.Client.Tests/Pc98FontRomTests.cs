using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client.Tests;

/// <summary>The player-supplied PC-9801 font ROM (docs/re/ultima2/pc98-ending.md, "Font ROM").</summary>
public sealed class Pc98FontRomTests
{
    // Synthetic: only the cells the tests name are filled, each with a pattern unlike any real glyph.
    private static byte[] Blank() => new byte[Pc98FontRom.FileBytes];

    private static int WideCellOffset(int jis) =>
        Pc98FontRom.WideOffset + (((jis >> 8) - 0x21) * 96 + (jis & 0xff) - 0x20) * 32;

    [Theory]
    [InlineData('あ', 0x2422)]
    [InlineData('亜', 0x3021)]
    [InlineData('、', 0x2122)]
    [InlineData('ム', 0x2560)]
    [InlineData('。', 0x2123)]
    [InlineData('熙', 0x7426)]
    public void WideGlyphsStoreTheLeftColumnsBeforeTheRight(char character, int jis)
    {
        var bytes = Blank();
        bytes[WideCellOffset(jis) + 3] = 0x81;
        bytes[WideCellOffset(jis) + 16 + 3] = 0x03;

        var rows = new Pc98FontRom(bytes).Wide(character)!;

        Assert.Equal(16, rows.Length);
        Assert.Equal(0x8103, rows[3]);
        Assert.All(rows.Where((_, row) => row != 3), row => Assert.Equal(0, row));
    }

    [Theory]
    [InlineData('A', 0x41)]
    [InlineData('~', 0x7e)]
    [InlineData('ｱ', 0xb1)]
    public void NarrowGlyphsUseTheSixteenLineSet(char character, int code)
    {
        var bytes = Blank();
        bytes[256 * 8 + code * 16 + 15] = 0x42;
        Assert.Equal(0x42, new Pc98FontRom(bytes).Narrow(character)![15]);
    }

    [Fact]
    public void CharactersOutsideTheRomHaveNoGlyph()
    {
        var font = new Pc98FontRom(Blank());
        Assert.Null(font.Wide('é'));
        Assert.Null(font.Wide('A'));
        Assert.Null(font.Wide('\ud83d'));
        Assert.Null(font.Narrow('あ'));
    }

    [Theory]
    [InlineData(' ', '\u3000')]
    [InlineData('-', '－')]
    [InlineData('\'', '’')]
    [InlineData('"', '”')]
    [InlineData('\\', '￥')]
    [InlineData('`', '\u3000')]
    [InlineData('Q', 'Ｑ')]
    [InlineData('あ', 'あ')]
    public void AsciiPrintsAsItsDoubleWidthForm(char character, char expected) =>
        Assert.Equal(expected, Pc98FontRom.Widen(character));

    [Theory]
    [InlineData(0)]
    [InlineData(2048)]
    [InlineData(Pc98FontRom.FileBytes + 1)]
    public void RejectsFilesOfAnyOtherLength(int length)
    {
        Assert.Equal(288_768, Pc98FontRom.FileBytes);
        var path = Path.Combine(Path.GetTempPath(), $"opensosaria-font-test-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(path, new byte[length]);
        try
        {
            Assert.Throws<InvalidDataException>(() => Pc98FontRom.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(".LastResort", true)]
    [InlineData("LastResort", true)]
    [InlineData("Last Resort", true)]
    [InlineData("Hiragino Sans", false)]
    public void TheMacCatchAllFontDoesNotCountAsHavingAGlyph(string family, bool expected) =>
        Assert.Equal(expected, Ultima2Pc98Canvas.IsLastResort(family));

    [Fact]
    public void GlyphsComeFromThePackThenTheRomThenOurPunctuationThenASystemFont()
    {
        var rom = Blank();
        rom[WideCellOffset(0x2422)] = 0x80;     // hiragana A
        rom[WideCellOffset(0x2341)] = 0xff;     // the ROM's own letter A, which the pack replaces
        rom[WideCellOffset(0x215d)] = 0x40;     // full-width minus
        var pack = Enumerable.Range(0, 63).Select(_ => new byte[256]).ToArray();
        pack[10][17] = 1;                       // the pack's letter A: one pixel at (1, 1)
        using var canvas = new Ultima2Pc98Canvas(Art(pack)) { FontRom = new Pc98FontRom(rom) };

        Assert.Equal([(1, 1)], Draw(canvas, 'A'));
        Assert.Equal([(1, 1)], Draw(canvas, 'Ａ'));
        Assert.Equal([(0, 0)], Draw(canvas, 'あ'));
        Assert.Equal([(1, 0)], Draw(canvas, '-'));
        Assert.Empty(Draw(canvas, ' '));

        using var without = new Ultima2Pc98Canvas(Art(pack));
        // An unassigned code point: no font can have it, so the cell gets the placeholder box.
        var box = Draw(without, '\ufdd0');
        Assert.Contains((2, 2), box);
        Assert.Contains((13, 13), box);
        Assert.DoesNotContain((8, 8), box);
        Assert.NotEmpty(Draw(without, 'あ'));
        // Without a ROM the Client's own punctuation comes before a system font.
        Assert.True(Try(without, '-', systemFont: false));
        Assert.False(Try(without, 'あ', systemFont: false));
    }

    private static List<(int X, int Y)> Draw(Ultima2Pc98Canvas canvas, char character)
    {
        using var bitmap = new SKBitmap(48, 48, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var target = new SKCanvas(bitmap);
        target.Clear(SKColors.Black);
        Assert.True(canvas.DrawGlyph(target, character, 16, 16, SKColors.White));
        var lit = (from y in Enumerable.Range(0, 48)
                   from x in Enumerable.Range(0, 48)
                   where bitmap.GetPixel(x, y).Red != 0
                   select (X: x - 16, Y: y - 16)).ToList();
        Assert.All(lit, pixel => Assert.True(pixel is { X: >= 0 and < 16, Y: >= 0 and < 16 }));
        return lit;
    }

    private static bool Try(Ultima2Pc98Canvas canvas, char character, bool systemFont)
    {
        using var bitmap = new SKBitmap(16, 16);
        using var target = new SKCanvas(bitmap);
        return canvas.DrawGlyph(target, character, 0, 0, SKColors.White, systemFont);
    }

    internal static Ultima2Pc98Art Art(byte[][] glyphs) => new([], [], [], [], [], [], glyphs, [], [], [], null!, [],
        "", [], [], new("", ""));
}
