using System.Buffers.Binary;
using Microsoft.Xna.Framework.Audio;

namespace OpenSosaria.Client;

/// <summary>What the speaker does for a time: silent, a square wave of the timer's clocks, or held at a level.</summary>
/// <param name="Clocks">The length of a whole wave in the timer's clocks, <see cref="Off"/>, <see cref="Last"/> or <see cref="Carrier"/>.</param>
internal readonly record struct Ultima5Sound(int Clocks, double Seconds)
{
    /// <summary>The carrier is a wave of 60 clocks, too high to hear: only that it comes and goes is heard.</summary>
    internal const int Off = 0, Carrier = 60;
    /// <summary>The speaker goes on before the timer gets a new count, as at the start of a noise: the first half of a wave has the last count's length.</summary>
    internal const int Last = -1;
}

/// <summary>Plays what Ultima V does with the timer and the PC speaker. See docs/re/ultima5/sound.md.</summary>
internal sealed class Ultima5Speaker(bool enabled = true) : IDisposable
{
    /// <summary>The timer's clocks in a second, as the program has them to divide by a frequency.</summary>
    private const int TimerRate = 0x1234DE;
    private const short Loudness = 4096;
    private DynamicSoundEffectInstance? stream;
    private readonly SoundShortener shortener = new();
    private bool unavailable = !enabled;
    private readonly Ultima5SquareWave wave = new();

    /// <summary>The timer's count for a frequency.</summary>
    internal static int ClocksOf(int frequency) => Math.Max(TimerRate / Math.Max(frequency, 19), 2);

    /// <summary>The samples of a passage. The wave goes on from the last one.</summary>
    internal static byte[] Synthesize(IEnumerable<Ultima5Sound> sounds, Ultima5SquareWave wave)
    {
        List<byte> samples = [];
        var (level, filled) = wave.Unfinished;
        Span<byte> pair = stackalloc byte[sizeof(short)];
        foreach (var sound in sounds)
        {
            wave.Set(sound.Clocks);
            var rest = sound.Seconds * PcSpeaker.SampleRate;
            while (rest > 0)
            {
                var part = Math.Min(rest, 1 - filled);
                level += wave.Pass(part * TimerRate / PcSpeaker.SampleRate) * part;
                (rest, filled) = (rest - part, filled + part);
                if (filled < 1 - 1e-9)
                    continue;
                BinaryPrimitives.WriteInt16LittleEndian(pair, (short)Math.Round(level * Loudness));
                samples.AddRange(pair);
                (level, filled) = (0, 0);
            }
        }
        wave.Unfinished = (level, filled);
        return [.. samples];
    }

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

    /// <summary>
    /// Plays a passage after the last one. The game gives them a frame at a time and up to a frame late, so the first one starts a little later,
    /// and a pause between two is played too.
    /// </summary>
    /// <param name="pace">How many times as fast the game goes on meanwhile. The passage is as much shorter.</param>
    internal void Play(IReadOnlyList<Ultima5Sound> sounds, int pace = 1)
    {
        const double start = 0.035, longestPause = 0.1;
        if (unavailable || Muted)
            return;
        var isSilent = sounds.All(sound => sound.Clocks == Ultima5Sound.Off);
        var isPlaying = stream is { PendingBufferCount: > 0 };
        if (isSilent && (!isPlaying || sounds.Sum(sound => sound.Seconds) / pace > longestPause))
        {
            wave.Set(Ultima5Sound.Off);
            return;
        }
        if (!isPlaying)
            wave.Unfinished = default;
        byte[] lead = [];
        if (!isPlaying && pace > 1)
        {
            wave.Set(Ultima5Sound.Off);
            lead = new byte[(int)(start * PcSpeaker.SampleRate) * sizeof(short)];
        }
        var samples = Synthesize(isPlaying || pace > 1 ? sounds : sounds.Prepend(new(Ultima5Sound.Off, start)), wave);
        if (pace > 1)
            samples = [.. lead, .. shortener.Shorten(samples, pace, isPlaying)];
        if (samples.Length == 0)
            return;
        try
        {
            stream ??= new DynamicSoundEffectInstance(PcSpeaker.SampleRate, AudioChannels.Mono);
            stream.SubmitBuffer(samples);
            if (stream.State != SoundState.Playing)
                stream.Play();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    internal void Stop()
    {
        stream?.Dispose();
        stream = null;
    }

    public void Dispose() => Stop();
}

/// <summary>The timer's channel 2 as a square wave. A new count is taken when the running half of the wave is over.</summary>
internal sealed class Ultima5SquareWave
{
    /// <summary>What the BIOS leaves in the timer after its beep.</summary>
    private const int BiosBeep = 0x533;
    private int clocks, last = BiosBeep;
    private double left;
    private bool isHigh;

    /// <summary>The sample that the last passage began and the next one fills: the sum of its level, and how much of it is done.</summary>
    internal (double Level, double Filled) Unfinished { get; set; }

    internal void Set(int count)
    {
        if (count == Ultima5Sound.Last)
            count = last;
        if (clocks == Ultima5Sound.Off && count != Ultima5Sound.Off)
            (isHigh, left) = (true, count / 2.0);
        clocks = count;
        if (count != Ultima5Sound.Off)
            last = count;
    }

    /// <summary>The mean level, from 0 to 1, while some clocks pass.</summary>
    internal double Pass(double length)
    {
        if (clocks == Ultima5Sound.Off)
            return 0;
        if (clocks == Ultima5Sound.Carrier)
            return 0.5;
        double high = 0;
        for (var rest = length; rest > 0;)
        {
            var part = Math.Min(rest, left);
            if (isHigh)
                high += part;
            (rest, left) = (rest - part, left - part);
            if (left <= 0)
                (isHigh, left) = (!isHigh, clocks / 2.0);
        }
        return high / length;
    }
}
