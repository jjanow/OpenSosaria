using System.Buffers.Binary;

namespace OpenSosaria.Client.Tests;

public sealed class PcSpeakerTests
{
    [Fact]
    public void SampleEdgesUseCumulativeSpeakerTime()
    {
        var pcm = PcSpeaker.Synthesize([249, 249, 249, 249]);

        var samples = Enumerable.Range(0, pcm.Length / sizeof(short)).Select(index =>
            BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(index * sizeof(short))));

        Assert.Equal(new short[] { 0, 0, 0, 4096, 4096, 0, 0, 0, 4096, 4096 }, samples);
    }
}
