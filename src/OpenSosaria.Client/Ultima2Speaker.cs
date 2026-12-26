using Microsoft.Xna.Framework.Audio;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal enum Ultima2SpeakerCue { Presents, Credits, Dragon, Plane, Rubble, StrangeForce }

/// <summary>The measured IBM PC speaker signals for the title, fixed aircraft note and ending.</summary>
internal sealed class Ultima2Speaker(bool enabled = true) : IDisposable
{
    private const int CpuClocksPerPitClock = 4;
    private const int PulseClocksPerStep = 18;
    private readonly Dictionary<(Ultima2SpeakerCue Cue, int Pace), SoundEffect> effects = [];
    private SoundEffectInstance? current;
    private SoundEffect? sequenceEffect;
    private DynamicSoundEffectInstance? spacePlayback;
    private int spaceHalfWaveClocks;
    private bool spaceHigh;
    private bool unavailable = !enabled;

    /// <summary>The original's sound switch, which every effect routine reads.</summary>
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

    /// <param name="pace">How many times as fast the game goes on meanwhile. A sound that others wait for is as much shorter.</param>
    internal void Play(Ultima2SpeakerCue cue, int pace = 1)
    {
        if (unavailable || Muted)
            return;
        try
        {
            Stop();
            if (!effects.TryGetValue((cue, pace), out var effect))
            {
                effect = new SoundEffect(Samples(Periods(cue), pace), PcSpeaker.SampleRate, AudioChannels.Mono);
                effects.Add((cue, pace), effect);
            }
            current = effect.CreateInstance();
            current.Play();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    private static byte[] Samples(int[] periods, int pace) => new SoundShortener().Shorten(PcSpeaker.Synthesize(periods), pace, follows: false);

    internal void Stop()
    {
        current?.Dispose();
        current = null;
        sequenceEffect?.Dispose();
        sequenceEffect = null;
        StopSpace();
    }

    internal static TimeSpan EffectInterval(Ultima2SoundCue cue) => Length(Periods(cue));

    internal static TimeSpan EffectInterval(Ultima2SpeakerCue cue) => Length(Periods(cue));

    private static TimeSpan Length(int[] periods) =>
        TimeSpan.FromSeconds(periods.Sum(period => (long)period) / (double)Ultima1DosAudio.ClockRate);

    /// <summary>Plays the effects and pauses of a turn as one signal.</summary>
    internal void PlayEffects(IReadOnlyList<Ultima2DosTurnStep> steps, int pace = 1)
    {
        if (unavailable || Muted || steps.All(step => step.Cue is null))
            return;
        try
        {
            Stop();
            sequenceEffect = new SoundEffect(Samples(Sequence(steps), pace), PcSpeaker.SampleRate, AudioChannels.Mono);
            current = sequenceEffect.CreateInstance();
            current.Play();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    internal static int[] Sequence(IEnumerable<Ultima2DosTurnStep> steps)
    {
        var sequence = new List<int> { 0 };
        foreach (var step in steps)
        {
            if (step.Cue is not { } cue)
            {
                AppendLevel(sequence, high: false, (int)Math.Round(step.Duration.TotalSeconds * Ultima1DosAudio.ClockRate));
                continue;
            }
            var periods = Periods(cue);
            for (var index = 0; index < periods.Length; index++)
                AppendLevel(sequence, index % 2 == 1, periods[index]);
        }
        return sequence.ToArray();
    }

    internal void StopSpace()
    {
        spacePlayback?.Dispose();
        spacePlayback = null;
        spaceHalfWaveClocks = 0;
        spaceHigh = false;
    }

    internal static TimeSpan WarpFrameInterval(Ultima2WarpFrame frame) => SpaceInterval(frame.DelayCount, frame.Sweep, frame.Trails);

    private static TimeSpan SpaceInterval(int delay, bool sweep, bool trails) =>
        TimeSpan.FromMilliseconds(sweep ? trails ? 12.64 : 16.01 : 15 + 0.0625 * delay);

    internal void PlayWarp(IReadOnlyList<Ultima2WarpFrame> frames, int pace = 1)
    {
        Stop();
        if (unavailable || Muted)
            return;
        var periods = new List<int> { 0 };
        foreach (var frame in frames)
            AppendSpacePeriods(periods, frame.SpeakerDivisors, frame.DelayCount, frame.Sweep, frame.Trails);
        SubmitSpace(Samples([.. periods], pace), warp: true);
    }

    internal void PlaySpaceFrame(IReadOnlyList<int> divisors)
    {
        if (unavailable || Muted || divisors.Count == 0)
            return;
        var periods = new List<int> { 0 };
        AppendSpacePeriods(periods, divisors, 128, sweep: false, trails: false);
        SubmitSpace(PcSpeaker.Synthesize(periods.ToArray()), warp: false);
    }

    private void AppendSpacePeriods(List<int> periods, IReadOnlyList<int> divisors, int delay, bool sweep, bool trails)
    {
        var total = (int)Math.Round(SpaceInterval(delay, sweep, trails).TotalSeconds * Ultima1DosAudio.ClockRate);
        var tail = (int)Math.Round(delay * 0.0000625 * Ultima1DosAudio.ClockRate);
        var active = total - tail;
        for (var star = 0; star < divisors.Count; star++)
        {
            var duration = active * (star + 1) / divisors.Count - active * star / divisors.Count;
            if (star == divisors.Count - 1)
                duration += tail;
            AppendSpaceTone(periods, divisors[star], duration);
        }
    }

    private void AppendSpaceTone(List<int> periods, int divisor, int clocks)
    {
        if (divisor == 0)
        {
            spaceHigh = false;
            spaceHalfWaveClocks = 0;
            AppendLevel(periods, high: false, clocks);
            return;
        }
        if (spaceHalfWaveClocks == 0)
        {
            spaceHigh = true;
            spaceHalfWaveClocks = divisor * CpuClocksPerPitClock / 2;
        }
        while (clocks > 0)
        {
            var span = Math.Min(clocks, spaceHalfWaveClocks);
            AppendLevel(periods, spaceHigh, span);
            clocks -= span;
            spaceHalfWaveClocks -= span;
            if (spaceHalfWaveClocks == 0)
            {
                spaceHigh = !spaceHigh;
                spaceHalfWaveClocks = divisor * CpuClocksPerPitClock / 2;
            }
        }
    }

    private static void AppendLevel(List<int> periods, bool high, int clocks)
    {
        if ((periods.Count % 2 == 0) == high)
            periods[^1] += clocks;
        else
            periods.Add(clocks);
    }

    private void SubmitSpace(byte[] pcm, bool warp)
    {
        try
        {
            spacePlayback ??= new DynamicSoundEffectInstance(PcSpeaker.SampleRate, AudioChannels.Mono);
            if (!warp && spacePlayback.PendingBufferCount > 3)
                return;
            // Buffer the complete measured warp in reasonably sized pieces. Normal flight
            // adds one short frame at a time to the same playback stream.
            const int chunk = PcSpeaker.SampleRate * sizeof(short) / 10;
            for (var offset = 0; offset < pcm.Length; offset += chunk)
                spacePlayback.SubmitBuffer(pcm, offset, Math.Min(chunk, pcm.Length - offset));
            if (spacePlayback.State != SoundState.Playing)
                spacePlayback.Play();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    internal static int[] Periods(Ultima2SpeakerCue cue) => cue switch
    {
        Ultima2SpeakerCue.Presents => Pulses(256, 3231, 277),
        Ultima2SpeakerCue.Credits => Pulses(272, 3087, 277),
        Ultima2SpeakerCue.Dragon => Pulses(282, 2961, 277),
        Ultima2SpeakerCue.Plane => Clicks(1),
        Ultima2SpeakerCue.Rubble => Rubble(),
        Ultima2SpeakerCue.StrangeForce => TransitionPair(),
        _ => throw new ArgumentOutOfRangeException(nameof(cue))
    };

    internal static int[] Periods(Ultima2SoundCue cue) => cue switch
    {
        Ultima2SoundCue.Attack => Pulses(20, 4635, 326),
        Ultima2SoundCue.Impact => Rubble(),
        Ultima2SoundCue.MonsterApproach => Sweep(768, 4096, 2, 512, 293.2),
        Ultima2SoundCue.Damage => Sweep(2048, 6144, 71, 2048, 293.4),
        Ultima2SoundCue.Trap => Sweep(256, 16384, 1, 4096, 2454),
        Ultima2SoundCue.Cast => Pulses(52, 3483, 326),
        Ultima2SoundCue.SpellRefused => Refusal(),
        Ultima2SoundCue.Refused => PitWave([(0x500, 590_700)], 215),
        Ultima2SoundCue.Footsteps => Clicks(2),
        Ultima2SoundCue.Hoofbeats => Clicks(3),
        Ultima2SoundCue.Transition => Transition(),
        _ => throw new ArgumentOutOfRangeException(nameof(cue))
    };

    private static int[] Pulses(int repeats, int period, int initialDelay)
    {
        const int highestStep = 11;
        const int steps = highestStep * 2 - 1;
        var periods = new List<int>(steps * repeats * 2 + 1) { initialDelay };
        for (var stage = 0; stage < steps; stage++)
        {
            var step = stage < highestStep ? stage + 1 : steps - stage;
            var high = step * PulseClocksPerStep;
            for (var pulse = 0; pulse < repeats; pulse++)
            {
                periods.Add(high);
                periods.Add(period - high);
            }
            // Time taken to change the outer sweep counter on the measured 8088.
            periods[^1] += stage < highestStep - 1 ? 28 : stage == highestStep - 1 ? 17 : 24;
        }
        return periods.ToArray();
    }

    private static int[] Transition() => Pulses(144, 2331, 326);

    /// <summary>The click of a plane's engine and of a step. Between two clicks of a step the original counts down for
    /// 31.85 ms.</summary>
    private static int[] Clicks(int count)
    {
        const int start = 325;
        const int halfWave = 0x4000 * CpuClocksPerPitClock / 2;
        const int tail = 13700;
        const int betweenStarts = 198_350;
        var periods = new List<int> { start };
        for (var click = 1; click <= count; click++)
        {
            periods.Add(halfWave);
            periods.Add(click == count ? tail : betweenStarts - halfWave);
        }
        return periods.ToArray();
    }

    private static int[] TransitionPair()
    {
        var first = Transition();
        var second = (int[])first.Clone();
        // Both sequences end low and begin low. The original loads the ending map between them.
        first[^1] += second[0] + (int)Math.Round(Ultima2DiskTiming.EndingMapRead.TotalSeconds * Ultima1DosAudio.ClockRate);
        return [.. first, .. second.Skip(1)];
    }

    private static int[] Rubble()
    {
        const int firstDivisor = 512;
        const int lastDivisor = 12288;
        const int divisorStep = 32;
        const int updates = 3584;
        const int updateClocks = 293;
        const int steps = (lastDivisor - firstDivisor) / divisorStep;
        var totalClocks = updates * updateClocks;
        var periods = new List<int> { 374 };
        // Mode 3 applies a new count at the next half-wave, while divisor writes continue
        // throughout the sweep. Reload the latest count at each half-wave boundary.
        for (var elapsed = 0; elapsed < totalClocks;)
        {
            var position = elapsed / updateClocks % (2 * steps);
            var divisor = firstDivisor + Math.Min(position, 2 * steps - position) * divisorStep;
            var duration = Math.Min(divisor * CpuClocksPerPitClock / 2, totalClocks - elapsed);
            periods.Add(duration);
            elapsed += duration;
        }
        return periods.ToArray();
    }

    private static int[] Sweep(int first, int last, int step, int updates, double updateClocks)
    {
        var counts = new (int Divisor, int Duration)[updates];
        var divisor = first;
        var rising = true;
        for (var index = 0; index < counts.Length; index++)
        {
            counts[index] = (divisor, (int)Math.Round((index + 1) * updateClocks) - (int)Math.Round(index * updateClocks));
            divisor = rising ? Math.Min(last, divisor + step) : Math.Max(first, divisor - step);
            if (divisor == last)
                rising = false;
            else if (divisor == first)
                rising = true;
        }
        return PitWave(counts, 374);
    }

    private static int[] Refusal()
    {
        var counts = new (int Divisor, int Duration)[65];
        for (var index = 0; index < counts.Length; index++)
        {
            var divisor = 2048 - index * 32;
            counts[index] = (divisor == 0 ? 65536 : divisor, 77 + 18 * (256 - index));
        }
        return PitWave(counts, 235);
    }

    /// <summary>Mode 3 reloads the current PIT count at the next half-wave.</summary>
    private static int[] PitWave((int Divisor, int Duration)[] updates, int initialDelay)
    {
        var total = updates.Sum(update => update.Duration);
        var periods = new List<int> { initialDelay };
        var index = 0;
        var nextUpdate = updates[0].Duration;
        for (var elapsed = 0; elapsed < total;)
        {
            while (elapsed >= nextUpdate)
                nextUpdate += updates[++index].Duration;
            var duration = Math.Min(updates[index].Divisor * CpuClocksPerPitClock / 2, total - elapsed);
            periods.Add(duration);
            elapsed += duration;
        }
        return periods.ToArray();
    }

    public void Dispose()
    {
        Stop();
        foreach (var effect in effects.Values)
            effect.Dispose();
    }
}
