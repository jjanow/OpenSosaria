using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public class Ultima1IigsMusicSynthTests
{
    [Fact]
    public void NotesPlayTheirKeyRangeWaveForTheSequenceLength()
    {
        var waves = new byte[0x10000];
        for (var i = 0; i < 256; i++)
            waves[i] = (byte)(i < 128 ? 255 : 0);
        var instrument = new Ultima1IigsInstrument(2, [new(127, [new(0, 256, 127, 3, 0, 0)])]);
        var events = Ultima1IigsMusic.ParseSequence([0x92, 69, 127, 60, 0x82, 69, 60, 0x00]);

        var pcm = Ultima1IigsMusicSynth.Render(new Ultima1IigsMusic(events, waves, [instrument]));

        Assert.Equal(2 * Ultima1IigsMusicSynth.SampleRate * sizeof(short), pcm.Length);
        var samples = Enumerable.Range(0, pcm.Length / 2)
            .Select(i => BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 2))).ToArray();
        Assert.Contains(samples.Take(Ultima1IigsMusicSynth.SampleRate), sample => sample != 0);
        Assert.All(samples.Skip(Ultima1IigsMusicSynth.SampleRate + 2000), sample => Assert.Equal(0, sample));
    }
}
