using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public class Ultima1IigsDungeonSpritesTests
{
    private const byte Untouched = Ultima1IigsDungeon.Untouched;

    // Screen address of row 1, bytes 2-3: pixels 4-7 of the second row.
    private const int Row1 = 0x2000 + 160 + 2;

    [Fact]
    public void DecodesEveryStoreFormIntoPlacedPixels()
    {
        byte[] first =
        [
            0xa9, 0x21, 0x43, 0x8d, Low(Row1), High(Row1), // fill 4321: pixels 2, 1, 4, 3
            0x9c, Low(Row1 + 160), High(Row1 + 160), // zero the word below
            0xad, Low(Row1 + 2), High(Row1 + 2), 0x29, 0xf0, 0x0f, 0x09, 0x00, 0x60,
            0x8d, Low(Row1 + 2), High(Row1 + 2), // masked: keep pixels 0 and 3, paint 0 at 1 and 6 at 2
            0xa9, 0xf0, 0x00, 0x1c, Low(Row1 + 162), High(Row1 + 162), // clear pixel 0 of the next word
            0xa9, 0x00, 0xf0, 0x0c, Low(Row1 + 164), High(Row1 + 164), // set pixel 2 of a third word
            0x6b
        ];
        var sprite = Ultima1IigsDungeonSprites.DecodeSprite(Picture(first));

        var frame = sprite.Frames[0];
        Assert.Equal((4, 1, 11, 2), (frame.X, frame.Y, frame.Width, frame.Height));
        Assert.Equal(new byte[]
        {
            2, 1, 4, 3, Untouched, 0, 6, Untouched, Untouched, Untouched, Untouched,
            0, 0, 0, 0, 0, Untouched, Untouched, Untouched, Untouched, Untouched, 15
        }, frame.Pixels.ToArray());
        Assert.All(sprite.Frames.Skip(1), empty => Assert.Equal(0, empty.Width));
        Assert.Equal(0xff_00_00u, sprite.Palette[1]);
    }

    [Fact]
    public void LaterRecordsDrawOverEarlierOnes()
    {
        byte[] first =
        [
            0xa9, 0x11, 0x11, 0x8d, Low(Row1), High(Row1),
            0xa9, 0x0f, 0x00, 0x1c, Low(Row1), High(Row1),
            0x6b
        ];
        var frame = Ultima1IigsDungeonSprites.DecodeSprite(Picture(first)).Frames[0];

        Assert.Equal(new byte[] { 1, 0, 1, 1 }, frame.Pixels.ToArray());
    }

    [Theory]
    [InlineData(new byte[] { 0x8d, 0x00, 0x30, 0x6b })] // store before any fill word
    [InlineData(new byte[] { 0xa9, 0x00, 0x00, 0x99, 0x00, 0x30, 0x6b })] // an indexed store
    [InlineData(new byte[] { 0xa9, 0x80, 0x00, 0x1c, 0x00, 0x30, 0x6b })] // a part-nibble bit mask
    [InlineData(new byte[] { 0xad, 0x00, 0x30, 0x29, 0xf0, 0x0f, 0x09, 0x05, 0x60, 0x8d, 0x02, 0x30, 0x6b })]
    [InlineData(new byte[] { 0xad, 0x00, 0x30, 0x29, 0x30, 0x0f, 0x09, 0x05, 0x60, 0x8d, 0x00, 0x30, 0x6b })]
    [InlineData(new byte[] { 0xad, 0x00, 0x30, 0x29, 0xf0, 0x0f, 0x09, 0x15, 0x60, 0x8d, 0x00, 0x30, 0x6b })]
    [InlineData(new byte[] { 0xad, 0x00, 0x30, 0x29, 0xf0, 0x0f, 0x09, 0x05, 0x60, 0x8d, 0x00, 0x30 })] // no end
    [InlineData(new byte[] { 0x9c, 0x00, 0x1f, 0x6b })] // below the screen
    [InlineData(new byte[] { 0x9c, 0xff, 0x9c, 0x6b })] // last byte past the screen
    [InlineData(new byte[] { 0x9c, 0x00, 0x30, 0x6b, 0x6b })] // data after the end record
    public void RejectsAnythingButTheKnownRecords(byte[] first)
    {
        Assert.Throws<InvalidDataException>(() => Ultima1IigsDungeonSprites.DecodeSprite(Picture(first)));
    }

    [Fact]
    public void RejectsEntriesThatDoNotFollowTheTable()
    {
        var picture = Picture([0x6b]);
        picture[32] = 0x2c;
        Assert.Throws<InvalidDataException>(() => Ultima1IigsDungeonSprites.DecodeSprite(picture));
    }

    // A picture whose first size holds the given records and whose other four sizes are empty.
    private static byte[] Picture(byte[] first)
    {
        const int start = 32 + 10;
        var picture = new List<byte>();
        for (var i = 0; i < 16; i++)
            picture.AddRange(i == 1 ? [0x00, 0x0f] : [0, 0]);
        var entry = start;
        foreach (var length in new[] { first.Length, 1, 1, 1, 1 })
        {
            picture.Add((byte)entry);
            picture.Add((byte)(entry >> 8));
            entry += length;
        }
        picture.AddRange(first);
        picture.AddRange([0x6b, 0x6b, 0x6b, 0x6b]);
        return [.. picture];
    }

    private static byte Low(int address) => (byte)address;
    private static byte High(int address) => (byte)(address >> 8);
}
