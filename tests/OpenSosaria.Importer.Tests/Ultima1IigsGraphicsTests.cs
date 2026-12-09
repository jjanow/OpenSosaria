namespace OpenSosaria.Importer.Tests;

public class Ultima1IigsGraphicsTests
{
    [Fact]
    public void UnpackCopiesLiteralsAndOverlappingMatches()
    {
        // Literals 1 and 2, a three-byte match from two back that overlaps itself, literals 7, 8 and 9,
        // then a three-byte match from five back.
        byte[] source = [11, 0, 0b0011_1011, 1, 2, 0xfe, 0x0f, 7, 8, 9, 0xfb, 0x0f];

        Assert.Equal(new byte[] { 1, 2, 1, 2, 1, 7, 8, 9, 2, 1, 7 }, Ultima1IigsGraphics.Unpack(source));
    }

    [Theory]
    [InlineData(new byte[] { 4 })]
    [InlineData(new byte[] { 2, 0, 0b0000_0001, 5 })]
    [InlineData(new byte[] { 3, 0, 0b0000_0000, 0xff, 0x0f })]
    [InlineData(new byte[] { 1, 0, 0b0000_0001, 5, 6 })]
    public void UnpackRejectsTruncatedOrInvalidStreams(byte[] source)
    {
        Assert.Throws<InvalidDataException>(() => Ultima1IigsGraphics.Unpack(source));
    }
}
