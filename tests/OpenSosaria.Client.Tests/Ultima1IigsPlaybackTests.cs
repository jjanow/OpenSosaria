using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public class Ultima1IigsPlaybackTests
{
    [Fact]
    public void LowRateSampleIsResampledToSignedPcmAtSupportedRate()
    {
        var playback = new Ultima1IigsPlayback(new Dictionary<uint, Ultima1IigsSample>
        {
            [3] = new(5500, new byte[] { 0, 255 })
        });

        var result = Assert.IsType<Ultima1SoundSample>(playback.GetSample(Ultima1SoundCue.BlockedMove));

        Assert.Equal(8000, result.SampleRate);
        Assert.Equal(6, result.Pcm.Length);
        Assert.Equal(short.MinValue, BinaryPrimitives.ReadInt16LittleEndian(result.Pcm));
        Assert.Equal((short)12112, BinaryPrimitives.ReadInt16LittleEndian(result.Pcm.AsSpan(2)));
        Assert.Equal((short)32512, BinaryPrimitives.ReadInt16LittleEndian(result.Pcm.AsSpan(4)));
        Assert.Null(playback.GetSample(Ultima1SoundCue.Allocation));
    }

    [Fact]
    public void SoundCuesThatShareAnOriginalSampleReuseTheConvertedWaveform()
    {
        var playback = new Ultima1IigsPlayback(new Dictionary<uint, Ultima1IigsSample>
        {
            [9] = new(10000, new byte[] { 128, 129 })
        });

        var trap = Assert.IsType<Ultima1SoundSample>(playback.GetSample(Ultima1SoundCue.Trap));
        var damaged = Assert.IsType<Ultima1SoundSample>(playback.GetSample(Ultima1SoundCue.PlayerDamaged));

        Assert.Same(trap.Pcm, damaged.Pcm);
        Assert.Equal(10000, trap.SampleRate);
        Assert.Equal(new byte[] { 0, 0, 0, 1 }, trap.Pcm);
    }
}
