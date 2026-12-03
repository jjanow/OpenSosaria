using System.Buffers.Binary;
using System.Text.Json;

namespace OpenSosaria.Importer.Tests;

public sealed class RetailEncodingTests
{
    [Fact]
    public void ReadsDataLiteralsAndSkipsQuotedComments()
    {
        var program = new ApplesoftProgram(SingleLine(
            [0x83, .. "  \" First \",\"Second\" "u8, (byte)':', 0xb2, .. " \"ignored\""u8]));

        var fields = program.Data(42, 2);

        Assert.True(program.Read(fields[0]).SequenceEqual(" First "u8));
        Assert.True(program.Read(fields[1]).SequenceEqual("Second"u8));
        Assert.Equal(new ApplesoftProgram.ByteRange(8, 7), fields[0]);
    }

    [Fact]
    public void RejectsAnInvalidLineTerminator()
    {
        var payload = SingleLine("X"u8);
        payload[^4] = 1;

        Assert.Throws<InvalidDataException>(() => new ApplesoftProgram(payload));
    }

    [Fact]
    public void PlottingUsesIntegerOperandsAndContinuesFromTheLastDot()
    {
        const byte plot = 0x93;
        const byte to = 0xc1;
        var program = new ApplesoftProgram(SingleLine(
            [.. "ABC%(1)"u8, ApplesoftProgram.Equal, .. "1.9:"u8,
             plot, .. "AB%(1),1"u8, to, .. "3,3:"u8, plot, to, .. "3,4"u8]));
        var plotter = new Apple2WhitePlotter();

        new ApplesoftDrawingOperands(program).Read(42, plotter);

        Assert.Equal(0b00110, plotter.Mask[40]);
        Assert.Equal(0b01100, plotter.Mask[80]);
        Assert.Equal(0b01000, plotter.Mask[120]);
        Assert.Equal(0b01000, plotter.Mask[160]);
    }

    [Fact]
    public void EncodesEqualWidthEditsToTextAndPrice()
    {
        using var original = JsonDocument.Parse("""{"entries":{"0":" First "},"offers":[{"price":12}]}""");
        using var edited = JsonDocument.Parse("""{"entries":{"0":" Other "},"offers":[{"price":34}]}""");

        Assert.Equal(" First "u8.ToArray(), RetailCodecs.Encode(RetailCodecs.Text, original.RootElement, "/entries/0"));
        Assert.Equal(" Other "u8.ToArray(), RetailCodecs.Encode(RetailCodecs.Text, edited.RootElement, "/entries/0"));
        Assert.Equal("12"u8.ToArray(), RetailCodecs.Encode(RetailCodecs.Integer, original.RootElement, "/offers/0/price"));
        Assert.Equal("34"u8.ToArray(), RetailCodecs.Encode(RetailCodecs.Integer, edited.RootElement, "/offers/0/price"));
    }

    [Fact]
    public void RoundTripsAnOperandLocationWithoutALiteralIndex()
    {
        var location = new AkalabethRetailResources.EncodingLocation("/offers/0/price", 42, "operand");
        using var metadata = new MemoryStream(RetailModuleFiles.Json(location));

        Assert.Equal(location, RetailModuleFiles.DecodeJson<AkalabethRetailResources.EncodingLocation>(metadata));
    }

    [Fact]
    public void ReencodesBellAndSignificantSpaces()
    {
        byte[] bytes = [.. " Text "u8, 7, 7, .. " more "u8];
        var table = JsonSerializer.SerializeToElement(new { entry = RetailCodecs.DecodeText(bytes) });

        Assert.Equal(bytes, RetailCodecs.Encode(RetailCodecs.Text, table, "/entry"));
    }

    [Fact]
    public void EncodesTheSharedIncrementAndTheAdditionalFoodIncrement()
    {
        using var table = JsonDocument.Parse("""
            {"offers":[{"quantity":8},{"quantity":3},{"quantity":3},{"quantity":3},{"quantity":3},{"quantity":3}]}
            """);

        Assert.Equal("3"u8.ToArray(), RetailCodecs.Encode(RetailCodecs.CommonQuantity, table.RootElement, "/offers"));
        Assert.Equal("5"u8.ToArray(), RetailCodecs.Encode(RetailCodecs.ExtraFoodQuantity, table.RootElement, "/offers"));
    }

    [Theory]
    [InlineData(8184)]
    [InlineData(8191)]
    public void TitlePagesPreserveScanlineOrderPhaseAndUnusedBytes(int length)
    {
        var page = new byte[length];
        page[0] = 0x81;
        page[0x400] = 0x82;
        page[0x80] = 0x83;
        page[0x28] = 0x84;
        page[0x1ff7] = 0x85;
        page[0x78] = 0x86;
        page[0x1f7f] = 0x87;
        if (length > 8184)
            page[^1] = 0x88;

        var (scanlines, padding) = AkalabethTitlePack.Decode(page);

        Assert.Equal(7680, scanlines.Length);
        Assert.Equal(0x81, scanlines[0]);
        Assert.Equal(0x82, scanlines[40]);
        Assert.Equal(0x83, scanlines[8 * 40]);
        Assert.Equal(0x84, scanlines[64 * 40]);
        Assert.Equal(0x85, scanlines[^1]);
        Assert.Equal(0x86, padding[0]);
        Assert.Equal(0x87, padding[503]);
        Assert.Equal(length - 7680, padding.Length);

        var rebuilt = new byte[length];
        AkalabethTitlePack.Encode(scanlines, padding, rebuilt);
        Assert.Equal(page, rebuilt);

        scanlines[64 * 40] ^= 0x80;
        AkalabethTitlePack.Encode(scanlines, padding, rebuilt);
        page[0x28] ^= 0x80;
        Assert.Equal(page, rebuilt);
    }

    private static byte[] SingleLine(ReadOnlySpan<byte> body)
    {
        // Link, line number, body, line terminator, end link and one trailing source byte.
        var payload = new byte[body.Length + 8];
        BinaryPrimitives.WriteUInt16LittleEndian(payload, (ushort)(0x0801 + body.Length + 5));
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(2), 42);
        body.CopyTo(payload.AsSpan(4));
        return payload;
    }
}
