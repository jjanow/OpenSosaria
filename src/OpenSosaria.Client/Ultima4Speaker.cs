using Microsoft.Xna.Framework.Audio;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The speaker routines of AVATAR.EXE and TITLE.EXE. Their loops count the program's own measure of the machine, so the pitch
/// is that of any fast PC. The clocks are those of a 286. See docs/re/ultima4/dos-speaker.md.
/// </summary>
internal sealed class Ultima4Speaker(bool enabled = true) : IDisposable
{
    internal const int Cues = 13;
    private const byte TwoStepSweep = 9, Hits = 10;
    /// <summary>
    /// Clocks a second for each step of the program's speed: an AT of 10 MHz without wait states measures itself as speed 8. See
    /// docs/re/ultima4/measuring.md.
    /// </summary>
    private const double ClocksPerSpeed = 10_000_000 / 8.0;
    /// <summary>Clocks of a turn of the waiting loops, which hold different numbers of instructions that do nothing.</summary>
    private const int Tight = 10, OneNop = 13, TwoNops = 16, FourNops = 22, Pushing = 26;
    /// <summary>Clocks around a loop: writing the port, and working out the next count.</summary>
    private const int Write = 13, WriteAndCount = 44;

    private readonly SoundShortener shortener = new();
    private DynamicSoundEffectInstance? stream;
    private bool unavailable = !enabled;

    /// <summary>
    /// How long the speaker is low, high, low and so on for a cue, in clocks. <paramref name="random"/> gives bytes.
    /// </summary>
    internal static int[] Periods(byte cue, ushort argument, int speed, Func<byte> random) => cue switch
    {
        0 => [0, 50 * Tight, 0],
        1 => Refusal(speed),
        // The last level of the first part is high, so the parts join as they are.
        2 => [.. Enumerable.Repeat(224 * speed * Tight + Write, 48), .. Refusal(speed)],
        3 => [.. Slide(5, 255).Select(pitch => speed * pitch / 2 * TwoNops + WriteAndCount)],
        // The first count is zero, which the loop takes for 65536: a pause before the sound.
        4 => [65536 * TwoNops + WriteAndCount, .. Slide(255, 128).Select(pitch => speed * pitch / 2 * TwoNops + WriteAndCount)],
        5 => [.. Slide(128, 255).Select(pitch => speed * pitch / 2 * FourNops + WriteAndCount)],
        6 => Noise(() => ((random() & 0x7F | 1) * 3 * speed >> 2 | 1) * Tight),
        7 => Noise(() => ((random() & 0x7F | 0x40) * speed >> 1 | 1) * TwoNops),
        8 => [.. Slide(128, 1).Select(pitch => (speed * pitch + 1) / 2 * TwoNops + WriteAndCount)],
        TwoStepSweep => Sweep((byte)argument, (speed + 1) / 2),
        // The first wait of these three comes before the first write.
        Hits => [.. Enumerable.Range(0, (byte)argument == 0 ? 256 : (byte)argument).SelectMany(_ =>
            Enumerable.Repeat(((random() & 0x3F) + 0x40) * speed * 2 * Tight + Write, 40)).Skip(1), Write],
        11 => [.. Slide(0x40, 0xBF).SelectMany(pitch => Enumerable.Repeat(pitch * speed * OneNop + WriteAndCount, 20)).Skip(1), Write],
        12 => [.. Slide(0xC0, 0x41).SelectMany(pitch => Enumerable.Repeat(pitch * speed * OneNop + WriteAndCount, 20)).Skip(1), Write],
        _ => []
    };

    private static IEnumerable<int> Slide(int first, int last) => first <= last ? Enumerable.Range(first, last - first + 1) :
        Enumerable.Range(last, first - last + 1).Reverse();

    private static int[] Refusal(int speed) => [.. Enumerable.Repeat(202 * speed * Pushing + Write, 16)];

    private static int[] Noise(Func<int> wait)
    {
        const int toggles = 255, draw = 60;
        // The first wait comes before the first write.
        wait();
        return [.. Enumerable.Range(1, toggles - 1).Select(_ => wait() + draw)];
    }

    /// <summary>
    /// Pulses 48 at a time. The low side starts at one step and gains a step each time while the high side, the pitch, loses
    /// one. After 26 times it goes back. The very last high side is not waited for.
    /// </summary>
    private static int[] Sweep(byte pitch, int step)
    {
        const int pulses = 48, turns = 27;
        return [.. Slide(1, turns - 1).Concat(Slide(turns, 1)).SelectMany(low => Enumerable.Range(0, pulses * 2).Select(side =>
            (side % 2 == 0 ? low : pitch + 1 - low) * step * Tight + Write)).SkipLast(1), Write];
    }

    /// <summary>
    /// Toggles that a routine makes by chance while it draws: the hiss of the dissolving title and the rattle of a shaking
    /// view.
    /// </summary>
    internal static int[] Rattle(IEnumerable<bool> toggles, double microseconds)
    {
        var clocks = microseconds * ClocksPerSpeed * 8 / 1_000_000;
        List<int> periods = [];
        double length = 0;
        foreach (var isToggled in toggles)
        {
            length += clocks;
            if (!isToggled)
                continue;
            periods.Add((int)length);
            length -= (int)length;
        }
        return [.. periods];
    }

    internal static TimeSpan Length(IEnumerable<int> periods, int speed) =>
        TimeSpan.FromSeconds(periods.Sum(period => (long)period) / (ClocksPerSpeed * speed));

    /// <summary>The periods in the clocks of the 4.77 MHz PC that <see cref="PcSpeaker"/> counts in.</summary>
    internal static int[] ToPcClocks(int[] periods, int speed)
    {
        var scale = Ultima1DosAudio.ClockRate / (ClocksPerSpeed * speed);
        var result = new int[periods.Length];
        long total = 0, before = 0;
        for (var i = 0; i < periods.Length; i++)
        {
            total += periods[i];
            var place = (long)Math.Round(total * scale);
            (result[i], before) = ((int)(place - before), place);
        }
        return result;
    }

    /// <summary>Plays periods after whatever still sounds. Returns how long they last, sound or not.</summary>
    /// <param name="pace">How many times as fast the game goes on meanwhile. The sound is as much shorter.</param>
    internal TimeSpan Play(int[] periods, int speed, int pace = 1)
    {
        if (!unavailable && !Muted && periods.Length > 0)
            try
            {
                stream ??= new DynamicSoundEffectInstance(PcSpeaker.SampleRate, AudioChannels.Mono);
                var samples = shortener.Shorten(PcSpeaker.Synthesize(ToPcClocks(periods, speed)), pace, stream.PendingBufferCount > 0);
                if (samples.Length > 0)
                    stream.SubmitBuffer(samples);
                if (stream.State != SoundState.Playing)
                    stream.Play();
            }
            catch (NoAudioHardwareException)
            {
                unavailable = true;
            }
        return Length(periods, speed);
    }

    /// <summary>The host's own switch. Sounds keep their length, so the pace does not change.</summary>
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

    public void Dispose() => Stop();
}
