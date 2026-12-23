namespace OpenSosaria.Importer.Tests;

/// <summary>The readers of the CGA's art, on invented data.</summary>
public sealed class Ultima4CgaPicturesTests
{
    private const int Width = 320, Height = 200, RowBytes = 80;

    [Fact]
    public void Blocks_HaveTheirEvenRowsFirst()
    {
        // Two characters of 8 by 8, whose rows have the bytes of their number.
        var bytes = new byte[32];
        for (var row = 0; row < 16; row++)
            bytes[row / 8 * 16 + (row % 8 / 2 + row % 2 * 4) * 2] = (byte)row;
        var pixels = Ultima4CgaPictures.Blocks(bytes, 8);
        Assert.Equal(128, pixels.Length);
        for (var row = 0; row < 16; row++)
            Assert.Equal([0, 0, (byte)(row >> 2), (byte)(row & 3), 0, 0, 0, 0], pixels[(row * 8)..(row * 8 + 8)]);
    }

    [Fact]
    public void SavedMemory_HasItsOddRowsInTheSecondHalf()
    {
        var saved = new byte[7 + 0x4000];
        byte[] header = [0xFD, 0x00, 0xB8, 0x00, 0x00, 0x00, 0x40];
        header.CopyTo(saved, 0);
        saved[7 + RowBytes] = 0b11_10_01_00;
        saved[7 + 0x2000 + RowBytes + 79] = 0b00_00_00_11;
        var pixels = Ultima4CgaPictures.SavedMemory(saved);
        Assert.Equal([3, 2, 1, 0], pixels[(2 * Width)..(2 * Width + 4)]);
        Assert.Equal(3, pixels[4 * Width - 1]);
        Assert.Equal(9, pixels.Sum(pixel => pixel));
        saved[1] = 1;
        Assert.Throws<InvalidDataException>(() => Ultima4CgaPictures.SavedMemory(saved));
        Assert.Throws<InvalidDataException>(() => Ultima4CgaPictures.SavedMemory(saved.AsSpan(1)));
    }

    /// <summary>A picture of two blocks. The first begins with single bytes and the second is one long run.</summary>
    private static byte[] Picture() =>
    [
        0x34, 0x12, 0x40, 0x01, 0xC8, 0, 0, 0, 0, 0, 2, 0xFF, 0x41, 1, 0, 2, 0, 9, 9, 2, 0,
        5 + 1 + 3 + 5, 0, 0, 0, 7, 0b01_00_00_00, 7, 79, 0, 7, 0, 80, 0, 0b10_10_10_10,
        5 + 5, 0, 0, 0, 8, 8, 0, (16000 - 160) & 0xFF, (16000 - 160) >> 8, 0
    ];

    [Fact]
    public void ColourRuns_StartWithTheBottomRow()
    {
        var pixels = Ultima4CgaPictures.ColourRuns(Picture());
        Assert.Equal(Width * Height, pixels.Length);
        Assert.Equal([1, 0, 0, 0], pixels[(199 * Width)..(199 * Width + 4)]);
        Assert.All(pixels[(198 * Width)..(199 * Width)], pixel => Assert.Equal(2, pixel));
        Assert.All(pixels[..(198 * Width)], pixel => Assert.Equal(0, pixel));
    }

    [Theory]
    [InlineData(0, 0x35)]
    [InlineData(2, 0x41)]
    [InlineData(10, 0x12)]
    [InlineData(19, 1)]
    [InlineData(19, 3)]
    [InlineData(21, 13)]
    [InlineData(28, 90)]
    public void ColourRuns_RefuseOtherPictures(int at, byte value)
    {
        var picture = Picture();
        picture[at] = value;
        Assert.Throws<InvalidDataException>(() => Ultima4CgaPictures.ColourRuns(picture));
        Assert.Throws<InvalidDataException>(() => Ultima4CgaPictures.ColourRuns(Picture().AsSpan(0, 30)));
    }
}
