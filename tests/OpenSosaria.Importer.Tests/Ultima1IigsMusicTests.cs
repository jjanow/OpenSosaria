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

    // A synthetic program whose song table points every song at one of two invented instrument lists.
    private static byte[] SongProgram(Action<byte[]>? change = null)
    {
        var program = new byte[Ultima1IigsProgram.Length];
        const int listA = 0x9000, listB = 0x9010;
        Words(listA, 0x40, 1, 0x41, 5, Ultima1IigsProgram.ListEnd);
        Words(listB, 0x42, 0, Ultima1IigsProgram.ListEnd);
        for (var song = 0; song < 9; song++)
            Words(Ultima1IigsProgram.SongTable + Ultima1IigsProgram.SongEntryLength * song, 0x50 + song,
                (song == 3 ? listB : listA) - Ultima1IigsProgram.ProgramBase);
        change?.Invoke(program);
        return program;

        void Words(int offset, params int[] values)
        {
            for (var i = 0; i < values.Length; i++)
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(program.AsSpan(offset + 2 * i),
                    (ushort)values[i]);
        }
    }

    [Fact]
    public void TheSongTableGivesEachSongItsSequenceAndInstrumentList()
    {
        var songs = Ultima1IigsProgram.ReadSongs(SongProgram());

        Assert.Equal(Enum.GetValues<Ultima1IigsSong>(), songs.Select(song => song.Song));
        Assert.Equal(Enumerable.Range(0x50, 9).Select(id => (uint)id), songs.Select(song => song.Sequence));
        Assert.Equal(new (uint, int)[] { (0x40, 1), (0x41, 5) }, songs[0].Band);
        Assert.Equal(new (uint, int)[] { (0x42, 0) }, songs[(int)Ultima1IigsSong.Castles].Band);
    }

    [Theory]
    [InlineData(0x9010, 0xffff)] // an empty instrument list
    [InlineData(0x9002, 0x0040)] // an instrument number out of range
    [InlineData(0x9008, 0x0000)] // a zero resource ID where the list should end
    public void RefusesASongTableOutOfForm(int offset, int value)
    {
        var program = SongProgram(bytes =>
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), (ushort)value));

        Assert.Throws<InvalidDataException>(() => Ultima1IigsProgram.ReadSongs(program));
    }
}
