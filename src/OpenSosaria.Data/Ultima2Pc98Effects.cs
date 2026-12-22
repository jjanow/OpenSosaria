using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>The PC-9801 edition's ten buzzer effects, in the original's numbering.</summary>
public enum Ultima2Pc98Effect
{
    Countdown, Refusal, Hit, MonsterAttack, Engine, Magic, SpellFailed, PlayerAttack, Blast, Unused
}

/// <summary>Waits a number of CPU clocks, then opens or closes the buzzer gate.</summary>
public readonly record struct Ultima2Pc98BuzzerWrite(int DelayClocks, bool Gate);

/// <summary>An effect repeated within an event. Waits are timer counts after each repeat; MutedWait replaces the
/// effect and its wait when the player has turned sound off.</summary>
public readonly record struct Ultima2Pc98EffectStep(Ultima2Pc98Effect Effect, int Repeats = 1, int Wait = 0, int MutedWait = 0);

/// <summary>Game events that sound in the PC-9801 edition. See docs/re/ultima2/pc98-effects.md.</summary>
public enum Ultima2Pc98SoundEvent
{
    CommandRefused, PlayerAttack, CannonFired, TargetHit, MonsterAttack, PlayerHit, InteriorPlayerHit, Magic,
    SpellFailed, Trap, TimeDoor, Engine, LaunchCountdown, LiftOff, RocketBurns, Death, Resurrection, MinaxAttack,
    MinaxFlees, ForceField, ForceFieldAverted, MinaxDefeated, CastleTileCollapses, Swamp
}

/// <summary>
/// The PC-9801 sound effects as timed buzzer gate writes and PCM. Each effect opens and closes the gate on the
/// timer's fixed tone from a CPU delay loop, so it blocks play and leaves music running.
/// </summary>
public static class Ultima2Pc98Effects
{
    /// <summary>The PC-9801RS CPU clock on which the delay loops were measured.</summary>
    public const int CpuClockRate = 15_974_400;
    /// <summary>The BIOS's default tone on timer 1, which the original never changes.</summary>
    public const int ToneRate = 2000;
    public const int SampleRate = 48_000;

    private const int TimerClockRate = 1_996_800;
    private const int TimerDivisor = 0xD649;
    private const int TimerPeriodsPerCount = 2;
    // One SSG channel at full volume in the Client's mix, as in two emulators (pc98-effects.md, "Level"). [~]
    private const short Amplitude = 27_000;

    // Measured clocks: one pass of a delay loop, and the instructions around each loop and gate write.
    private const int LoopClocks = 9;
    private const int CountdownOverhead = 22;
    private const int RefusalOverhead = 29;
    private const int SweepOverhead = 22;
    private const int FallingOverhead = 20;
    private const int PulseGapOverhead = 20;
    private const int PulseOverhead = 11;
    private const int PulseStageOverhead = 11;
    private const int RestoreOverhead = 22;
    private const int FixedRestoreOverhead = 4;
    private const int PulseRestoreClocks = 31;

    private const int SweepStart = 0x7E;
    private const int SweepStep = 5;
    private const int PulseStages = 26;
    private const int BlastWrites = 251;
    private const int FallingWrites = 160;
    private const int TrapDamageCues = 4;

    /// <summary>The duration of one count of the original's timer wait, about 54.95 ms.</summary>
    public static TimeSpan WaitCount { get; } =
        TimeSpan.FromSeconds((double)TimerDivisor * TimerPeriodsPerCount / TimerClockRate);

