namespace OpenSosaria.Client.Tests;

/// <summary>The player-supplied DOS adapter font (docs/re/ultima1/client-surface.md, "DOS adapter font").</summary>
public sealed class DosAdapterFontTests
{
    // A synthetic font: each glyph's scanline r holds the character code rotated by r, so every bit is checkable.
    private static byte[] SyntheticFont()
    {
        var bytes = new byte[DosAdapterFont.FileBytes];
        for (var code = 0; code < DosAdapterFont.Glyphs; code++)
            for (var row = 0; row < DosAdapterFont.GlyphSize; row++)
                bytes[code * DosAdapterFont.GlyphSize + row] = (byte)(code << row | code >> (8 - row));
        return bytes;
    }

    [Fact]
    public void ReadsTheMostSignificantBitAsTheLeftmostPixel()
    {
        var font = new DosAdapterFont(SyntheticFont());

        for (var row = 0; row < DosAdapterFont.GlyphSize; row++)
        {
            var scanline = (byte)('A' << row | 'A' >> (8 - row));
            for (var column = 0; column < DosAdapterFont.GlyphSize; column++)
                Assert.Equal((scanline & 0x80 >> column) != 0, font.Pixel('A', row, column));
        }
        Assert.True(font.Pixel(0x80, 0, 0));
        Assert.False(font.Pixel(0x80, 0, 1));
        Assert.True(font.Pixel(4, 0, 5));
    }

    [Fact]
    public void PrintableAsciiUsesItsOwnCodeAndOtherCharactersHaveNone()
    {
        Assert.Equal(' ', DosAdapterFont.Code(' '));
        Assert.Equal('~', DosAdapterFont.Code('~'));
        Assert.Null(DosAdapterFont.Code('é'));
        Assert.Null(DosAdapterFont.Code('\n'));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1024)]
    [InlineData(2049)]
    [InlineData(8192)]
    public void RejectsFilesOfAnyOtherLength(int length)
    {
        Assert.Throws<InvalidDataException>(() => new DosAdapterFont(new byte[length]));
        var path = Path.Combine(Path.GetTempPath(), $"opensosaria-font-test-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(path, new byte[length]);
        try
        {
            Assert.Throws<InvalidDataException>(() => DosAdapterFont.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadsAFontFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"opensosaria-font-test-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(path, SyntheticFont());
        try
        {
            Assert.True(DosAdapterFont.Load(path).Pixel(0xff, 7, 7));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
