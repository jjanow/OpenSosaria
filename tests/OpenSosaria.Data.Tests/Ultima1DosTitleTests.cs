using System.Buffers.Binary;
using System.Text;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima1DosTitleTests
{
    private const int DataOffset = 0x3ed0;

    [Fact]
    public void DissolveVisitsEveryCellButZeroOnce()
    {
        var title = MakeTitle(Ultima1DosTitleLayout.Decode(MakeLoadImage()));
        var steps = title.DissolveSteps();
        Assert.Equal(4095, steps.Length);
        Assert.Equal(1, steps[0]);
        var cells = steps.Where(cell => cell >= 0).ToArray();
        Assert.Equal(Ultima1DosTitle.DissolveCells - 1, cells.Length);
        Assert.Equal(Enumerable.Range(1, Ultima1DosTitle.DissolveCells - 1), cells.Order());
    }

    [Fact]
    public void DecodesLogoTablesPennantsAndCaptions()
    {
        var (logo, pennants, panels) = Ultima1DosTitleLayout.Decode(MakeLoadImage());
        var title = MakeTitle((logo, pennants, panels));
        Assert.True(title.LogoPixel(0, 1));
        Assert.True(title.LogoPixel(198, 1));
        Assert.True(title.LogoPixel(199, 1));
        Assert.False(title.LogoPixel(200, 1));
        Assert.False(title.LogoPixel(0, 0));
        Assert.Equal(1, pennants[0]);
        Assert.Equal(0, pennants[1]);
        Assert.Equal(1, pennants[(7 + 6) * 7 + 6]);
        Assert.Equal("Caption", Assert.Single(panels.Publisher).Text);
        Assert.Equal((14, 13, 11), (panels.Publisher[0].Column, panels.Publisher[0].Row, panels.Publisher[0].Color));
        Assert.Equal(4, panels.Transition.Length);
        Assert.Equal(0xca0, panels.DissolveTaps);
        Assert.Equal(2, title.CastleColor(5));
        Assert.Equal(9, title.CastleColor(13));
        Assert.Equal(0, title.CastleColor(0));
        Assert.Equal([(0, 1), (69, 1)], title.DissolveCellPixels(Ultima1DosTitle.DissolveColumns).ToArray());
    }

    [Fact]
    public void RejectsAnUnexpectedDataSegmentLoad()
    {
        var image = MakeLoadImage();
        image[1] = 0;
        Assert.Throws<InvalidDataException>(() => Ultima1DosTitleLayout.Decode(image));
    }

    [Fact]
    public void DecodesTheDeathSkullMostSignificantBitFirst()
    {
        var image = new byte[0xd480 + 0x1a14 + 95 * 8];
        image[0xd480 + 0x1a14 + 1] = 0x80;          // row 0, first word, bit 15: column 0
        image[0xd480 + 0x1a14 + 94 * 8 + 6] = 0x01; // row 94, last word, bit 0: column 63
        var pixels = Ultima1DosDeathLayout.Decode(image);
        Assert.Equal(64 * 95, pixels.Length);
        Assert.Equal(1, pixels[0]);
        Assert.Equal(1, pixels[94 * 64 + 63]);
        Assert.Equal(2, pixels.Sum(pixel => pixel));
    }

    [Theory]
    [InlineData(-5, 12)]
    [InlineData(0, 12)]
    [InlineData(99, 12)]
    [InlineData(100, 11)]
    [InlineData(9999, 11)]
    public void DrawsHitsAndFoodBelowOneHundredInLightRed(short value, int color) =>
        Assert.Equal(color, Ultima1DosStatus.HitsOrFoodColor(value));

    [Fact]
    public void DrawsTheSkullAndStationInWhite()
    {
        Assert.Equal(15, Ultima1DosDeath.Color);
        Assert.Equal(15, Ultima1DosFlightArt.EgaStationColors[3]);
    }

    private static Ultima1DosTitle MakeTitle((byte[] Logo, byte[] Pennants, Ultima1DosTitlePanels Panels) decoded) =>
        new(new(Ultima1DosTitle.LogoWidth, Ultima1DosTitle.LogoHeight, 1, decoded.Logo),
            new(7, 7, 3, decoded.Pennants), decoded.Panels);

    private static byte[] MakeLoadImage()
    {
        var image = new byte[DataOffset + 0x4a00];
        image[0] = 0xb8;
        image[1] = 0xed;
        image[2] = 0x03;
        var data = image.AsSpan(DataOffset);
        const int blank = 0x1000, leftRow = 0x1100, rightRow = 0x1200;
        data.Slice(blank, 200).Fill((byte)' ');
        data.Slice(leftRow, 200).Fill((byte)' ');
        data.Slice(rightRow, 77).Fill((byte)' ');
        data[leftRow] = (byte)'*';
        data[leftRow + 69] = (byte)'*';
        data[leftRow + 198] = (byte)'*';
        data[rightRow] = (byte)'*';
        for (var row = 0; row < 64; row++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(data[(0x3262 + row * 2)..], (ushort)(row == 1 ? leftRow : blank));
            BinaryPrimitives.WriteUInt16LittleEndian(data[(0x4320 + row * 2)..], (ushort)(row == 1 ? rightRow : blank));
        }
        BinaryPrimitives.WriteUInt16LittleEndian(data[(0x43a0 + 10 * 2)..], 0xca0);
        data[0x49bc + 5] = 0x22;
        data[0x49bc + 13] = 0x39;
        data[0x0124] = 1;
        data[0x0164 + 6 * 8 + 6] = 1;
        foreach (var (offset, text) in new[]
        {
            (0x453e, "Caption"), (0x44b2, "...a"), (0x44cf, "b"), (0x44ec, "c"), (0x4509, "d"), (0x4524, "e"),
            (0x43c0, "f"), (0x43e7, "g"), (0x440a, "h"), (0x441f, "i")
        })
            Encoding.ASCII.GetBytes(text).CopyTo(data[offset..]);
        return image;
    }
}
