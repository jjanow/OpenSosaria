using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The Amiga's sound chip as far as the game uses it: four channels that repeat a wave of signed bytes, or play it
/// once, at one byte for each period. Channels 0 and 3 are heard on the left and 1 and 2 on the right. Each output sample
/// is the average over its time, after which the machine's two low-pass filters follow.
/// </summary>
internal sealed class Ultima3AmigaPaula
{
    internal const int SampleRate = 44_100;
    /// <summary>The colour clock of an NTSC machine, in which periods are counted.</summary>
    internal const double Clock = 3_579_545;
    private const int ChannelCount = 4;
    private const double ClocksPerSample = Clock / SampleRate;
    /// <summary>Both sides at full volume of two channels stay within a sample.</summary>
    private const double Gain = short.MaxValue / (2.0 * 128 * 64);
    /// <summary>
    /// The filters of an A500 by the parts on its board, in ohms and farads: R321 and C321 are the fixed one, R322, R323, C322 and C323
    /// the one that goes with the power light. See docs/re/ultima3/amiga-audio.md, "Sound chip".
    /// </summary>
    private const double FixedResistor = 360, FixedCapacitor = 0.1e-6, LightResistor = 10_000, LightCapacitor = 6_800e-12,
        LightGroundCapacitor = 3_900e-12;
    internal const double FixedCutoff = 1 / (2 * Math.PI * FixedResistor * FixedCapacitor);
    internal static readonly double LightCutoff = 1 / (2 * Math.PI * LightResistor * Math.Sqrt(LightCapacitor * LightGroundCapacitor)),
        LightQuality = Math.Sqrt(LightCapacitor / LightGroundCapacitor) / 2;

    private sealed class Channel
    {
        public sbyte[] Wave = [];
        /// <summary>Taken up when the wave that plays is through.</summary>
        public sbyte[]? Next;
        public int Period = 428, Volume, Position;
        /// <summary>Clocks left of the byte that is heard.</summary>
        public double Left;
        public bool On, Once;
    }

    private readonly Channel[] channels = [new(), new(), new(), new()];
    private readonly Filter[] filters = [new(), new()];

    internal void SetVolume(int channel, int volume) => channels[channel].Volume = Math.Clamp(volume, 0, 64);
    internal void SetPeriod(int channel, int period) => channels[channel].Period = period;

    internal void SetWave(int channel, sbyte[] wave)
    {
        if (channels[channel].On)
            channels[channel].Next = wave;
        else
            channels[channel].Wave = wave;
    }

    /// <summary>Starts a channel at the beginning of its wave, if it is not running.</summary>
    internal void TurnOn(int channel)
    {
        var target = channels[channel];
        if (target.On)
            return;
        (target.On, target.Once, target.Position, target.Left) = (true, false, 0, target.Period);
        target.Wave = target.Next ?? target.Wave;
        target.Next = null;
    }

    internal void TurnOff(int channel)
    {
        var target = channels[channel];
        // The chip keeps the wave it was told last.
        (target.On, target.Wave, target.Next) = (false, target.Next ?? target.Wave, null);
    }

    internal void PlayOnce(int channel, sbyte[] sample, int period, int volume)
    {
        TurnOff(channel);
        SetWave(channel, sample);
        SetPeriod(channel, period);
        SetVolume(channel, volume);
        TurnOn(channel);
        channels[channel].Once = true;
    }

    /// <summary>Adds nothing to what is in the buffer: it fills pairs of left and right.</summary>
    internal void Render(Span<short> output)
    {
        for (var at = 0; at + 1 < output.Length; at += 2)
        {
            double left = Average(channels[0]) + Average(channels[3]), right = Average(channels[1]) + Average(channels[2]);
            output[at] = Round(filters[0].Pass(left * Gain));
            output[at + 1] = Round(filters[1].Pass(right * Gain));
        }

        static short Round(double value) => (short)Math.Clamp(Math.Round(value), short.MinValue, short.MaxValue);
    }

    private static double Average(Channel channel)
    {
        if (!channel.On || channel.Wave.Length == 0)
            return 0;
        double sum = 0, remaining = ClocksPerSample;
        while (remaining > 0 && channel.On)
        {
            var span = Math.Min(remaining, channel.Left);
            sum += span * channel.Wave[channel.Position];
            remaining -= span;
            channel.Left -= span;
            if (channel.Left > 0)
                continue;
            channel.Left = channel.Period;
            if (++channel.Position < channel.Wave.Length)
                continue;
            channel.Position = 0;
            if (channel.Once)
                channel.On = false;
            channel.Wave = channel.Next ?? channel.Wave;
            channel.Next = null;
        }
        return sum / ClocksPerSample * channel.Volume;
    }

    /// <summary>One pole for the fixed filter, then two for the light's.</summary>
    private sealed class Filter
    {
        private static readonly double fixedShare = 1 - Math.Exp(-2 * Math.PI * FixedCutoff / SampleRate);
        private static readonly (double B0, double B1, double A1, double A2) light = LowPass(LightCutoff, LightQuality);
        private double held, before, beforeThat, out1, out2;

        public double Pass(double value)
        {
            held += (value - held) * fixedShare;
            var result = light.B0 * (held + beforeThat) + light.B1 * before - light.A1 * out1 - light.A2 * out2;
            (beforeThat, before) = (before, held);
            (out2, out1) = (out1, result);
            return result;
        }

        private static (double, double, double, double) LowPass(double cutoff, double quality)
        {
            var k = Math.Tan(Math.PI * cutoff / SampleRate);
            var scale = 1 / (1 + k / quality + k * k);
            var b0 = k * k * scale;
            return (b0, 2 * b0, 2 * (k * k - 1) * scale, (1 - k / quality + k * k) * scale);
        }
    }
}