    /// <summary>The gate writes of an effect. The last one restores the closed gate.</summary>
    public static IReadOnlyList<Ultima2Pc98BuzzerWrite> Writes(Ultima2Pc98Effect effect) => effect switch
    {
        Ultima2Pc98Effect.Countdown => Fixed(16, 1000, CountdownOverhead),
        Ultima2Pc98Effect.Refusal => Fixed(48, 355, RefusalOverhead),
        Ultima2Pc98Effect.Hit => Sweep(SweepStart, 200),
        Ultima2Pc98Effect.MonsterAttack => Sweep(SweepStart, 255),
        Ultima2Pc98Effect.Engine => Sweep(SweepStart, 8),
        Ultima2Pc98Effect.Magic => WideningPulses(192, 60),
        Ultima2Pc98Effect.SpellFailed => Falling(),
        Ultima2Pc98Effect.PlayerAttack => WideningPulses(5, 15),
        Ultima2Pc98Effect.Blast => Blast(),
        Ultima2Pc98Effect.Unused => Sweep(0, 4),
        _ => throw new ArgumentOutOfRangeException(nameof(effect))
    };

    public static TimeSpan Duration(Ultima2Pc98Effect effect) =>
        TimeSpan.FromSeconds(Writes(effect).Sum(write => (long)write.DelayClocks) / (double)CpuClockRate);

    /// <summary>The effects an event plays, in order.</summary>
    public static IReadOnlyList<Ultima2Pc98EffectStep> Steps(Ultima2Pc98SoundEvent soundEvent) => soundEvent switch
    {
        Ultima2Pc98SoundEvent.CommandRefused => [new(Ultima2Pc98Effect.Refusal)],
        Ultima2Pc98SoundEvent.PlayerAttack => [new(Ultima2Pc98Effect.PlayerAttack, Wait: 1, MutedWait: 1)],
        Ultima2Pc98SoundEvent.CannonFired => [new(Ultima2Pc98Effect.Blast, Wait: 1, MutedWait: 1)],
        Ultima2Pc98SoundEvent.TargetHit or Ultima2Pc98SoundEvent.PlayerHit => [new(Ultima2Pc98Effect.Hit)],
        Ultima2Pc98SoundEvent.MonsterAttack => [new(Ultima2Pc98Effect.MonsterAttack)],
        Ultima2Pc98SoundEvent.InteriorPlayerHit => [new(Ultima2Pc98Effect.Hit, MutedWait: 1)],
        Ultima2Pc98SoundEvent.Magic => [new(Ultima2Pc98Effect.Magic, MutedWait: 3)],
        Ultima2Pc98SoundEvent.SpellFailed => [new(Ultima2Pc98Effect.SpellFailed)],
        Ultima2Pc98SoundEvent.Trap => [new(Ultima2Pc98Effect.Blast, 15, MutedWait: 3)],
        Ultima2Pc98SoundEvent.TimeDoor => [new(Ultima2Pc98Effect.PlayerAttack, 15, MutedWait: 2)],
        Ultima2Pc98SoundEvent.Engine => [new(Ultima2Pc98Effect.Engine)],
        Ultima2Pc98SoundEvent.LaunchCountdown => [new(Ultima2Pc98Effect.Countdown)],
        Ultima2Pc98SoundEvent.LiftOff => [new(Ultima2Pc98Effect.Refusal, 20, Wait: 1, MutedWait: 1)],
        Ultima2Pc98SoundEvent.RocketBurns => [new(Ultima2Pc98Effect.Hit, 80, MutedWait: 1)],
        Ultima2Pc98SoundEvent.Death => [new(Ultima2Pc98Effect.Hit, 3)],
        Ultima2Pc98SoundEvent.Resurrection => [new(Ultima2Pc98Effect.Magic)],
        Ultima2Pc98SoundEvent.MinaxAttack => [new(Ultima2Pc98Effect.Magic, MutedWait: 3),
            new(Ultima2Pc98Effect.MonsterAttack, Wait: 1, MutedWait: 1), new(Ultima2Pc98Effect.Hit, 2)],
        Ultima2Pc98SoundEvent.MinaxFlees => [new(Ultima2Pc98Effect.Magic), new(Ultima2Pc98Effect.Magic, MutedWait: 3)],
        Ultima2Pc98SoundEvent.ForceField => [new(Ultima2Pc98Effect.Magic, MutedWait: 3), new(Ultima2Pc98Effect.Hit)],
        Ultima2Pc98SoundEvent.ForceFieldAverted => [new(Ultima2Pc98Effect.Magic, MutedWait: 3)],
        Ultima2Pc98SoundEvent.MinaxDefeated => [new(Ultima2Pc98Effect.Magic, 10, MutedWait: 3)],
        Ultima2Pc98SoundEvent.CastleTileCollapses => [new(Ultima2Pc98Effect.Hit, MutedWait: 1)],
        Ultima2Pc98SoundEvent.Swamp => [new(Ultima2Pc98Effect.Countdown)],
        _ => throw new ArgumentOutOfRangeException(nameof(soundEvent))
    };

