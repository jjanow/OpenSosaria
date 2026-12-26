using Microsoft.Xna.Framework.Audio;

namespace OpenSosaria.Client;

internal enum Ultima1SoundCue { Allocation, Rejection, Trap, Donation, ChamberKill, BlockedMove, AttackMissed, PlayerDamaged,
    SettlementBlocked, DungeonBlocked, Step, CreatureAttack, Swing, Gunfire, TargetHit, SpellSucceeded, SpellFizzled,
    Death, Resurrection, Reward, SpaceFrame, Collision, AttackHit, GuardAttack, SpellCast, SpellFailed, QuestCompleted,
    ShipFired, Thrust, Docked, EnemyDestroyed, ShipHit, Incinerated, HyperJump, Landed, PromptTimeout, AlienFired,
    ContainerOpened, CoffinOpened, DungeonQuest, SignpostQuest, StreakFrame, WarpFrame }

/// <summary>PCM for one cue. A queued sample never cuts another short: it waits for the one playing, and a later
/// sample waits for it. The DOS speaker routines block this way; Vitesse waits around some effects.</summary>
internal readonly record struct Ultima1SoundSample(byte[] Pcm, int SampleRate)
{
    internal bool Queued { get; init; }
}

/// <summary>Decides when each sample starts, apart from the audio device, so the order can be tested headless.</summary>
/// <param name="start">Starts a sample at once, replacing the one playing.</param>
/// <param name="playing">Whether the last started sample is still playing.</param>
internal sealed class Ultima1CueQueue<T>(Action<T> start, Func<bool> playing)
{
    private const int Limit = 16;
    private readonly Queue<(T Sample, bool Queued)> pending = [];
    private bool currentQueued;

    internal int Waiting => pending.Count;

    /// <summary>Starts the sample now, or holds it until those before it have played.</summary>
    internal void Play(T sample, bool queued)
    {
        if (Waits(queued, currentQueued, playing(), pending.Count))
        {
            if (pending.Count < Limit)
                pending.Enqueue((sample, queued));
            return;
        }
        pending.Clear();
        Begin(sample, queued);
    }

    /// <summary>Starts the next waiting sample once the current one has finished.</summary>
    internal void Update()
    {
        if (pending.Count == 0 || playing())
            return;
        var (sample, queued) = pending.Dequeue();
        Begin(sample, queued);
    }

    /// <summary>Whether a new sample waits instead of replacing the one playing. Anything waits behind samples
    /// already waiting. A queued sample waits for the one playing, and a queued sample playing holds back the next.
    /// </summary>
    internal static bool Waits(bool queued, bool currentQueued, bool playing, int waiting) =>
        waiting > 0 || playing && (queued || currentQueued);

    private void Begin(T sample, bool queued)
    {
        currentQueued = queued;
        start(sample);
    }
}

internal sealed class Ultima1SoundPlayer : IDisposable
{
    private readonly Func<Ultima1SoundCue, Ultima1SoundSample?> getSample;
    private readonly Dictionary<(Ultima1SoundCue Cue, int Pace), (SoundEffect Effect, bool Queued)?> effects = [];
    private readonly Ultima1CueQueue<SoundEffect> queue;
    private SoundEffectInstance? current;
    private bool unavailable;

    internal Ultima1SoundPlayer(Func<Ultima1SoundCue, Ultima1SoundSample?> getSample)
    {
        this.getSample = getSample;
        queue = new(Start, () => current?.State == SoundState.Playing);
    }

    /// <param name="pace">How many times as fast the game goes on meanwhile. A sound that others wait for is as much shorter.</param>
    internal void Play(Ultima1SoundCue cue, int pace = 1)
    {
        if (unavailable)
            return;

        try
        {
            if (!effects.TryGetValue((cue, pace), out var effect))
            {
                // A cue the pack lacks falls back to a broader cue the pack may have.
                var sample = getSample(cue) ?? (cue == Ultima1SoundCue.SettlementBlocked
                    ? getSample(Ultima1SoundCue.BlockedMove) : null);
                effect = sample is { } pcm
                    ? (new SoundEffect(pcm.Queued ? new SoundShortener().Shorten(pcm.Pcm, pace, follows: false) : pcm.Pcm, pcm.SampleRate, AudioChannels.Mono), pcm.Queued) : null;
                effects.Add((cue, pace), effect);
            }
            if (effect is { } playable)
                queue.Play(playable.Effect, playable.Queued);
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    /// <summary>Starts the next queued cue once the current one has finished.</summary>
    internal void Update()
    {
        if (unavailable)
            return;
        try
        {
            queue.Update();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    private void Start(SoundEffect effect)
    {
        current?.Dispose();
        current = effect.CreateInstance();
        current.Play();
    }

    public void Dispose()
    {
        current?.Dispose();
        foreach (var effect in effects.Values)
            effect?.Effect.Dispose();
    }
}
