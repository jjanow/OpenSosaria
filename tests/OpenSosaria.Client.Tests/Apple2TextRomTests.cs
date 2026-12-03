namespace OpenSosaria.Client.Tests;

public sealed class Apple2TextRomTests
{
    [Fact]
    public void ReadsSevenBitsFromTheSelectedCharacterAndScanline()
    {
        var bytes = new byte[2048];
        bytes[8 + 3] = 0b1100_0010;
        var rom = new Apple2TextRom(bytes);

        Assert.Equal(0b100_0010, rom.Scanline('A', 3));
        Assert.Equal(0, rom.Scanline('A', 4));
        Assert.Equal(0, rom.Scanline('B', 3));
        Assert.False(Apple2TextRom.Supports("e\u0301"));
        Assert.Throws<InvalidDataException>(() => new Apple2TextRom(new byte[512]));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(249, true)]
    [InlineData(250, false)]
    [InlineData(499, false)]
    [InlineData(500, true)]
    public void CursorAlternatesTwicePerSecond(int milliseconds, bool inverse)
    {
        Assert.Equal(inverse, Apple2TextRom.FlashInverse(TimeSpan.FromMilliseconds(milliseconds)));
    }
}