    /// <summary>How long an event holds up play.</summary>
    public static TimeSpan Duration(Ultima2Pc98SoundEvent soundEvent, bool muted = false) =>
        Steps(soundEvent).Aggregate(TimeSpan.Zero, (total, step) => total +
            step.Repeats * (muted ? step.MutedWait * WaitCount : Duration(step.Effect) + step.Wait * WaitCount));

    /// <summary>
    /// Maps one turn's DOS interior cues to this edition, one entry per cue. Null means the PC-9801 is silent there:
    /// an interior attack has no swing sound, and a trap has no damage sounds after it.
    /// </summary>
    public static IReadOnlyList<Ultima2Pc98SoundEvent?> FromDos(IReadOnlyList<Ultima2SoundCue> cues)
    {
        var events = new Ultima2Pc98SoundEvent?[cues.Count];
        var trapDamage = 0;
        for (var index = 0; index < events.Length; index++)
        {
            if (cues[index] == Ultima2SoundCue.Damage && trapDamage > 0)
            {
                trapDamage--;
                continue;
            }
            trapDamage = cues[index] == Ultima2SoundCue.Trap ? TrapDamageCues : 0;
            events[index] = cues[index] switch
            {
                Ultima2SoundCue.Attack => null,
                Ultima2SoundCue.Impact => Ultima2Pc98SoundEvent.TargetHit,
                Ultima2SoundCue.MonsterApproach => Ultima2Pc98SoundEvent.MonsterAttack,
                Ultima2SoundCue.Damage => Ultima2Pc98SoundEvent.InteriorPlayerHit,
                Ultima2SoundCue.Trap => Ultima2Pc98SoundEvent.Trap,
                Ultima2SoundCue.Cast => Ultima2Pc98SoundEvent.Magic,
                Ultima2SoundCue.SpellRefused => Ultima2Pc98SoundEvent.SpellFailed,
                Ultima2SoundCue.Refused or Ultima2SoundCue.Footsteps or Ultima2SoundCue.Hoofbeats or
                    Ultima2SoundCue.Transition => null,
                _ => throw new ArgumentOutOfRangeException(nameof(cues))
            };
        }
        return events;
    }

    /// <summary>Renders an effect as 16-bit mono PCM at <see cref="SampleRate"/>.</summary>
    public static byte[] Render(Ultima2Pc98Effect effect) => Render(Writes(effect));

    /// <summary>Renders an event with its repeats and waits as 16-bit mono PCM at <see cref="SampleRate"/>.</summary>
    public static byte[] Render(Ultima2Pc98SoundEvent soundEvent)
    {
        var writes = new List<Ultima2Pc98BuzzerWrite>();
        foreach (var step in Steps(soundEvent))
        {
            var effect = Writes(step.Effect);
            var wait = (int)Math.Round(step.Wait * WaitCount.TotalSeconds * CpuClockRate);
            for (var repeat = 0; repeat < step.Repeats; repeat++)
            {
                writes.AddRange(effect);
                if (wait != 0)
                    writes.Add(new(wait, false));
            }
        }
        return Render(writes);
    }

