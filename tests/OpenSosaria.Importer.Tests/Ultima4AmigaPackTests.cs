namespace OpenSosaria.Importer.Tests;

/// <summary>The reader of the Amiga's planes, on invented data.</summary>
public sealed class Ultima4AmigaPackTests
{
    [Fact]
    public void Planes_TakeTurnsAfterEachByte() =>
        Assert.Equal([1, 2, 4, 8, 0, 0, 0, 15], Ultima4AmigaPack.Deinterleave([0b1000_0001, 0b0100_0001, 0b0010_0001, 0b0001_0001], 1));

    [Fact]
    public void Planes_TakeTurnsAfterEachWord()
    {
        var pixels = Ultima4AmigaPack.Deinterleave([0x80, 0x01, 0, 0x01, 0, 0, 0x80, 0], 2);
        Assert.Equal(16, pixels.Length);
        Assert.Equal((9, 3), (pixels[0], pixels[15]));
        Assert.All(pixels[1..15], pixel => Assert.Equal(0, pixel));
    }
}
