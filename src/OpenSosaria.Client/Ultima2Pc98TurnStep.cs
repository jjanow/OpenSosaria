using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>How the picture is shown during a step: as drawn, inverted, or cleared and inverted.</summary>
internal enum Ultima2Pc98Flash { None, Inverted, Trap }

/// <summary>One stretch of a turn that holds up play: what is heard, how the picture looks, and the marked square.
/// <see cref="DialogueLength"/> is how much of the turn's reply is on the screen once the step begins.</summary>
internal sealed record Ultima2Pc98TurnStep(TimeSpan Duration, IReadOnlyList<Ultima2Pc98EffectStep> Sounds,
    int DialogueLength = 0, Ultima2Pc98Flash Flash = Ultima2Pc98Flash.None, Ultima2Pc98Mark Mark = Ultima2Pc98Mark.None,
    bool AtTarget = false);

/// <summary>Turns the events of one turn into the PC-9801 edition's sounds, flashes and marks, in order
/// (docs/re/ultima2/pc98-effects.md).</summary>
internal static class Ultima2Pc98Turn
{
    // PC-9801RS measurements: the work around the effects of a surface attack (pc98-surface.md).
    private static readonly TimeSpan SwingWork = TimeSpan.FromMilliseconds(2.9);
    private static readonly TimeSpan MissWork = TimeSpan.FromMilliseconds(8.9);
    private static readonly TimeSpan BurstWork = TimeSpan.FromMilliseconds(20.8);
    private static readonly TimeSpan IncomingBurstWork = TimeSpan.FromMilliseconds(27.5);
    private static readonly TimeSpan BetweenAttacks = TimeSpan.FromMilliseconds(20.6);
    private const int DoorCounts = 18;
    private const int BurnCycles = 5;
    private const int BurnCycle = 16;
    private const int BurnInverted = 3;

    internal static TimeSpan Length(IEnumerable<Ultima2Pc98TurnStep> steps) =>
        steps.Aggregate(TimeSpan.Zero, (sum, step) => sum + step.Duration);

    /// <summary>The steps of a turn's events. With sound off some effects leave a wait of another length.</summary>
    internal static List<Ultima2Pc98TurnStep> Steps(IReadOnlyList<Ultima2DosTurnEvent> events, bool muted = false)
    {
        events = events.Where(item => !item.DosOnly).ToArray();
        var sounds = new Queue<Ultima2Pc98SoundEvent?>(Ultima2Pc98Effects.FromDos(
            events.Where(item => item.Cue is not null).Select(item => item.Cue!.Value).ToArray()));
        var steps = new List<Ultima2Pc98TurnStep>();
        for (var index = 0; index < events.Count; index++)
        {
            var text = events[index].DialogueLength;
            var next = index + 1 < events.Count ? events[index + 1].Event : null;
            if (events[index].Cue is not null)
            {
                var sound = sounds.Dequeue();
                steps.Add(sound is { } played ? Step(played, text, played switch
                {
                    Ultima2Pc98SoundEvent.InteriorPlayerHit or Ultima2Pc98SoundEvent.Magic => Ultima2Pc98Flash.Inverted,
                    Ultima2Pc98SoundEvent.Trap => Ultima2Pc98Flash.Trap,
                    _ => Ultima2Pc98Flash.None
                }) : new(TimeSpan.Zero, [], text));
                continue;
            }
            switch (events[index].Event)
            {
                case Ultima2TurnEvent.CommandRefused:
                    steps.Add(Step(Ultima2Pc98SoundEvent.CommandRefused, text));
                    break;
                case Ultima2TurnEvent.PlayerAttacks or Ultima2TurnEvent.CannonFires:
                    var weapon = events[index].Event == Ultima2TurnEvent.PlayerAttacks
                        ? Ultima2Pc98SoundEvent.PlayerAttack : Ultima2Pc98SoundEvent.CannonFired;
                    Swing(weapon, text, next == Ultima2TurnEvent.TargetHit, atTarget: true);
                    break;
                case Ultima2TurnEvent.TargetHit:
                    Burst(Ultima2Pc98SoundEvent.TargetHit, text, BurstWork, atTarget: true);
                    break;
                case Ultima2TurnEvent.ActorAttacks:
                    Swing(Ultima2Pc98SoundEvent.MonsterAttack, text, next == Ultima2TurnEvent.PlayerHit, atTarget: false,
                        wait: 1);
                    break;
                case Ultima2TurnEvent.PlayerHit:
                    Burst(Ultima2Pc98SoundEvent.PlayerHit, text, IncomingBurstWork, atTarget: false);
                    break;
                case Ultima2TurnEvent.HostileMagic or Ultima2TurnEvent.Blessing or Ultima2TurnEvent.ForceField:
                    steps.Add(Step(Ultima2Pc98SoundEvent.Magic, text, Ultima2Pc98Flash.Inverted));
                    if (events[index].Event == Ultima2TurnEvent.ForceField)
                        steps.Add(Step(Ultima2Pc98SoundEvent.PlayerHit, text));
                    break;
                case Ultima2TurnEvent.ForceFieldAverted:
                    steps.Add(Step(Ultima2Pc98SoundEvent.ForceFieldAverted, text));
                    break;
                case Ultima2TurnEvent.MinaxAttacks:
                    steps.Add(Step(Ultima2Pc98SoundEvent.Magic, text, Ultima2Pc98Flash.Inverted));
                    Swing(Ultima2Pc98SoundEvent.MonsterAttack, text, lands: true, atTarget: false, wait: 1);
                    steps.Add(muted ? new(TimeSpan.Zero, [], text) : new(Ultima2Pc98Effects.Duration(Ultima2Pc98Effect.Hit) * 2,
                        [new(Ultima2Pc98Effect.Hit, 2)], text, Mark: Ultima2Pc98Mark.Burst));
                    break;
                case Ultima2TurnEvent.MinaxFlees:
                    steps.Add(Step(Ultima2Pc98SoundEvent.MinaxFlees, text, Ultima2Pc98Flash.Inverted));
                    break;
                case Ultima2TurnEvent.TimeDoor:
                    steps.Add(Step(Ultima2Pc98SoundEvent.TimeDoor, text) with { AtTarget = true });
                    steps.Add(Wait(DoorCounts, Ultima2Pc98Mark.TimeDoor) with { DialogueLength = text, AtTarget = true });
                    steps.Add(Wait(DoorCounts, Ultima2Pc98Mark.Ground) with { DialogueLength = text, AtTarget = true });
                    break;
                case Ultima2TurnEvent.Swamp:
                    steps.Add(Step(Ultima2Pc98SoundEvent.Swamp, text));
                    break;
            }
        }
        return steps;

        Ultima2Pc98TurnStep Step(Ultima2Pc98SoundEvent sound, int text = 0,
            Ultima2Pc98Flash flash = Ultima2Pc98Flash.None) => Ultima2Pc98Turn.Step(sound, text, flash, muted);

        void Swing(Ultima2Pc98SoundEvent sound, int text, bool lands, bool atTarget, int wait = 0)
        {
            steps.Add(new(Ultima2Pc98Effects.Duration(sound, muted) + wait * Ultima2Pc98Effects.WaitCount + SwingWork +
                (lands ? TimeSpan.Zero : MissWork), Sounds(sound, muted), text, Mark: Ultima2Pc98Mark.Swing, AtTarget: atTarget));
            if (!lands)
                steps.Add(new(BetweenAttacks, [], text, AtTarget: atTarget));
        }

        void Burst(Ultima2Pc98SoundEvent sound, int text, TimeSpan work, bool atTarget)
        {
            steps.Add(new(Ultima2Pc98Effects.Duration(sound, muted) + work, Sounds(sound, muted), text,
                Mark: Ultima2Pc98Mark.Burst, AtTarget: atTarget));
            steps.Add(new(BetweenAttacks, [], text, AtTarget: atTarget));
        }
    }

