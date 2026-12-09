namespace OpenSosaria.Data.Tests;

public class Ultima1IigsMusicTests
{
    [Fact]
    public void SequenceEventsAdvanceByTheirDelayBytes()
    {
        byte[] sequence = [0x92, 48, 127, 20, 0x82, 48, 0, 0x92, 55, 100, 0, 0xb2, 7, 90, 10, 0x40, 5, 0x00];

        var events = Ultima1IigsMusic.ParseSequence(sequence);

        Assert.Equal(
        [
            new(0, Ultima1IigsMusicEventKind.NoteOn, 2, 48, 127),
            new(20, Ultima1IigsMusicEventKind.NoteOff, 2, 48, 0),
            new(20, Ultima1IigsMusicEventKind.NoteOn, 2, 55, 100),
            new(20, Ultima1IigsMusicEventKind.Control, 2, 7, 90),
            new Ultima1IigsMusicEvent(35, Ultima1IigsMusicEventKind.Restart, 0, 0, 0)
        ], events);
        Assert.Equal(35, new Ultima1IigsMusic(events, new byte[1], []).Length);
    }

    [Theory]
    [InlineData(new byte[] { 0x92, 48 })]
    [InlineData(new byte[] { 0x92, 48, 127 })]
    [InlineData(new byte[] { 0x82, 48, 1 })]
    public void SequenceWithoutDelayOrRestartIsRejected(byte[] sequence)
    {
        Assert.Throws<InvalidDataException>(() => Ultima1IigsMusic.ParseSequence(sequence));
    }

    [Fact]
    public void WavelistsChooseTheFirstOfSevenTopKeysAtOrAboveTheNote()
    {
        var silent = new Ultima1IigsWave(0, 0, 0, 3, 0, 0);
        var envelope = new Ultima1IigsEnvelope(127, 31, 127, 31, 127, 31, 127, 31, 0, 31, 0, 31, 31, 0, 0, 0);
        var keys = Enumerable.Range(0, Ultima1IigsInstrument.WavelistCount)
            .Select(i => new Ultima1IigsKey(i switch { 0 => 72, 1 => 100, _ => 0 }, 0, 0, 0, silent, silent)).ToArray();
        var instrument = new Ultima1IigsInstrument(2, new(envelope, keys), new(envelope, keys));

        Assert.Equal(0, instrument.KeyIndexFor(72));
        Assert.Equal(1, instrument.KeyIndexFor(73));
        Assert.Equal(7, instrument.KeyIndexFor(101));
    }

    [Fact]
    public void PitchOffsetCountsOctavesSemitonesAndEvenFineSteps()
    {
        Assert.Equal(8 * 64 + 24, new Ultima1IigsWave(0xe000, 5, 124, 3, 8, 25).PitchOffset);
        Assert.Equal(768 + 2, new Ultima1IigsWave(0x600, 1, 92, 4, 0, 2).PitchOffset);
        Assert.Equal(-2 * 768 + 11 * 64 + 56, new Ultima1IigsWave(0x1000, 4, 124, 1, 11, 57).PitchOffset);
        Assert.Equal(8192, new Ultima1IigsWave(0xe000, 5, 124, 3, 8, 25).Size);
    }
}
