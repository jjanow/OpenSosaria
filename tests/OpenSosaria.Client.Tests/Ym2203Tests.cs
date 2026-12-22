namespace OpenSosaria.Client.Tests;

public class Ym2203Tests
{
    private const int Rate = Ym2203.SampleRate;

    private static short[] Render(Ym2203 chip, double seconds)
    {
        var samples = new short[(int)(seconds * Rate)];
        chip.Render(samples);
        return samples;
    }

    private static double Level(ReadOnlySpan<short> samples)
    {
        double sum = 0;
        foreach (var sample in samples)
            sum += (double)sample * sample;
        return Math.Sqrt(sum / samples.Length);
    }

    private static double Frequency(short[] samples)
    {
        var rises = Enumerable.Range(1, samples.Length - 1).Where(i => samples[i - 1] < 0 && samples[i] >= 0).ToArray();
        return (rises.Length - 1) * (double)Rate / (rises[^1] - rises[0]);
    }

    /// <summary>Channel 1 as four parallel operators with only operator 4 audible: a plain sine.</summary>
    private static Ym2203 Sine(int totalLevel = 0, int decay = 0, int sustainLevel = 0, int release = 15)
    {
        var chip = new Ym2203();
        chip.Write(7, 0xbf);
        chip.Write(0xb0, 7);
        foreach (var offset in new[] { 0, 4, 8, 12 })
        {
            chip.Write(0x30 + offset, 1);
            chip.Write(0x40 + offset, (byte)(offset == 12 ? totalLevel : 127));
            chip.Write(0x50 + offset, 31);
            chip.Write(0x60 + offset, (byte)decay);
            chip.Write(0x80 + offset, (byte)(sustainLevel << 4 | release));
        }
        chip.Write(0xa4, 4 << 3 | 1038 >> 8);
        chip.Write(0xa0, 1038 & 0xff);
        return chip;
    }

    [Fact]
    public void FmPitchFollowsFrequencyNumberAndBlock()
    {
        var chip = Sine();
        chip.Write(0x28, 0xf0);
        Render(chip, 0.01);
        // 1038 x 2^3 steps of a 2^20 cycle at clock / 72.
        var expected = 1038 * 8 * (Ym2203.ClockRate / 72.0) / (1 << 20);
        Assert.InRange(Frequency(Render(chip, 0.5)), expected - 0.5, expected + 0.5);
        chip.Write(0x3c, 2);
        Render(chip, 0.01);
        Assert.InRange(Frequency(Render(chip, 0.5)), 2 * expected - 1, 2 * expected + 1);
    }

    [Fact]
    public void DetuneMovesThePitchUpOrDown()
    {
        double Pitch(byte detune)
        {
            var chip = Sine();
            chip.Write(0x3c, (byte)(detune << 4 | 1));
            chip.Write(0x28, 0xf0);
            Render(chip, 0.01);
            return Frequency(Render(chip, 4));
        }
        var step = Ym2203.ClockRate / 72.0 / (1 << 20);
        Assert.InRange(Pitch(3) - Pitch(0), 8.5 * step, 9.5 * step);
        Assert.InRange(Pitch(7) - Pitch(0), -9.5 * step, -8.5 * step);
    }

    [Fact]
    public void TotalLevelIsThreeQuartersOfADecibelAStep()
    {
        double Sound(int level)
        {
            var chip = Sine(level);
            chip.Write(0x28, 0xf0);
            return Level(Render(chip, 0.5).AsSpan(4800));
        }
        Assert.InRange(20 * Math.Log10(Sound(0) / Sound(16)), 11.9, 12.2);
    }

