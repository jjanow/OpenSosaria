using System.Buffers.Binary;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima1DosDungeonLinesTests
{
    private const int Data = 0x0d48 << 4;

    private static byte[] Image(Action<byte[]>? change = null)
    {
        var image = new byte[Data + 0x3820];
        void Word(int offset, int value) => BinaryPrimitives.WriteInt16LittleEndian(image.AsSpan(Data + offset), (short)value);
        for (var i = 0; i < 6; i++)
        {
            Word(0x3808 + 2 * i, 10 * i);
            Word(0x3814 + 2 * i, 5 * i);
        }
        for (var i = 0; i < 5; i++)
            Word(0x24bc + 2 * i, 100 + i);
        // Picture 0: a move, a line and the end marker; every other picture is empty.
        byte[] first = [0x7e, 0xfc, 0x02, 0x05, 0x80, 0x7f];
        first.CopyTo(image, Data + 0x1d10);
        image[Data + 0x1d10 + first.Length] = 0x7f;
        for (var i = 0; i < 30; i++)
            Word(0x2480 + 2 * i, i == 0 ? 0x1d10 : 0x1d10 + first.Length);
        change?.Invoke(image);
        return image;
    }

    [Fact]
    public void DecodesTablesAndSignedStrokes()
    {
        var art = Ultima1DosDungeonLines.Decode(Image());
        Assert.Equal([0, 10, 20, 30, 40, 50], art.ColumnInsets);
        Assert.Equal([100, 101, 102, 103, 104], art.Baselines);
        Assert.Equal([new(true, -4, 2), new(false, 5, -128)], art.Pictures[0]);
        Assert.Empty(art.Pictures[29]);
    }

    [Fact]
    public void RejectsPicturesOutsideTheirTableOrWithoutAnEnd() =>
        Assert.Throws<InvalidDataException>(() => Ultima1DosDungeonLines.Decode(Image(image =>
            BinaryPrimitives.WriteInt16LittleEndian(image.AsSpan(Data + 0x2480), 0x2480))));
}
