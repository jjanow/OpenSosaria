using System.Buffers.Binary;

namespace OpenSosaria.Importer;

/// <summary>An uncompressed Apple IIGS rSoundSample resource.</summary>
internal sealed record Apple2GsSoundSample(int SampleRate, ushort RelativePitch, int OutputChannel,
    ReadOnlyMemory<byte> Samples)
{
    internal const ushort ResourceType = 0x8024;
    private const int HeaderLength = 10;
    private const int PageLength = 256;
    private const int FormatOffset = 0;
    private const int WaveSizeOffset = 2;
    private const int RelativePitchOffset = 4;
    private const int OutputChannelOffset = 6;
    private const int SampleRateOffset = 8;
    private const int OutputChannelMask = 0x0f;

    internal static Apple2GsSoundSample Decode(ReadOnlyMemory<byte> resource)
    {
        if (resource.Length < HeaderLength)
            throw new InvalidDataException("Truncated Apple IIGS sampled sound header.");

        var header = resource.Span[..HeaderLength];
        if (BinaryPrimitives.ReadUInt16LittleEndian(header[FormatOffset..]) != 0)
            throw new InvalidDataException("Unsupported Apple IIGS sampled sound format.");

        var pages = BinaryPrimitives.ReadUInt16LittleEndian(header[WaveSizeOffset..]);
        var sampleLength = pages * PageLength;
        var payloadLength = resource.Length - HeaderLength;
        if (pages == 0 || payloadLength < sampleLength || payloadLength - sampleLength >= PageLength)
            throw new InvalidDataException("Apple IIGS sampled sound length does not match its declared page count.");
        var samples = resource.Slice(HeaderLength, sampleLength);

        var sampleRate = BinaryPrimitives.ReadUInt16LittleEndian(header[SampleRateOffset..]);
        if (sampleRate == 0)
            throw new InvalidDataException("Apple IIGS sampled sound has no nominal sample rate.");

        var relativePitch = BinaryPrimitives.ReadUInt16LittleEndian(header[RelativePitchOffset..]);
        var outputChannel = BinaryPrimitives.ReadUInt16LittleEndian(header[OutputChannelOffset..]) & OutputChannelMask;
        return new(sampleRate, relativePitch, outputChannel, samples);
    }
}
