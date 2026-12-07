using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed class Ultima1IigsPlayback(IReadOnlyDictionary<uint, Ultima1IigsSample> samples)
{
    private const uint Rejection = 2;
    private const uint BlockedMovement = 3;
    private const uint AttackMiss = 7;
    private const uint Damage = 9;
    private const int MinimumSampleRate = 8000;
    private const int MaximumSampleRate = 48000;
    private readonly Dictionary<uint, Ultima1SoundSample> converted = [];

    internal Ultima1SoundSample? GetSample(Ultima1SoundCue cue)
    {
        uint id = cue switch
        {
            Ultima1SoundCue.Rejection => Rejection,
            Ultima1SoundCue.BlockedMove => BlockedMovement,
            Ultima1SoundCue.AttackMissed => AttackMiss,
            Ultima1SoundCue.Trap or Ultima1SoundCue.PlayerDamaged => Damage,
            _ => 0
        };
        if (!samples.TryGetValue(id, out var sample))
            return null;
        if (!converted.TryGetValue(id, out var sound))
        {
            sound = ConvertSample(sample);
            converted.Add(id, sound);
        }

        return sound;
    }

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
