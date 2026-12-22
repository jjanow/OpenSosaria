using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2Pc98MusicEventKind;

namespace OpenSosaria.Client.Tests;

public class Ultima2Pc98MusicPlayerTests
{
    private const double ClocksPerMillisecond = Ym2203.ClockRate / 1000.0;

    private static Ultima2Pc98MusicEvent Play(byte note, byte duration) => new(Note, note, duration);

    private static Ultima2Pc98MusicEvent Set(Ultima2Pc98MusicEventKind kind, byte value) => new(kind, value, 0);

    /// <summary>A made-up instrument: algorithm 4, all rates and levels at their fastest and loudest.</summary>
    private static byte[] Instrument(byte algorithm = 4)
    {
        var voice = new byte[64];
        voice[10] = algorithm;
        voice[15] = 15;
        for (var item = 0; item < 4; item++)
            (voice[37 + item], voice[47 + item]) = (100, 1);
        return voice;
    }

    private static Ultima2Pc98Music Music(byte[] instrument, params Ultima2Pc98MusicEvent[][] tracks)
    {
        var all = Enumerable.Range(0, 6).Select(i => i < tracks.Length ? tracks[i] : []).ToArray();
        return new([.. Enumerable.Repeat(instrument, 16)], [.. Enumerable.Range(1, 10).Select(id => new Ultima2Pc98Song(id, all))]);
    }

    private static List<OpnWrite> Log(Ultima2Pc98Music music, double seconds, Action<Ultima2Pc98MusicPlayer>? start = null)
    {
        var writes = new List<OpnWrite>();
        var player = new Ultima2Pc98MusicPlayer(music, log: writes.Add);
        writes.Clear();
        (start ?? (item => item.Start(1)))(player);
        player.Render(new short[(int)(seconds * Ultima2Pc98MusicPlayer.SampleRate)]);
        return writes;
    }

    private static OpnWrite[] KeyOns(IEnumerable<OpnWrite> writes) =>
        [.. writes.Where(write => write.Register == 0x28 && write.Value > 15)];

    [Fact]
    public void ANoteLastsItsDurationAndIsReleasedByTheGate()
    {
        // Tempo 100: reload 336, one unit every 12.4 ms.
        var writes = Log(Music(Instrument(), [Set(ControlFA, 100), Set(ControlE2, 103), Play(60, 8), Play(57, 8), Play(60, 8)]), 0.9);
        var keys = KeyOns(writes);
        var unit = (1024 - 336) * 72 / ClocksPerMillisecond;
        // The BIOS may lose a timer overflow, which adds a unit.
        Assert.InRange((keys[2].Clock - keys[1].Clock) / ClocksPerMillisecond, 8 * unit - 0.5, 9 * unit + 0.5);
        // Gate 3 holds the key for half of the note.
        var release = writes.First(write => write.Register == 0x28 && write.Value == 0 && write.Clock > keys[1].Clock);
        Assert.InRange((release.Clock - keys[1].Clock) / ClocksPerMillisecond, 4 * unit - 0.5, 5 * unit + 0.5);
        // A of octave 4: block 4, frequency number 1038.
        Assert.Contains(writes, write => write.Register == 0xa4 && write.Value == (4 << 3 | 1038 >> 8));
        Assert.Contains(writes, write => write.Register == 0xa0 && write.Value == (1038 & 0xff));
    }

    [Fact]
    public void VolumeSetsOnlyTheCarriersOfTheAlgorithm()
    {
        var writes = Log(Music(Instrument(), [Set(ControlFA, 100), Set(ControlE2, 86), Play(57, 8)]), 0.6);
        var key = KeyOns(writes)[0].Clock;
        // Written 4, 3, 2, 1. 80 - 5 = 75 is attenuation 52 on operators 2 and 4; the modulators keep the instrument's 27.
        Assert.Equal(new byte[] { 52, 27, 52, 27 }, writes.Where(write => write.Clock > key &&
            write.Register is 0x40 or 0x44 or 0x48 or 0x4c).Take(4).Select(write => write.Value));
    }

    [Fact]
    public void AnSsgTrackPlaysAnOctaveAboveTheSameFmNote()
    {
        var music = Music(Instrument(), [Set(ControlFA, 100), Play(57, 8)], [], [], [Play(57, 8)]);
        var writes = Log(music, 0.6);
        var low = writes.Last(write => write.Register == 0).Value;
        var high = writes.Last(write => write.Register == 1).Value;
        Assert.Equal(2272 >> 4, high << 8 | low);
        Assert.Contains(writes, write => write.Register == 8 && write.Value == 8);
        Assert.Contains(writes, write => write.Register == 7 && write.Value == 0xbe);
    }

