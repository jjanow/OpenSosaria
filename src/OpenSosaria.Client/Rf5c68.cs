namespace OpenSosaria.Client;

/// <summary>
/// The RF5C68 of the FM Towns: eight channels that play samples of eight bits, a sign and a size, at a step of their own and
/// without smoothing between samples. Written from the chip's public documentation. The chip has its samples in a memory of
/// 64 KB that the machine's driver fills while they play; here a channel reads the whole sound.
/// </summary>
internal sealed class Rf5c68
{
    internal const int ChannelCount = 8, ClockRate = 8_000_000, ClocksPerSample = 384;
    /// <summary>A step of 2048 plays a sample for each of the chip's own.</summary>
    internal const int WholeStep = 2048;
    private const int Plus = 0x80, OutputShift = 5, ConverterStep = 64;

    private struct Channel
    {
        public byte[]? Samples;
        public long Position;
        public int Step, Level, LoopStart, LoopLength;
    }

    private readonly Channel[] channels = new Channel[ChannelCount];

    internal bool IsPlaying(int channel) => channels[channel].Samples is not null;

    /// <summary>Starts a sound in a channel, whatever it plays.</summary>
    /// <param name="envelope">The loudness, from 0 to 255.</param>
    /// <param name="pan">The loudness of a side, from 0 to 15. Both sides have the same.</param>
    /// <param name="loopLength">How much goes round from <paramref name="loopStart"/>, or 0 for a sound that ends.</param>
    internal void Play(int channel, byte[] samples, int step, int envelope, int pan, int loopStart, int loopLength) =>
        channels[channel] = new() { Samples = samples, Step = step, Level = envelope * pan, LoopStart = loopStart, LoopLength = loopLength };

    internal void Stop(int channel) => channels[channel] = default;

    internal void StopAll() => Array.Clear(channels);

    /// <summary>The next sample, the same on both sides.</summary>
    internal int Clock()
    {
        var total = 0;
        foreach (ref var channel in channels.AsSpan())
        {
            if (channel.Samples is not { } samples)
                continue;
            var at = channel.Position / WholeStep;
            var end = channel.LoopLength > 0 ? channel.LoopStart + channel.LoopLength : samples.Length;
            if (at >= end)
            {
                if (channel.LoopLength == 0)
                {
                    channel = default;
                    continue;
                }
                channel.Position -= (at - end + channel.LoopLength) / channel.LoopLength * channel.LoopLength * (long)WholeStep;
                at = channel.Position / WholeStep;
            }
            // FF is the chip's mark for an end, so the driver plays FE instead.
            var sample = Math.Min(samples[at], (byte)0xFE);
            var size = (sample & ~Plus) * channel.Level >> OutputShift;
            total += (sample & Plus) != 0 ? size : -size;
            channel.Position += channel.Step;
        }
        return Math.Clamp(total, short.MinValue, short.MaxValue) & -ConverterStep;
    }
}
