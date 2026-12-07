using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed class PcSpeaker(Ultima1DosAudio? audio)
{
    internal const int SampleRate = 48_000;
    private const short Amplitude = 4096;

    internal Ultima1SoundSample? GetSample(Ultima1SoundCue cue)
    {
        if (audio is null)
            return null;

        var periods = cue switch
        {
            Ultima1SoundCue.Allocation => audio.Allocation,
            Ultima1SoundCue.Rejection => audio.Rejection,
            Ultima1SoundCue.Trap => audio.Trap,
            Ultima1SoundCue.Donation => audio.Donation,
            Ultima1SoundCue.ChamberKill => audio.Kill,
            _ => null
        };
        return periods is not null ? new(Synthesize(periods), SampleRate) : null;
    }

    internal static byte[] Synthesize(int[] periods)
    {
        var pcm = new byte[Samples(periods.Sum()) * sizeof(short)];
        var elapsed = 0;
        var sample = 0;
        for (var interval = 0; interval < periods.Length; interval++)
        {
            elapsed += periods[interval];
            var end = Samples(elapsed);
            var value = interval % 2 == 0 ? (short)0 : Amplitude;
            for (; sample < end; sample++)
                BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(sample * sizeof(short)), value);
        }
        return pcm;

        static int Samples(int clocks) => (int)Math.Round((double)clocks * SampleRate / Ultima1DosAudio.ClockRate);
    }
}
