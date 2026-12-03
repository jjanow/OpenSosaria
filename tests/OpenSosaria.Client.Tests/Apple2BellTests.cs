using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Apple2BellTests
{
    [Fact]
    public void BellTimingsMatchTheSpeakerTrace()
    {
        var bell = new ModuleTextToken.Control("bell");
        var pcm = Apple2Bell.Synthesize(
        [
            new ModuleTextToken.Text("Before"), bell, new ModuleTextToken.Text("abcd"), bell, bell,
            new ModuleTextToken.Text("After")
        ]);
        Assert.NotNull(pcm);

        var toneStarts = new List<int>();
        var toneEnds = new List<int>();
        var previous = (short)0;
        var polarityChanges = 0;
        for (var i = 0; i < pcm.Length / sizeof(short); i++)
        {
            var sample = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * sizeof(short)));
            if (previous == 0 && sample != 0)
                toneStarts.Add(i);
            if (previous != 0 && sample == 0)
                toneEnds.Add(i);
            if (previous != 0 && sample != 0 && previous != sample)
                polarityChanges++;
            previous = sample;
        }

        Assert.Equal([0, 5485, 10939], toneStarts);
        Assert.Equal([4925, 10410, 15864], toneEnds);
        Assert.Equal(3 * 191, polarityChanges);
    }
}
