using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public class Ultima1IigsMusicSynthTests
{
    private static readonly Ultima1IigsWave Silent = new(0, 0, 0, 3, 0, 0);

    private static Ultima1IigsInstrument Instrument(Ultima1IigsEnvelope envelope, Ultima1IigsKey key)
    {
        var keys = Enumerable.Repeat(key, Ultima1IigsInstrument.WavelistCount).ToArray();
        var quiet = Enumerable.Repeat(new Ultima1IigsKey(127, 0, 1, 0, Silent, Silent), 8).ToArray();
        return new(2, new(envelope, keys), new(envelope, quiet));
    }

    private static short[] Samples(byte[] pcm) => Enumerable.Range(0, pcm.Length / 2)
        .Select(i => BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 2))).ToArray();

    [Fact]
    public void FrequencyFollowsTheToolsTenOctaveTable()
    {
        // Note 69 with no offset: step 2208 is block 5, position 288 of the top-octave table.
        Assert.Equal(1098, Ultima1IigsMusicSynth.Frequency(69 * 64));
        Assert.InRange(Ultima1IigsMusicSynth.Frequency(69 * 64) - 2 * Ultima1IigsMusicSynth.Frequency(57 * 64), 0, 1);
        // Note 60 tuned up 18/64: table entry 9 is 21247 in the tool, one below the smooth curve, so block 5 gives 663.
        Assert.Equal(663, Ultima1IigsMusicSynth.Frequency(60 * 64 + 18));
        Assert.Equal(0, Ultima1IigsMusicSynth.Resolution(1));
        Assert.Equal(5, Ultima1IigsMusicSynth.Resolution(5));
    }

    [Fact]
    public void NotesOutsideThirtySixToNinetySixAreFoldedIntoThatRange()
    {
        Assert.Equal(41, Ultima1IigsMusicSynth.FoldNote(29));
        Assert.Equal(36, Ultima1IigsMusicSynth.FoldNote(0));
        Assert.Equal(96, Ultima1IigsMusicSynth.FoldNote(96));
        Assert.Equal(85, Ultima1IigsMusicSynth.FoldNote(97));
    }

    [Fact]
    public void VelocityAndDecayGainsFollowTheToolsRules()
    {
        Assert.Equal(125, Ultima1IigsMusicSynth.VelocityFactor(0, 127));
        Assert.Equal(97, Ultima1IigsMusicSynth.VelocityFactor(0, 95));
        Assert.Equal(127, Ultima1IigsMusicSynth.VelocityFactor(10, 1));
        Assert.Equal(0, Ultima1IigsMusicSynth.DecayGainSteps(38));
        Assert.Equal(4, Ultima1IigsMusicSynth.DecayGainSteps(48));
        Assert.Equal(70, Ultima1IigsMusicSynth.DecayGainSteps(127));
        Assert.Equal(32767, Ultima1IigsMusicSynth.RateStep(31));
    }

    [Fact]
    public void EnvelopeRatesUseTheToolsOwnSteps()
    {
        // Spot values of MIDI Synth's step table: the slowest rate, a middle one and the two fastest.
        Assert.Equal(12, Ultima1IigsMusicSynth.RateStep(0));
        Assert.Equal(303, Ultima1IigsMusicSynth.RateStep(15));
        Assert.Equal(16383, Ultima1IigsMusicSynth.RateStep(30));
        var steps = Enumerable.Range(0, 32).Select(Ultima1IigsMusicSynth.RateStep).ToArray();
        Assert.True(steps.Zip(steps.Skip(1)).All(pair => pair.First < pair.Second));
    }

    [Fact]
    public void AHeldNoteSoundsUntilItsReleaseFallsBelowTheEndLevel()
    {
        var waves = new byte[0x10000];
        for (var i = 0; i < 256; i++)
            waves[i] = (byte)(i < 128 ? 255 : 1);
        // Instant attack, held at full level, release to zero at rate 20 (0.18 s full scale).
        var envelope = new Ultima1IigsEnvelope(127, 31, 127, 31, 127, 31, 127, 31, 0, 20, 0, 31, 31, 0, 0, 0);
        var loop = new Ultima1IigsKey(127, 0, 0, 0, new(0, 0, 127, 3, 0, 0), Silent);
        var events = Ultima1IigsMusic.ParseSequence([0x92, 69, 127, 60, 0x82, 69, 120, 0x00]);
        var music = new Ultima1IigsMusic(events, waves, [Instrument(envelope, loop)]);

        var samples = Samples(Ultima1IigsMusicSynth.RenderSeconds(music, 2.5));

        var rate = Ultima1IigsMusicSynth.SampleRate;
        Assert.Contains(samples.Skip(rate / 10).Take(rate / 2), sample => sample != 0);
        // The release takes under 0.2 s; the voice is silent well before the song restarts at 3 s.
        Assert.All(samples.Skip(rate * 3 / 2).Take(rate / 2), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void ConfigurationThreeHandsAOneShotAttackToALoopingB()
    {
        var waves = new byte[0x10000];
        Array.Fill(waves, (byte)200, 0, 256);
        Array.Fill(waves, (byte)60, 0x100, 256);
        var envelope = new Ultima1IigsEnvelope(127, 31, 127, 31, 127, 31, 127, 31, 0, 31, 0, 31, 31, 0, 0, 0);
        var attackThenLoop = new Ultima1IigsKey(127, 3, 0, 0, new(0, 0, 127, 0, 0, 0), new(0x100, 0, 127, 0, 0, 0));
        var events = Ultima1IigsMusic.ParseSequence([0x92, 69, 127, 120, 0x00]);
        var music = new Ultima1IigsMusic(events, waves, [Instrument(envelope, attackThenLoop)]);

        var samples = Samples(Ultima1IigsMusicSynth.RenderSeconds(music, 1));

        var sounding = samples.Where(sample => sample != 0).ToArray();
        Assert.True(sounding[0] > 0, "A plays first");
        Assert.True(sounding[^1] < 0, "B loops after A ends");
    }
}

public class Ultima1IigsMusicSelectorTests
{
    [Fact]
    public void TheTitlePlaysItsSongAndTheMenuIsSilent()
    {
        var selector = new Ultima1IigsMusicSelector();

        Assert.Equal(Ultima1IigsSong.Title, selector.Select(null, onTitle: true));
        Assert.Null(selector.Select(null, onTitle: false));
        Assert.Null(selector.Current);
    }
}
