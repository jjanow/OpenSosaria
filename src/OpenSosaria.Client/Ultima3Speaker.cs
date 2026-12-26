using Microsoft.Xna.Framework.Audio;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The speaker routines that ULTIMA.COM, BOOTUP.COM and EXODUS.COM share, at the pace of the 4.77 MHz IBM PC. The
/// constants come from a cycle-exact model of that machine. See docs/re/ultima3/dos-speaker.md.
/// </summary>
internal sealed class Ultima3Speaker(bool enabled = true) : IDisposable
{
    internal const byte FirstCue = 0xF4, LastCue = 0xFF;
    /// <summary>One turn of the byte and word counting loops the tones are made of.</summary>
    private const double ByteCount = 27.69, WordCount = 24;
    /// <summary>The generator's own time, and what each subtraction of its limit adds.</summary>
    private const double RandomDraw = 1308, RandomSubtraction = 46;
    /// <summary>Values of FD's short pulse on the way up. It comes down through one more.</summary>
    private const int SweepSteps = 26;
    private readonly SoundShortener shortener = new();
    private DynamicSoundEffectInstance? stream;
    private bool unavailable = !enabled;

    /// <summary>
    /// Plays alternating levels, low first, after whatever is still sounding, and returns how long they last.
    /// </summary>
    /// <param name="pace">How many times as fast the game goes on meanwhile. The sound is as much shorter.</param>
    internal TimeSpan Play(int[] periods, int pace = 1)
    {
        var length = Length(periods);
        if (unavailable || Muted || periods.Length == 0)
            return length;
        try
        {
            stream ??= new DynamicSoundEffectInstance(PcSpeaker.SampleRate, AudioChannels.Mono);
            var samples = shortener.Shorten(PcSpeaker.Synthesize(periods), pace, stream.PendingBufferCount > 0);
            if (samples.Length == 0)
                return length;
            stream.SubmitBuffer(samples);
            if (stream.State != SoundState.Playing)
                stream.Play();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
        return length;
    }

    /// <summary>The host's own switch. The sounds keep their length, so the pace does not change.</summary>
    internal bool Muted
    {
        get;
        set
        {
            field = value;
            if (value)
                Stop();
        }
    }

    internal void Stop()
    {
        stream?.Dispose();
        stream = null;
    }

    internal static TimeSpan Length(IEnumerable<int> periods) =>
        TimeSpan.FromSeconds(periods.Sum(period => (long)period) / (double)Ultima1DosAudio.ClockRate);

    /// <summary>
    /// The clocks between a cue's writes to the speaker, low level first. <paramref name="random"/> gives the bytes of
    /// the generator before the limit is applied. The low byte of the argument is a pitch and the high byte a length.
    /// </summary>
    internal static int[] Periods(byte cue, ushort argument, Func<byte> random)
    {
        var (pitch, length) = ((byte)argument, (byte)(argument >> 8));
        return cue switch
        {
            0xFF => Repeat(16, 1000 * WordCount + 72),
            0xFE => Repeat(48, 355 * WordCount + 71),
            0xFD => Sweep(pitch, length),
            0xFC => Noise(128, _ => pitch, 15, 86.45, combine: false, random),
            0xFB => [.. Enumerable.Range(5, 0xFB).Select(count => Bytes(count, count == 0xFF ? 56 : 49))],
            0xFA => [.. Enumerable.Range(1, 159).Reverse().Select(count => Round(count * WordCount + 48)), 58],
            0xF9 => Sweep(0xE0, 4),
            0xF8 => Noise(160, index => (byte)(0xE0 - index), 255, ByteCount, combine: true, random),
            0xF7 => Noise(255, _ => 0, 255, ByteCount, combine: true, random),
            0xF6 => Noise(8, _ => 0, 255, ByteCount, combine: true, random),
            0xF5 => Buzz(pitch, random),
            0xF4 => Falling(),
            _ => []
        };
    }

    /// <summary>The noise at the end of the title: toggles after random counts.</summary>
    internal static int[] TitleNoise(int toggles, Func<byte> random) =>
        Noise(toggles, _ => 0, 255, ByteCount, combine: false, random);

    private static int[] Repeat(int toggles, double clocks) => [.. Enumerable.Repeat(Round(clocks), toggles)];

    /// <summary>
    /// Pulses whose narrow side widens by a count a step while the wide side shrinks, and then the other way. A count
    /// of 0 is 256, as in the original's loops.
    /// </summary>
    private static int[] Sweep(byte wide, byte repeats)
    {
        var periods = new List<int>();
        byte narrow = 1;
        for (var step = 0; step < 2 * SweepSteps + 1; step++)
        {
            for (var pulse = Count(repeats); pulse > 0; pulse--)
            {
                periods.Add(Bytes(Count(narrow), 22));
                periods.Add(Bytes(Count(wide), 50));
            }
            var rising = step < SweepSteps;
            narrow += (byte)(rising ? 1 : -1);
            wide += (byte)(rising ? -1 : 1);
            // The wait that follows the change is already the next step's wide side.
            periods[^1] = step == 2 * SweepSteps ? 94 : Bytes(Count(wide), rising ? 96 : 84);
        }
        return [.. periods];
    }

    /// <summary>Toggles after counts drawn at random. A combined pitch sets bits of the count, the other is added.</summary>
    private static int[] Noise(int toggles, Func<int, byte> pitch, byte limit, double clocksPerCount, bool combine,
        Func<byte> random)
    {
        var periods = new int[toggles];
        // The first draw comes before the first write, and the last write restores the port.
        random();
        for (var toggle = 1; toggle < toggles; toggle++)
        {
            var draw = random();
            var value = draw % limit;
            var count = Count((byte)(combine ? value | pitch(toggle) : value + pitch(toggle)));
            periods[toggle - 1] = Round(count * clocksPerCount + draw / limit * RandomSubtraction + RandomDraw);
        }
        periods[^1] = 58;
        return periods;
    }

    /// <summary>Forty toggles at each of several random pitches.</summary>
    private static int[] Buzz(byte number, Func<byte> random)
    {
        const int toggles = 40, limit = 255;
        var periods = new List<int>();
        var steps = (number & 15) * 2 + 8;
        for (var step = 0; step < steps; step++)
        {
            var draw = random();
            var count = Count((byte)(draw % limit));
            if (periods.Count > 0)
                periods[^1] = Bytes(count, 1341);
            for (var toggle = 0; toggle < toggles; toggle++)
                periods.Add(Bytes(count, 51));
        }
        periods[^1] = 75;
        return [.. periods];
    }

    /// <summary>Thirty toggles at each of 128 falling pitches.</summary>
    private static int[] Falling()
    {
        const int first = 0x40, last = 0xBF, toggles = 30;
        var periods = new List<int>();
        for (var count = first; count <= last; count++)
        {
            periods.AddRange(Enumerable.Repeat(Bytes(count, 49), toggles - 1));
            periods.Add(count == last ? 86 : Bytes(count + 1, 88));
        }
        return [.. periods];
    }

    private static int Count(byte value) => value == 0 ? 256 : value;
    private static int Bytes(int count, double overhead) => Round(count * ByteCount + overhead);
    private static int Round(double clocks) => (int)Math.Round(clocks);

    public void Dispose() => Stop();
}
