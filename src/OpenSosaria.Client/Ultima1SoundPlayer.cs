using Microsoft.Xna.Framework.Audio;

namespace OpenSosaria.Client;

internal enum Ultima1SoundCue { Allocation, Rejection, Trap, Donation, ChamberKill, BlockedMove, AttackMissed, PlayerDamaged }

internal readonly record struct Ultima1SoundSample(byte[] Pcm, int SampleRate);

internal sealed class Ultima1SoundPlayer(Func<Ultima1SoundCue, Ultima1SoundSample?> getSample) : IDisposable
{
    private readonly Dictionary<Ultima1SoundCue, SoundEffect?> effects = [];
    private SoundEffectInstance? current;
    private bool unavailable;

    internal void Play(Ultima1SoundCue cue)
    {
        if (unavailable)
            return;

        try
        {
            if (!effects.TryGetValue(cue, out var effect))
            {
                effect = getSample(cue) is { } sample ? new SoundEffect(sample.Pcm, sample.SampleRate, AudioChannels.Mono) : null;
                effects.Add(cue, effect);
            }
            if (effect is null)
                return;

            current?.Dispose();
            current = effect.CreateInstance();
            current.Play();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    public void Dispose()
    {
        current?.Dispose();
        foreach (var effect in effects.Values)
            effect?.Dispose();
    }
}
