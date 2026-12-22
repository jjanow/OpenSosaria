namespace OpenSosaria.Core;

/// <summary>What the Sierra DOS edition does to the picture while an effect sounds.</summary>
public enum Ultima2EffectPicture
{
    /// <summary>The picture stays as it was last drawn.</summary>
    Plain,
    /// <summary>Every pixel of the view is inverted.</summary>
    Inverted,
    /// <summary>The view is cleared.</summary>
    Cleared,
    /// <summary>The hit mark is drawn over the player's square or one beside it.</summary>
    HitMark
}

internal sealed partial class Ultima2Surface
{
    // The two axes on which the last monster stood from the player. The DOS edition marks its hits below ground there.
    private (int X, int Y) lastMonsterStep;

    /// <summary>The picture of the effect being reported.</summary>
    internal Ultima2EffectPicture EffectPicture { get; private set; }

    /// <summary>The square of the hit mark from the player's.</summary>
    internal (int X, int Y) EffectOffset { get; private set; }

    /// <summary>Reports an effect that every edition sounds.</summary>
    private void Sound(Ultima2SoundCue cue, Ultima2EffectPicture picture = Ultima2EffectPicture.Plain,
        (int X, int Y) offset = default) => Report(sound, cue, picture, offset);

    /// <summary>Reports an effect for which other editions use the turn event of the same moment.</summary>
    private void DosSound(Ultima2SoundCue cue, Ultima2EffectPicture picture = Ultima2EffectPicture.Plain,
        (int X, int Y) offset = default) => Report(dosSound, cue, picture, offset);

    private void Report(Action<Ultima2SoundCue>? listener, Ultima2SoundCue cue, Ultima2EffectPicture picture,
        (int X, int Y) offset)
    {
        (EffectPicture, EffectOffset) = (picture, offset);
        listener?.Invoke(cue);
        (EffectPicture, EffectOffset) = (Ultima2EffectPicture.Plain, default);
    }

    /// <summary>
    /// Draws the view, then sounds all the attacks on the player that the turn collected. As many of them as hit, the
    /// first ones, are followed by the mark and its sound.
    /// </summary>
    private void SoundIncomingAttacks()
    {
        report?.Invoke(Ultima2TurnEvent.Redraw);
        for (; incomingAttacks > 0; incomingAttacks--, incomingHits--)
        {
            DosSound(Ultima2SoundCue.MonsterApproach);
            if (incomingHits > 0)
                DosSound(Ultima2SoundCue.Damage, Ultima2EffectPicture.HitMark);
        }
    }
}
