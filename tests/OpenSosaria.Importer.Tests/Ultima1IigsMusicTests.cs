namespace OpenSosaria.Importer.Tests;

public class Ultima1IigsMusicTests
{
    [Fact]
    public void InstrumentKeysAndWaveBlocksAreReadIntoSoundRam()
    {
        var resource = new byte[0x120 + 2 + 6 + 4];
        // One key range up to the top key, with a 1 KiB table at page 0x10 and a 256-byte one at page 0x20.
        byte[] key = [0x7f, 3, 0, 0, 0x10, 2, 0x7c, 3, 8, 25, 0x20, 0, 0x5c, 4, 0, 2];
        key.CopyTo(resource, 0x10);
        resource[0x120] = 1;
        byte[] block = [0x28, 0x01, 0x00, 0x10, 0x04, 0x00];
        block.CopyTo(resource, 0x122);
        resource[^4] = 1;
        resource[^1] = 4;
        var ram = new byte[0x10000];

        var instrument = Ultima1IigsMusic.ReadInstrument(resource, 2, ram);

        var waves = Assert.Single(instrument.Keys).Waves;
        Assert.Equal(new Ultima1IigsMusic.Wave(0x1000, 1024, 0x7c, 3, 8, 25), waves[0]);
        Assert.Equal(new Ultima1IigsMusic.Wave(0x2000, 256, 0x5c, 4, 0, 2), waves[1]);
        Assert.Equal(new byte[] { 1, 0, 0, 4 }, ram[0x1000..0x1004]);
    }

    [Fact]
    public void InstrumentWithoutAFinalKeyRangeIsRejected()
    {
        var resource = new byte[0x122];
        resource[0x10] = 60;
        Assert.Throws<InvalidDataException>(() => Ultima1IigsMusic.ReadInstrument(resource, 2, new byte[0x10000]));
    }
}