    [Fact]
    public void EnvelopeDecaysToTheSustainLevelAndReleasesToSilence()
    {
        var full = Sine();
        full.Write(0x28, 0xf0);
        Render(full, 0.51);
        var start = Level(Render(full, 0.2));
        var chip = Sine(decay: 20, sustainLevel: 4);
        chip.Write(0x28, 0xf0);
        Render(chip, 0.51);
        var held = Level(Render(chip, 0.2));
        // Sustain level 4 is 12 dB down, and a second decay rate of 0 holds it there.
        Assert.InRange(20 * Math.Log10(start / held), 11.8, 12.3);
        Assert.InRange(Level(Render(chip, 0.2)) / held, 0.99, 1.01);
        chip.Write(0x28, 0);
        Render(chip, 0.5);
        Assert.All(Render(chip, 0.1), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void KeyScalingShortensHighNotes()
    {
        double AfterDecay(int block, byte scale)
        {
            var chip = Sine(decay: 10, sustainLevel: 15);
            chip.Write(0x5c, (byte)(scale << 6 | 31));
            chip.Write(0xa4, (byte)(block << 3 | 4));
            chip.Write(0xa0, 0);
            chip.Write(0x28, 0xf0);
            Render(chip, 0.3);
            return Level(Render(chip, 0.1));
        }
        Assert.True(AfterDecay(7, 3) < AfterDecay(7, 0) / 2);
        Assert.InRange(AfterDecay(0, 3) / AfterDecay(0, 0), 0.5, 1.01);
    }

    [Fact]
    public void ModulationAndFeedbackAddHarmonics()
    {
        static double Roughness(Ym2203 chip)
        {
            chip.Write(0x28, 0xf0);
            Render(chip, 0.05);
            var samples = Render(chip, 0.2);
            var steps = Enumerable.Range(1, samples.Length - 1).Select(i => (short)Math.Clamp(samples[i] - samples[i - 1],
                short.MinValue, short.MaxValue)).ToArray();
            return Level(steps) / Level(samples);
        }
        var sine = Roughness(Sine());
        var modulated = Sine();
        modulated.Write(0xb0, 4);
        modulated.Write(0x44, 20);
        Assert.True(Roughness(modulated) > 1.5 * sine);
        var feedback = Sine();
        feedback.Write(0x40, 0);
        feedback.Write(0x4c, 127);
        feedback.Write(0xb0, 7 << 3 | 7);
        Assert.True(Roughness(feedback) > 1.5 * sine);
    }

    [Fact]
    public void SsgToneFrequencyIsTheClockOverThirtyTwoPeriods()
    {
        var chip = new Ym2203();
        chip.Write(7, 0xbe);
        chip.Write(0, 284 & 0xff);
        chip.Write(1, 284 >> 8);
        chip.Write(8, 15);
        Render(chip, 0.3);
        Assert.InRange(Frequency(Render(chip, 0.5)), 438.4, 440.4);
        chip.Write(8, 0);
        Render(chip, 0.6);
        Assert.InRange(Level(Render(chip, 0.1)), 0, 1);
    }

    [Fact]
    public void SsgNoiseHasNoPitchAndSlowsWithItsPeriod()
    {
        double Crossings(byte period)
        {
            var chip = new Ym2203();
            chip.Write(6, period);
            chip.Write(7, 0xf7);
            chip.Write(8, 15);
            Render(chip, 0.3);
            var samples = Render(chip, 0.3);
            Assert.True(Level(samples) > 1000);
            return Enumerable.Range(1, samples.Length - 1).Count(i => samples[i - 1] < 0 != samples[i] < 0);
        }
        Assert.True(Crossings(4) > 2 * Crossings(31));
    }

    [Fact]
    public void SsgEnvelopeRepeatsOrStopsByShape()
    {
        double Sound(byte shape, double wait)
        {
            var chip = new Ym2203();
            chip.Write(7, 0xbe);
            chip.Write(0, 100);
            chip.Write(8, 16);
            // One ramp of 32 steps lasts 0.102 s.
            chip.Write(11, 800 & 0xff);
            chip.Write(12, 800 >> 8);
            chip.Write(13, shape);
            Render(chip, wait);
            return Level(Render(chip, 0.1));
        }
        Assert.InRange(Sound(0, 0.5), 0, 30);
        Assert.True(Sound(8, 0.5) > 500);
        Assert.True(Sound(13, 0.5) > 2 * Sound(8, 0.5));
        Assert.True(Sound(4, 0) > 500);
        Assert.InRange(Sound(4, 0.5), 0, 30);
    }

    [Fact]
    public void TheSoundDoesNotDependOnTheBufferSize()
    {
        var whole = Sine();
        var pieces = Sine();
        whole.Write(0x28, 0xf0);
        pieces.Write(0x28, 0xf0);
        var expected = Render(whole, 0.1);
        var actual = new short[expected.Length];
        for (var start = 0; start < actual.Length; start += 37)
            pieces.Render(actual.AsSpan(start, Math.Min(37, actual.Length - start)));
        Assert.Equal(expected, actual);
    }
}
