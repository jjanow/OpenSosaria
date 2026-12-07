using System.Buffers.Binary;

namespace OpenSosaria.Importer.Tests;

public class Apple2GsSoundSampleTests
{
    [Fact]
    public void DecodeKeepsTheNominalRatePitchChannelAndUnsignedSamples()
    {
        var resource = new byte[10 + 256 + 128];
        BinaryPrimitives.WriteUInt16LittleEndian(resource.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(resource.AsSpan(4), 0x9080);
        BinaryPrimitives.WriteUInt16LittleEndian(resource.AsSpan(6), 0xf003);
        BinaryPrimitives.WriteUInt16LittleEndian(resource.AsSpan(8), 6000);
        resource[10] = 32;
        resource[11] = 128;
        resource[10 + 255] = 250;
        resource[^1] = 255;

        var sample = Apple2GsSoundSample.Decode(resource);

        Assert.Equal(6000, sample.SampleRate);
        Assert.Equal((ushort)0x9080, sample.RelativePitch);
        Assert.Equal(3, sample.OutputChannel);
        Assert.Equal(resource[10..266], sample.Samples.ToArray());
    }

    [Theory]
    [InlineData(0, 0, 6000, 10)]
    [InlineData(1, 1, 6000, 266)]
    [InlineData(0, 2, 6000, 266)]
    [InlineData(0, 1, 0, 266)]
    public void DecodeRejectsMalformedResources(int format, int pages, int rate, int length)
    {
        var resource = new byte[length];
        BinaryPrimitives.WriteUInt16LittleEndian(resource, (ushort)format);
        BinaryPrimitives.WriteUInt16LittleEndian(resource.AsSpan(2), (ushort)pages);
        BinaryPrimitives.WriteUInt16LittleEndian(resource.AsSpan(8), (ushort)rate);

        Assert.Throws<InvalidDataException>(() => Apple2GsSoundSample.Decode(resource));
    }

    [Fact]
    public void DecodeRejectsTruncatedHeader()
    {
        Assert.Throws<InvalidDataException>(() => Apple2GsSoundSample.Decode(new byte[9]));
    }
}
