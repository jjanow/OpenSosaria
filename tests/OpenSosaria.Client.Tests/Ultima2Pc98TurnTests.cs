using System.Runtime.InteropServices;
using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2Pc98TurnTests
{
    [Fact]
    public void AnAttackSwingsThenBurstsOnTheTargetAndThenOnThePlayer()
    {
        var steps = Ultima2Pc98Turn.Steps([Event(Ultima2TurnEvent.PlayerAttacks, 4), Event(Ultima2TurnEvent.TargetHit, 9),
            Event(Ultima2TurnEvent.ActorAttacks, 9), Event(Ultima2TurnEvent.PlayerHit, 9)]);

        Assert.Equal([Ultima2Pc98Mark.Swing, Ultima2Pc98Mark.Burst, Ultima2Pc98Mark.None,
            Ultima2Pc98Mark.Swing, Ultima2Pc98Mark.Burst, Ultima2Pc98Mark.None], steps.Select(step => step.Mark));
        Assert.Equal([true, true, true, false, false, false], steps.Select(step => step.AtTarget));
        Assert.Equal([4, 9, 9, 9, 9, 9], steps.Select(step => step.DialogueLength));
        Assert.Equal([Ultima2Pc98Effect.PlayerAttack, Ultima2Pc98Effect.Hit, Ultima2Pc98Effect.MonsterAttack,
            Ultima2Pc98Effect.Hit], steps.SelectMany(step => step.Sounds).Select(sound => sound.Effect));
        // Measured in the original: the mark on the player stays 76.6 ms, the burst 42.3 ms.
        Assert.Equal(76.6, steps[3].Duration.TotalMilliseconds, 0.1);
        Assert.Equal(42.3, steps[4].Duration.TotalMilliseconds, 0.1);
    }

    [Fact]
    public void AMissHasNoBurstAndHoldsLonger()
    {
        var steps = Ultima2Pc98Turn.Steps([Event(Ultima2TurnEvent.ActorAttacks), Event(Ultima2TurnEvent.ActorAttacks)]);
        Assert.Equal([Ultima2Pc98Mark.Swing, Ultima2Pc98Mark.None, Ultima2Pc98Mark.Swing, Ultima2Pc98Mark.None],
            steps.Select(step => step.Mark));
        // Measured: 85.5 ms when nothing lands.
        Assert.Equal(85.5, steps[0].Duration.TotalMilliseconds, 0.1);
    }

    [Fact]
    public void HitsMagicAndTrapsFlash()
    {
        Assert.Equal([Ultima2Pc98Flash.None, Ultima2Pc98Flash.Inverted],
            Flashes(Cue(Ultima2SoundCue.MonsterApproach), Cue(Ultima2SoundCue.Damage)));
        // One trap is five DOS cues and a single scene here.
        var trap = Ultima2Pc98Turn.Steps([Cue(Ultima2SoundCue.Trap), .. Enumerable.Repeat(Cue(Ultima2SoundCue.Damage), 4)]);
        Assert.Equal(Ultima2Pc98Flash.Trap, trap[0].Flash);
        Assert.Equal(trap[0].Duration, Ultima2Pc98Turn.Length(trap));
        Assert.Equal([Ultima2Pc98Flash.Inverted, Ultima2Pc98Flash.None],
            Flashes(Cue(Ultima2SoundCue.Cast), Cue(Ultima2SoundCue.SpellRefused)));
        Assert.Equal([Ultima2Pc98Flash.None], Flashes(Event(Ultima2TurnEvent.ForceFieldAverted)));
        Assert.Equal([Ultima2Pc98Flash.Inverted, Ultima2Pc98Flash.None], Flashes(Event(Ultima2TurnEvent.ForceField)));
        Assert.Equal([Ultima2Pc98Flash.Inverted], Flashes(Event(Ultima2TurnEvent.HostileMagic)));

        static IEnumerable<Ultima2Pc98Flash> Flashes(params Ultima2DosTurnEvent[] events) =>
            Ultima2Pc98Turn.Steps(events).Select(step => step.Flash);
    }

    [Fact]
    public void EveryEventHoldsUpPlay() => Assert.All(Enum.GetValues<Ultima2TurnEvent>()
        .Except([Ultima2TurnEvent.WorldTurn, Ultima2TurnEvent.Redraw]), item =>
        Assert.True(Ultima2Pc98Turn.Length(Ultima2Pc98Turn.Steps([Event(item)])) > TimeSpan.Zero, item.ToString()));

    [Fact]
    public void WhatBelongsToTheDosEditionAloneChangesNothing()
    {
        Ultima2DosTurnEvent[] shared = [Event(Ultima2TurnEvent.ActorAttacks, 4), Event(Ultima2TurnEvent.PlayerHit, 4),
            Cue(Ultima2SoundCue.Damage)];
        Ultima2DosTurnEvent[] all = [new(Ultima2SoundCue.Footsteps, null, 2, DosOnly: true), shared[0],
            new(Ultima2SoundCue.Refused, null, 4, DosOnly: true), shared[1], new(null, Ultima2TurnEvent.WorldTurn, 4, DosOnly: true),
            new(null, Ultima2TurnEvent.Redraw, 4, DosOnly: true), shared[2], new(Ultima2SoundCue.Damage, null, 4, DosOnly: true)];
        Assert.Equal(Describe(shared), Describe(all));

        static IEnumerable<string> Describe(Ultima2DosTurnEvent[] events) => Ultima2Pc98Turn.Steps(events).Select(step =>
            $"{step.Duration} {step.DialogueLength} {step.Flash} {step.Mark} {string.Join(',', step.Sounds)}");
    }

    [Fact]
    public void TheBurningRocketSoundsEightyHitsAndInvertsThreeOfEverySixteen()
    {
        var steps = Ultima2Pc98Turn.RocketBurns().ToArray();
        Assert.Equal(80, steps.Sum(step => step.Sounds.Sum(sound => sound.Repeats)));
        Assert.Equal(15, steps.Where(step => step.Flash == Ultima2Pc98Flash.Inverted)
            .Sum(step => step.Sounds.Sum(sound => sound.Repeats)));
        Assert.Equal(Ultima2Pc98Effects.Duration(Ultima2Pc98SoundEvent.RocketBurns).TotalSeconds,
            Ultima2Pc98Turn.Length(steps).TotalSeconds, 0.0001);
    }

    [Fact]
    public void WithSoundOffTheStepsAreSilentAndKeepTheirPictures()
    {
        foreach (var item in Enum.GetValues<Ultima2TurnEvent>())
        {
            var muted = Ultima2Pc98Turn.Steps([Event(item, 3)], muted: true);
            Assert.All(muted, step => Assert.Empty(step.Sounds));
            // Only a burst without a length of its own disappears.
            Assert.Equal(Ultima2Pc98Turn.Steps([Event(item, 3)]).Select(step => step.Flash), muted.Select(step => step.Flash));
        }
    }

    [Theory]
    [InlineData(Ultima2TurnEvent.CommandRefused, 0)]
    [InlineData(Ultima2TurnEvent.Swamp, 0)]
    [InlineData(Ultima2TurnEvent.Blessing, 3)]
    [InlineData(Ultima2TurnEvent.ForceField, 3)]
    [InlineData(Ultima2TurnEvent.ForceFieldAverted, 3)]
    [InlineData(Ultima2TurnEvent.MinaxFlees, 3)]
    [InlineData(Ultima2TurnEvent.TimeDoor, 15 * 2 + 18 * 2)]
    public void WithSoundOffTimerCountsReplaceTheEffects(Ultima2TurnEvent item, int counts) =>
        Assert.Equal(counts * Ultima2Pc98Effects.WaitCount, Ultima2Pc98Turn.Length(Ultima2Pc98Turn.Steps([Event(item)], muted: true)));

    [Fact]
    public void WithSoundOffTrapsAndTheBurningRocketWaitInstead()
    {
        Assert.Equal(15 * 3 * Ultima2Pc98Effects.WaitCount,
            Ultima2Pc98Turn.Length(Ultima2Pc98Turn.Steps([Cue(Ultima2SoundCue.Trap)], muted: true)));
        var rocket = Ultima2Pc98Turn.RocketBurns(muted: true).ToArray();
        Assert.All(rocket, step => Assert.Empty(step.Sounds));
        Assert.Equal(80 * Ultima2Pc98Effects.WaitCount, Ultima2Pc98Turn.Length(rocket));
    }

    [Fact]
    public void MixedStepsStartEachEffectOnTime()
    {
        var wait = new Ultima2Pc98TurnStep(TimeSpan.FromMilliseconds(100), []);
        var pcm = Ultima2Pc98Audio.Mix([wait, Ultima2Pc98Turn.Step(Ultima2Pc98SoundEvent.CommandRefused), wait]);
        var samples = MemoryMarshal.Cast<byte, short>(pcm).ToArray();
        Assert.Equal(4800, Array.FindIndex(samples, sample => sample != 0));
        var effect = Ultima2Pc98Audio.Pcm(Ultima2Pc98Effect.Refusal);
        Assert.Equal(effect, pcm.AsSpan(4800 * 2, effect.Length).ToArray());
        Assert.Equal(9600 + (int)Math.Round(Ultima2Pc98Effects.Duration(Ultima2Pc98Effect.Refusal).TotalSeconds * 48000),
            samples.Length);
        Assert.All(samples[^4700..], sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void EveryEffectEndsAtRest() => Assert.All(Enum.GetValues<Ultima2Pc98Effect>(), effect =>
        Assert.Equal(0, MemoryMarshal.Cast<byte, short>(Ultima2Pc98Audio.Pcm(effect))[^1]));

    [Fact]
    public void TheBuzzerIsAsLoudAsOneFullSsgChannelAndLeavesRoomForTheMusic()
    {
        var chip = new Ym2203();
        chip.Write(7, 0xBE);
        chip.Write(0, 100);
        chip.Write(8, 15);
        var tone = new short[Ym2203.SampleRate / 4];
        chip.Render(tone);
        var settled = tone[(tone.Length / 2)..];
        var buzzer = MemoryMarshal.Cast<byte, short>(Ultima2Pc98Audio.Pcm(Ultima2Pc98Effect.Countdown)).ToArray().Max();
        Assert.InRange((double)(settled.Max() - settled.Min()) / buzzer, 0.95, 1.25);
        // The songs rise to 4,791 above rest and fall to 8,236 below it. The buzzer only rises.
        Assert.True(buzzer + 4791 < short.MaxValue);
    }

    [Fact]
    public void EveryMixedBufferEndsAtRestWhateverItsLength()
    {
        for (var length = 0.7; length < 40; length += 0.173)
        {
            var engine = Ultima2Pc98Audio.MixStars([0.5], TimeSpan.FromMilliseconds(length));
            Assert.Equal(0, MemoryMarshal.Cast<byte, short>(engine)[^1]);
            var hit = Ultima2Pc98Audio.Mix([new(TimeSpan.FromMilliseconds(length), [new(Ultima2Pc98Effect.Hit, 3)])]);
            Assert.Equal(0, MemoryMarshal.Cast<byte, short>(hit)[^1]);
        }
    }

    [Fact]
    public void DepartingStarsSoundOnlyWhenTheyLeave()
    {
        var stars = new Ultima2Pc98Starfield();
        var departures = Enumerable.Range(0, Ultima2Pc98Starfield.LaunchTrailPolls).Select(_ => stars.Poll(erase: false)).ToArray();
        Assert.True(departures.Select(list => list.Count).Distinct().Count() > 1);
        Assert.All(departures.SelectMany(list => list), share => Assert.InRange(share, 0, 1));
        var quiet = Ultima2Pc98Audio.MixStars([], TimeSpan.FromMilliseconds(9.25));
        Assert.Equal(444 * 2, quiet.Length);
        Assert.NotEqual(quiet, Ultima2Pc98Audio.MixStars([0.25], TimeSpan.FromMilliseconds(9.25)));
    }

    [Fact]
    public void AudioWithoutAScoreRemembersTheSongAndDisposes()
    {
        using var audio = new Ultima2Pc98Audio(null);
        audio.StartSong(Ultima2Pc98SongChoice.Earth);
        audio.Update();
        Assert.Equal(Ultima2Pc98SongChoice.Earth, audio.Song);
        audio.StopSong();
        Assert.Equal(0, audio.Song);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6.3)]
    public void APassShorterThanTheEngineSoundCutsItOff(double milliseconds)
    {
        var length = TimeSpan.FromMilliseconds(milliseconds);
        var pcm = Ultima2Pc98Audio.MixStars([0.5], length);
        Assert.Equal((int)Math.Round(length.TotalSeconds * Ultima2Pc98Audio.SampleRate) * 2, pcm.Length);
        Assert.All(pcm.TakeLast(2), sample => Assert.Equal(0, sample));
    }

    private static Ultima2DosTurnEvent Event(Ultima2TurnEvent item, int length = 0) => new(null, item, length);
    private static Ultima2DosTurnEvent Cue(Ultima2SoundCue cue) => new(cue, null, 0);

    [Fact]
    public void ASleepingTurnWritesSeventeenLettersAndRedrawsFiveTimes()
    {
        var turn = new Ultima2Pc98SleepingTurn();
        var clock = TimeSpan.Zero;
        var letters = 0;
        var polls = new List<(int Letter, TimeSpan At)>();
        var step = TimeSpan.FromMilliseconds(1);
        while (!turn.Advance(clock == TimeSpan.Zero ? TimeSpan.Zero : step, () => letters++, Poll))
            clock += step;
        Assert.Equal(17, letters);
        Assert.Equal([1, 5, 9, 13, 17], polls.Select(poll => poll.Letter));
        // Seventeen timer counts, and the drawing of the five redraws on top.
        Assert.Equal((17 * Ultima2Pc98SurfaceAnimation.TimerCount + 5 * Drawing).TotalMilliseconds, clock.TotalMilliseconds, 2.0);
        Assert.Equal((4 * Ultima2Pc98SurfaceAnimation.TimerCount + Drawing).TotalMilliseconds,
            (polls[1].At - polls[0].At).TotalMilliseconds, 2.0);

        TimeSpan Poll()
        {
            polls.Add((letters, clock));
            return Drawing;
        }
    }

    private static readonly TimeSpan Drawing = TimeSpan.FromMilliseconds(20);

    [Fact]
    public void ALateFrameCatchesUpOnTheSleepingTurn()
    {
        var letters = 0;
        Assert.True(new Ultima2Pc98SleepingTurn().Advance(TimeSpan.FromSeconds(2), () => letters++, () => TimeSpan.Zero));
        Assert.Equal(Ultima2Pc98SleepingTurn.Counts, letters);
    }
}
