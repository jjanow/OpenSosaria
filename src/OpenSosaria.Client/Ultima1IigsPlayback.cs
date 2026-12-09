using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed class Ultima1IigsPlayback(IReadOnlyDictionary<uint, Ultima1IigsSample> samples)
{
    // Resource IDs of the Vitesse sampled effects (iigs-audio.md, sample bindings).
    private const uint Attacked = 1;
    private const uint Failure = 2;
    private const uint BlockedMovement = 3;
    private const uint Crunch = 4;
    private const uint Engine = 5;
    private const uint Miss = 7;
    private const uint Magic = 8;
    private const uint Hit = 9;
    private const uint EnemyFire = 6;
    private const uint Opened = 10;
    private const uint Docking = 11;
    private const uint ShipWeapon = 12;
    private const uint Refusal = 13;
    private const uint Explosion = 14;
    private const uint LightSpeed = 15;
    private const uint MondainSlain = 16;
    private const uint CoffinAmbush = 17;
    private const uint QuestFanfare = 18;
    private const int MinimumSampleRate = 8000;
    private const int MaximumSampleRate = 48000;
    private readonly Dictionary<uint, Ultima1SoundSample> converted = [];

    internal Ultima1SoundSample? GetSample(Ultima1SoundCue cue)
    {
        uint id = cue switch
        {
            Ultima1SoundCue.Rejection => Refusal,
            Ultima1SoundCue.SpellFailed => Failure,
            Ultima1SoundCue.BlockedMove or Ultima1SoundCue.PromptTimeout => BlockedMovement,
            Ultima1SoundCue.AttackMissed => Miss,
            Ultima1SoundCue.PlayerDamaged or Ultima1SoundCue.AttackHit or Ultima1SoundCue.ShipHit => Hit,
            Ultima1SoundCue.GuardAttack => Attacked,
            Ultima1SoundCue.SpellCast or Ultima1SoundCue.Donation or Ultima1SoundCue.Resurrection or
                Ultima1SoundCue.Reward => Magic,
            Ultima1SoundCue.QuestCompleted => QuestFanfare,
            Ultima1SoundCue.ChamberKill => MondainSlain,
            Ultima1SoundCue.ShipFired => ShipWeapon,
            Ultima1SoundCue.AlienFired => EnemyFire,
            Ultima1SoundCue.Thrust or Ultima1SoundCue.Landed => Engine,
            Ultima1SoundCue.Docked => Docking,
            Ultima1SoundCue.Trap or Ultima1SoundCue.EnemyDestroyed or Ultima1SoundCue.Incinerated => Explosion,
            Ultima1SoundCue.Collision => Crunch,
            Ultima1SoundCue.HyperJump => LightSpeed,
            Ultima1SoundCue.ContainerOpened => Opened,
            Ultima1SoundCue.CoffinAmbush => CoffinAmbush,
            _ => 0
        };
        if (!samples.TryGetValue(id, out var sample))
            return null;
        if (!converted.TryGetValue(id, out var sound))
        {
            sound = ConvertSample(sample);
            converted.Add(id, sound);
        }

        return sound with { Queued = WaitsAround(cue) };
    }

    /// <summary>Effects the original separates from their neighbours with a wait for the effect to finish
    /// (iigs-audio.md, sample bindings): a hit dealt or received waits for the sample before it, and the
    /// door, coffin and Mondain's death hold the next effect back.</summary>
    private static bool WaitsAround(Ultima1SoundCue cue) => cue is Ultima1SoundCue.PlayerDamaged or
        Ultima1SoundCue.AttackHit or Ultima1SoundCue.ShipHit or Ultima1SoundCue.ContainerOpened or
        Ultima1SoundCue.CoffinAmbush or Ultima1SoundCue.ChamberKill;

    private static Ultima1SoundSample ConvertSample(Ultima1IigsSample sample)
    {
        var outputRate = Math.Clamp(sample.SampleRate, MinimumSampleRate, MaximumSampleRate);
        var source = sample.Samples.Span;
        var count = (int)(((long)source.Length * outputRate + sample.SampleRate - 1) / sample.SampleRate);
        var pcm = new byte[count * sizeof(short)];
        for (var frame = 0; frame < count; frame++)
        {
            var phase = (long)frame * sample.SampleRate;
            var index = (int)(phase / outputRate);
            var fraction = (int)(phase % outputRate);
            var first = (source[index] - 128) * 256;
            var next = (source[Math.Min(index + 1, source.Length - 1)] - 128) * 256;
            var value = first + (long)(next - first) * fraction / outputRate;
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(frame * sizeof(short)), (short)value);
        }

        return new(pcm, outputRate);
    }
}