    [Fact]
    public void ARestIsSilentAndTheSongRepeats()
    {
        var music = Music(Instrument(), [Set(ControlFA, 100), Play(57, 4), new(Rest, 0, 12)]);
        var keys = KeyOns(Log(music, 2));
        Assert.True(keys.Length > 4);
        var gaps = Enumerable.Range(1, keys.Length - 1)
            .Select(i => (keys[i].Clock - keys[i - 1].Clock) / ClocksPerMillisecond).ToArray();
        // Sixteen units of 12.4 ms, then up to 40 ms and a tick before the programs start the song again.
        Assert.All(gaps, gap => Assert.InRange(gap, 198, 270));
    }

    [Fact]
    public void ASlowTempoCountsSeveralTimerOverflowsPerUnit()
    {
        // Tempo 40 does not fit timer A: two overflows of 864 counts make one unit.
        var music = Music(Instrument(), [Set(ControlFA, 40), Play(57, 8), Play(57, 8), Play(57, 8)]);
        var keys = KeyOns(Log(music, 1));
        Assert.InRange((keys[2].Clock - keys[1].Clock) / ClocksPerMillisecond, 249, 266);
    }

    [Fact]
    public void VibratoRewritesThePitchAroundTheNote()
    {
        var voice = Instrument();
        // Triangle, no delay count beyond the first step, speed 3000, depth 40 at sensitivity 1.
        (voice[20], voice[25], voice[30], voice[31], voice[36], voice[46]) = (2, 1, 3000 & 0xff, 3000 >> 8, 40, 1);
        var writes = Log(Music(voice, [Set(ControlFA, 100), Play(57, 80)]), 1.2);
        var pitches = writes.Where(write => write.Register == 0xa0).Select(write => (int)write.Value).ToArray();
        Assert.True(pitches.Length > 50);
        Assert.InRange(pitches.Max() - (1038 & 0xff), 5, 14);
        Assert.InRange((1038 & 0xff) - pitches.Min(), 0, 14);
    }