    private static byte[] Render(IReadOnlyList<Ultima2Pc98BuzzerWrite> writes)
    {
        var total = writes.Sum(write => (long)write.DelayClocks);
        var level = new double[(int)Math.Ceiling((double)total * SampleRate / CpuClockRate)];
        var gate = false;
        long start = 0;
        foreach (var write in writes)
        {
            var end = start + write.DelayClocks;
            if (gate)
                AddTone(level, start, end);
            (gate, start) = (write.Gate, end);
        }
        var pcm = new byte[level.Length * sizeof(short)];
        for (var sample = 0; sample < level.Length; sample++)
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(sample * sizeof(short)),
                (short)Math.Round(Math.Clamp(level[sample], 0, 1) * Amplitude));
        return pcm;
    }

    /// <summary>Adds the open gate's share of each sample: the parts of [from, to) where the tone is high.</summary>
    private static void AddTone(double[] level, long from, long to)
    {
        const double period = (double)CpuClockRate / ToneRate;
        for (var cycle = Math.Floor(from / period) * period; cycle < to; cycle += period)
        {
            var high = Math.Max(cycle, from) * SampleRate / CpuClockRate;
            var low = Math.Min(cycle + period / 2, to) * SampleRate / CpuClockRate;
            for (var sample = (int)high; sample < low && sample < level.Length; sample++)
                level[sample] += Math.Max(0, Math.Min(low, sample + 1) - Math.Max(high, sample));
        }
    }

    private static int Loop(int passes) => passes * LoopClocks;

    // The originals count down in one byte, so zero means 256 passes.
    private static int ByteLoop(int passes) => Loop((passes & 0xFF) == 0 ? 256 : passes & 0xFF);

    /// <summary>Alternates the gate at a fixed interval, opening it at once.</summary>
    private static Ultima2Pc98BuzzerWrite[] Fixed(int count, int passes, int overhead)
    {
        var writes = new Ultima2Pc98BuzzerWrite[count + 1];
        for (var index = 0; index < count; index++)
            writes[index] = new(index == 0 ? 0 : Loop(passes) + overhead, index % 2 == 0);
        writes[count] = new(Loop(passes) + overhead + FixedRestoreOverhead, false);
        return writes;
    }

    /// <summary>Lengthens the interval by five passes before each write, wrapping in one byte.</summary>
    private static Ultima2Pc98BuzzerWrite[] Sweep(int start, int count)
    {
        var writes = new Ultima2Pc98BuzzerWrite[count + 1];
        for (var index = 0; index < count; index++)
            writes[index] = new(ByteLoop(start + SweepStep * (index + 1)) + SweepOverhead, index % 2 == 0);
        writes[count] = new(RestoreOverhead, false);
        return writes;
    }

    private static Ultima2Pc98BuzzerWrite[] Falling()
    {
        var writes = new Ultima2Pc98BuzzerWrite[FallingWrites + 1];
        for (var index = 0; index < FallingWrites; index++)
            writes[index] = new(Loop(FallingWrites - index) + FallingOverhead, index % 2 == 0);
        writes[FallingWrites] = new(RestoreOverhead, false);
        return writes;
    }

    private static Ultima2Pc98BuzzerWrite[] Blast()
    {
        var writes = new Ultima2Pc98BuzzerWrite[BlastWrites + 1];
        for (var index = 0; index <= BlastWrites; index++)
            writes[index] = new(index == 0 ? 0 : Loop(index + 4) + FallingOverhead, index % 2 == 0 && index < BlastWrites);
        return writes;
    }

    /// <summary>Repeats an open pulse that widens by one pass per stage after a gap that shortens by one.</summary>
    private static Ultima2Pc98BuzzerWrite[] WideningPulses(int firstGap, int repeats)
    {
        var writes = new List<Ultima2Pc98BuzzerWrite>(PulseStages * repeats * 2 + 1);
        for (var stage = 0; stage < PulseStages; stage++)
        for (var pulse = 0; pulse < repeats; pulse++)
        {
            writes.Add(new(ByteLoop(firstGap - stage) + PulseGapOverhead + (pulse == 0 ? PulseStageOverhead : 0), true));
            writes.Add(new(Loop(stage + 1) + PulseOverhead, false));
        }
        writes.Add(new(PulseRestoreClocks, false));
        return writes.ToArray();
    }
}
