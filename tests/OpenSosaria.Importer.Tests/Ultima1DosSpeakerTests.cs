using System.Buffers.Binary;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima1DosSpeakerTests
{
    [Fact]
    public void ReadsClockPeriodsFromTheRespectiveDosOverlays()
    {
        var generator = new byte[0x3f8e];
        var surface = new byte[0xaeb7];
        var chamber = new byte[0x3d8f];
        SetWord(generator, 0x3f85, 4);
        SetWord(generator, 0x3f8c, 512);
        SetWord(surface, 0xae6b, 3);
        SetWord(surface, 0xae72, 300);
        SetWord(surface, 0xae83, 2);
        SetWord(surface, 0xae8d, 350);
        (surface[0xae9e], surface[0xaeb3], surface[0xaeb6]) = (4, 246, 5);
        (chamber[0x3d76], chamber[0x3d8b], chamber[0x3d8e]) = (3, 9, 2);

        var cues = Ultima1DosSpeaker.Decode(generator, surface, chamber);

        Assert.Equal([9239, 9239, 9239, 9239], cues.Allocation);
        Assert.Equal([5423, 5423, 5423], cues.Rejection);
        Assert.Equal([6333, 6333], cues.Trap);
        Assert.Equal([4796, 4891, 122], cues.Donation);
        Assert.Equal([236, 274], cues.Kill);

        SetWord(generator, 0x3f85, 513);
        Assert.Throws<InvalidDataException>(() => Ultima1DosSpeaker.Decode(generator, surface, chamber));
    }

    private static void SetWord(byte[] image, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(offset), value);
}