    [Fact]
    public void AskingForTheCurrentSongChangesNothingAndStopSilencesIt()
    {
        var player = new Ultima2Pc98MusicPlayer(Music(Instrument(), [Set(ControlFA, 100), Play(57, 200)]));
        Assert.Equal(0, player.CurrentSong);
        player.Start(3);
        var samples = new short[48_000];
        player.Render(samples);
        Assert.Contains(samples, sample => Math.Abs((int)sample) > 200);
        var writes = new List<OpnWrite>();
        var logged = new Ultima2Pc98MusicPlayer(Music(Instrument(), [Play(57, 200)]), log: writes.Add);
        logged.Start(3);
        var count = writes.Count;
        logged.Start(3);
        Assert.Equal(count, writes.Count);
        player.Stop();
        Assert.Equal(0, player.CurrentSong);
        player.Render(samples);
        player.Render(samples);
        Assert.All(samples, sample => Assert.Equal(0, sample));
        Assert.Throws<ArgumentOutOfRangeException>(() => player.Start(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => player.Start(11));
    }

    [Fact]
    public void ChangingSongsMidNoteStartsTheNextOneLikeAFreshStart()
    {
        var music = Music(Instrument(), [Set(ControlFA, 100), Play(57, 80)], [Play(60, 80)], [], [Play(62, 80)]);
        // From the chip reset (timers loaded with nothing enabled) on.
        static (long, byte, byte)[] FromReset(List<OpnWrite> writes)
        {
            var reset = writes.FindLastIndex(write => write.Register == 0x26 && write.Value == 0xe3);
            return [.. writes.Skip(reset).Take(400).Select(write =>
                (write.Clock - writes[reset].Clock, write.Register, write.Value))];
        }
        // Timer B's divider never stops, so only starts at the same step of it can be equal.
        static long Phase(List<OpnWrite> writes) =>
            writes.FindLast(write => write.Register == 0x27 && write.Value == 0x33).Clock / 72 % 16;
        List<OpnWrite> Changed(int samples) => Log(music, 0.7, player =>
        {
            player.Start(1);
            player.Render(new short[samples]);
            player.Start(2);
        });
        var first = Log(music, 0.7, player => player.Start(2));
        var fresh = FromReset(first);
        var changed = FromReset(Enumerable.Range(0, 64).Select(extra => Changed(30_000 + extra))
            .First(writes => Phase(writes) == Phase(first)));
        Assert.Equal(400, fresh.Length);
        Assert.Equal(fresh, changed);
    }

    [Fact]
    public void TheStreamDoesNotDependOnTheBufferSize()
    {
        var music = Music(Instrument(), [Set(ControlFA, 100), Play(57, 8), Play(64, 8)]);
        var (whole, pieces) = (new Ultima2Pc98MusicPlayer(music), new Ultima2Pc98MusicPlayer(music));
        whole.Start(1);
        pieces.Start(1);
        var expected = new short[48_000];
        whole.Render(expected);
        var actual = new short[expected.Length];
        for (var start = 0; start < actual.Length; start += 731)
            pieces.Render(actual.AsSpan(start, Math.Min(731, actual.Length - start)));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void TimersLoseAnOverflowWhileTheirFlagIsDisabled()
    {
        var timers = new OpnTimers();
        timers.Write(0, 0x24, 0xff);
        timers.Write(0, 0x25, 3);
        timers.Write(0, 0x26, 0xff);
        // Reload 1023 and 255 overflow every 72 and 1,152 clocks.
        timers.Write(0, 0x27, 0x0f);
        Assert.Equal(72, timers.NextFlag);
        timers.Advance(72);
        Assert.Equal(OpnTimers.FlagA, timers.Flags);
        timers.Write(73, 0x27, 0x13);
        timers.Advance(1152);
        Assert.Equal(0, timers.Flags);
        timers.Write(1153, 0x27, 0x0b);
        timers.Advance(2304);
        Assert.Equal(OpnTimers.FlagB, timers.Flags);
    }

    [Theory]
    [InlineData(0, 1152)]
    [InlineData(71, 1152)]
    [InlineData(72, 1080)]
    [InlineData(15 * 72, 72)]
    [InlineData(16 * 72, 1152)]
    public void TimerBStartsWithinAStepOfItsFreeRunningDivider(int start, int untilFlag)
    {
        var timers = new OpnTimers();
        timers.Write(start, 0x26, 0xff);
        timers.Write(start, 0x27, 0x0a);
        Assert.Equal(start + untilFlag, timers.NextFlag);
        // Later overflows are whole periods apart.
        timers.Advance(timers.NextFlag);
        Assert.Equal(start + untilFlag + 1152, timers.NextFlag);
    }

    [Fact]
    public void VibratoOnALeadingRestWritesThePitchOfTheSongBefore()
    {
        var voice = Instrument();
        (voice[20], voice[25], voice[30], voice[31], voice[36], voice[46]) = (2, 1, 3000 & 0xff, 3000 >> 8, 40, 1);
        Ultima2Pc98Song Song(int id, params Ultima2Pc98MusicEvent[] events) =>
            new(id, [.. Enumerable.Range(0, 6).Select(index => index == 0 ? events : [])]);
        var music = new Ultima2Pc98Music([.. Enumerable.Repeat(voice, 16)],
            [Song(1, Set(ControlFA, 100), Play(57, 80)), Song(2, Set(ControlFA, 100), new(Rest, 0, 80))]);
        static int[] Pitches(List<OpnWrite> writes) => [.. writes.Skip(writes.FindLastIndex(write =>
            write.Register == 0x26 && write.Value == 0xe3)).Where(write => write.Register == 0xa0).Select(write => (int)write.Value)];

        var after = Pitches(Log(music, 1.2, player =>
        {
            player.Start(1);
            player.Render(new short[48_000]);
            player.Start(2);
        }));
        Assert.True(after.Length > 20);
        Assert.All(after, pitch => Assert.InRange(pitch - (1038 & 0xff), -14, 14));
        // With no song before it there is no pitch to keep.
        Assert.All(Pitches(Log(music, 1.2, player => player.Start(2))), pitch => Assert.Equal(0, pitch));
    }

    [Fact]
    public void SilencingAnOldSongCountsCarriersOfTheTrackHandledBefore()
    {
        var music = new Ultima2Pc98Music([Instrument(0), Instrument()], [new(1,
            [[Set(Voice, 1), Play(57, 80)], [Set(Voice, 0), Play(57, 80)], [Set(Voice, 1), Play(57, 80)], [], [], []])]);
        var writes = Log(music, 0.1, player =>
        {
            player.Start(1);
            player.Render(new short[48_000]);
            player.Stop();
        });
        // Every change writes the channel's voice again: its carriers' levels, and six more. Algorithm 4 has two carriers
        // and algorithm 0 one. An interrupt leaves the count at one, then each channel gets that of the one before.
        var voices = writes.Take(writes.FindLastIndex(write => write.Register == 0x8e))
            .Where(write => write.Register is >= 0xb0 and <= 0xb2).Select(write => write.Register - 0xb0).TakeLast(22);
        Assert.Equal([.. Enumerable.Repeat(0, 7), .. Enumerable.Repeat(1, 8), .. Enumerable.Repeat(2, 7)], voices);
    }
}
