using Microsoft.Xna.Framework.Audio;

namespace OpenSosaria.Client;

internal enum Ultima1SoundCue { Allocation, Rejection, Trap, Donation, ChamberKill, BlockedMove, AttackMissed, PlayerDamaged,
    SettlementBlocked, DungeonBlocked, Step, CreatureAttack, Swing, Gunfire, TargetHit, SpellSucceeded, SpellFizzled,
    Death, Resurrection, Reward, SpaceFrame, Collision, AttackHit, GuardAttack, SpellCast, SpellFailed, QuestCompleted,
    ShipFired, Thrust, Docked, EnemyDestroyed, ShipHit, Incinerated, HyperJump, Landed, PromptTimeout, AlienFired,
    ContainerOpened, CoffinAmbush, DungeonQuest, SignpostQuest }

/// <summary>PCM for one cue. A queued sample never cuts another short: it waits for the one playing, and a later
/// sample waits for it. The DOS speaker routines block this way; Vitesse waits around some effects.</summary>
internal readonly record struct Ultima1SoundSample(byte[] Pcm, int SampleRate)
{
    internal bool Queued { get; init; }
}

internal sealed class Ultima1SoundPlayer(Func<Ultima1SoundCue, Ultima1SoundSample?> getSample) : IDisposable
{
    private const int QueueLimit = 16;
    private readonly Dictionary<Ultima1SoundCue, (SoundEffect Effect, bool Queued)?> effects = [];
    private readonly Queue<(SoundEffect Effect, bool Queued)> pending = [];
    private SoundEffectInstance? current;
    private bool currentQueued;
    private bool unavailable;

    internal void Play(Ultima1SoundCue cue)
    {
        if (unavailable)
            return;

        try
        {
            if (!effects.TryGetValue(cue, out var effect))
            {
                // A cue the pack lacks falls back to a broader cue the pack may have.
                var sample = getSample(cue) ?? (cue == Ultima1SoundCue.SettlementBlocked
                    ? getSample(Ultima1SoundCue.BlockedMove) : null);
                effect = sample is { } pcm
                    ? (new SoundEffect(pcm.Pcm, pcm.SampleRate, AudioChannels.Mono), pcm.Queued) : null;
                effects.Add(cue, effect);
            }
            if (effect is not { } playable)
                return;

            if (Waits(playable.Queued, currentQueued, current?.State == SoundState.Playing, pending.Count))
            {
                if (pending.Count < QueueLimit)
                    pending.Enqueue(playable);
                return;
            }
            pending.Clear();
            Start(playable.Effect, playable.Queued);
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    /// <summary>Whether a new sample waits instead of replacing the one playing. Anything waits behind samples
    /// already waiting. A queued sample waits for the one playing, and a queued sample playing holds back the next.
    /// </summary>
    internal static bool Waits(bool queued, bool currentQueued, bool playing, int waiting) =>
        waiting > 0 || playing && (queued || currentQueued);

    /// <summary>Starts the next queued cue once the current one has finished.</summary>
    internal void Update()
    {
        if (unavailable || pending.Count == 0 || current?.State == SoundState.Playing)
            return;
        try
        {
            var (effect, queued) = pending.Dequeue();
            Start(effect, queued);
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    private void Start(SoundEffect effect, bool queued)
    {
        current?.Dispose();
        current = effect.CreateInstance();
        currentQueued = queued;
        current.Play();
    }

    public void Dispose()
    {
        current?.Dispose();
        foreach (var effect in effects.Values)
            effect?.Effect.Dispose();
    }
}
