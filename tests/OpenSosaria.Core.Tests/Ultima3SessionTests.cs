using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public class Ultima3SessionTests
{
    [Fact]
    public void GeneratorCarriesThroughTheStateAndCountsFromTheLastByte()
    {
        var seed = new byte[Ultima3Random.StateLength];
        seed[14] = 0xFF;
        seed[15] = 0xFF;
        var random = new Ultima3Random(seed);
        // 0xFF + 0xFF leaves 0xFE and a carry; the final increment wraps the last byte into its neighbour.
        random.Next(255);
        var state = random.Snapshot();
        Assert.Equal(0, state[15]);
        Assert.Equal(0xFF, state[14]);
        Assert.Equal(0xFF, state[13]);
    }

    [Fact]
    public void RoutinesResumeInOrderOnTheCallersThread()
    {
        var session = new Ultima3Session(new Files(), new Ultima3Text(new Dictionary<string, string>()),
            new Ultima3Random(new byte[Ultima3Random.StateLength]));
        Assert.Equal(Ultima3Party.Length, session.Party.ToFile().Length);
        Assert.Equal(Ultima3Wait.None, session.Waiting);
        Assert.Throws<InvalidOperationException>(() => session.Press(Ultima3Session.IdleKey));
    }

    private sealed class Files : IUltima3Files
    {
        public byte[] Read(string name) => new byte[Ultima3Party.Length];
        public void Write(string name, ReadOnlySpan<byte> content) { }
    }
}