    internal static Ultima2Pc98TurnStep Step(Ultima2Pc98SoundEvent sound, int text = 0,
        Ultima2Pc98Flash flash = Ultima2Pc98Flash.None, bool muted = false) =>
        new(Ultima2Pc98Effects.Duration(sound, muted), Sounds(sound, muted), text, flash);

    private static IReadOnlyList<Ultima2Pc98EffectStep> Sounds(Ultima2Pc98SoundEvent sound, bool muted) =>
        muted ? [] : Ultima2Pc98Effects.Steps(sound);

    internal static Ultima2Pc98TurnStep Wait(int counts, Ultima2Pc98Mark mark = Ultima2Pc98Mark.None) =>
        new(counts * Ultima2Pc98Effects.WaitCount, [], Mark: mark);

    /// <summary>The rocket burning on its return to Earth: 80 hits, inverted during three of every sixteen.</summary>
    internal static IEnumerable<Ultima2Pc98TurnStep> RocketBurns(bool muted = false)
    {
        for (var cycle = 0; cycle < BurnCycles; cycle++)
        {
            yield return Hits(1);
            yield return Hits(BurnInverted, Ultima2Pc98Flash.Inverted);
            yield return Hits(BurnCycle - BurnInverted - 1);
        }

        Ultima2Pc98TurnStep Hits(int count, Ultima2Pc98Flash flash = Ultima2Pc98Flash.None) =>
            new(count * (muted ? Ultima2Pc98Effects.WaitCount : Ultima2Pc98Effects.Duration(Ultima2Pc98Effect.Hit)),
                muted ? [] : [new(Ultima2Pc98Effect.Hit, count)],
                Flash: flash, Mark: Ultima2Pc98Mark.Burst);
    }
}

/// <summary>The turn of a sleeping player (docs/re/ultima2/pc98-surface.md): the original reads no key. It prints a
/// letter and waits one timer count, seventeen times, and calls the picture animation at every fourth.</summary>
internal sealed class Ultima2Pc98SleepingTurn
{
    internal const int Counts = 17;
    private const int CountsPerPoll = 4;
    private int started;
    private TimeSpan left;

    /// <summary>Moves the turn on. Returns true once its last count is over. <paramref name="poll"/> returns how
    /// long its drawing holds up the count.</summary>
    internal bool Advance(TimeSpan time, Action letter, Func<TimeSpan> poll)
    {
        left -= time;
        while (left <= TimeSpan.Zero)
        {
            if (started == Counts)
                return true;
            letter();
            left += Ultima2Pc98SurfaceAnimation.TimerCount;
            if (started++ % CountsPerPoll == 0)
                left += poll();
        }
        return false;
    }
}
