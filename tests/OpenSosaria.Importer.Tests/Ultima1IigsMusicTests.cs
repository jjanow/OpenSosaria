using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public class Ultima1IigsMusicTests
{
    [Fact]
    public void InstrumentRecordsDecodeEnvelopesWavelistsAndWaveBlocks()
    {
        var resource = new byte[0x120 + 2 + 6 + 4];
        byte[] envelope = [0x7c, 0x1f, 0x7c, 0x1f, 0x7c, 0x1f, 0, 5, 0, 12, 0, 31, 31, 1, 0, 1];
        envelope.CopyTo(resource, 0);
        // Wavelist 1: top key 72, configuration 3, an 8 KiB attack at page e0 and a 512-byte loop at page 06.
        byte[] key = [72, 3, 0, 0, 0xe0, 5, 0x7c, 3, 8, 25, 0x06, 1, 0x5c, 4, 0, 2];
        key.CopyTo(resource, 0x10);
        resource[0x90 + 0x10 + 2] = 1;
        resource[0x120] = 1;
        byte[] block = [0x28, 0x01, 0x00, 0x10, 0x04, 0x00];
        block.CopyTo(resource, 0x122);
        resource[^4] = 1;
        resource[^1] = 4;
        var ram = new byte[0x10000];

        var instrument = Ultima1IigsMusic.ReadInstrument(resource, 2, ram);

        Assert.Equal(2, instrument.Number);
        Assert.Equal(new Ultima1IigsEnvelope(124, 31, 124, 31, 124, 31, 0, 5, 0, 12, 0, 31, 31, 1, 0, 1),
            instrument.First.Envelope);
        var first = instrument.First.Keys[0];
        Assert.Equal((72, 3, 0, 0), (first.TopKey, first.Config, first.Channel, first.Detune));
        Assert.Equal(new Ultima1IigsWave(0xe000, 5, 0x7c, 3, 8, 25), first.A);
        Assert.Equal(new Ultima1IigsWave(0x0600, 1, 0x5c, 4, 0, 2), first.B);
        Assert.Equal(8, instrument.Second.Keys.Count);
        Assert.Equal(1, instrument.Second.Keys[0].Channel);
        Assert.Equal(new byte[] { 1, 0, 0, 4 }, ram[0x1000..0x1004]);
    }

    [Fact]
    public void OutOfRangeInstrumentValuesAreRejected()
    {
        var resource = new byte[0x122];
        resource[0x10 + 1] = 6;
        Assert.Throws<InvalidDataException>(() => Ultima1IigsMusic.ReadInstrument(resource, 2, new byte[0x10000]));
    }

    [Fact]
    public void EverySongHasASequenceAndInstrumentList()
    {
        Assert.Equal(Enum.GetValues<Ultima1IigsSong>(), Ultima1IigsMusic.Songs.Select(song => song.Song));
        Assert.All(Ultima1IigsMusic.Songs, song => Assert.NotEmpty(song.Band));
    }
}
