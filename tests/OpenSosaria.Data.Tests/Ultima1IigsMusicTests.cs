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
    public void KeyRangesChooseTheFirstTopKeyAtOrAboveTheNote()
    {
        var low = new Ultima1IigsKey(72, [new(0xe000, 8192, 124, 3, 8, 25)]);
        var high = new Ultima1IigsKey(127, [new(0xc000, 8192, 124, 3, 0, 0)]);
        var instrument = new Ultima1IigsInstrument(2, [low, high]);

        Assert.Same(low, instrument.KeyFor(72));
        Assert.Same(high, instrument.KeyFor(73));
        Assert.Equal(8 + 25 / 60.0, low.Waves[0].RelativePitch, 6);
    }
}
