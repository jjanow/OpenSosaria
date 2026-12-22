using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2DosTurnTests
{
    private static readonly byte[] Before = View(1);
    private static readonly byte[] After = View(2);

    [Fact]
    public void AStepSoundsOnTheOldViewAndTheAttackOnTheNewOne()
    {
        var steps = Ultima2DosTurn.Steps([Cue(Ultima2SoundCue.Footsteps, 0), Turn(0), Redraw(0, After),
            Cue(Ultima2SoundCue.MonsterApproach, 0), Cue(Ultima2SoundCue.Damage, 0, Ultima2EffectPicture.HitMark)],
            Before, endsLine: true);

        Assert.Equal([Ultima2SoundCue.Footsteps, null, Ultima2SoundCue.MonsterApproach, Ultima2SoundCue.Damage],
            steps.Select(step => step.Cue));
        Assert.Equal([Before, Before, After, After], steps.Select(step => step.View));
        Assert.Equal(Ultima2EffectPicture.HitMark, steps[^1].Picture);
        // The line ends once the steps have sounded, before the others move.
        Assert.Equal([0, 1, 1, 1], steps.Select(step => step.TextLength));
        Assert.Equal(51.35 + 31.57 + 126.19, Ultima2DosTurn.Length(steps).TotalMilliseconds, 1.0);
    }

    [Fact]
    public void HostileMagicTakesTheTimeOfTwoInversions()
    {
        var steps = Ultima2DosTurn.Steps([Turn(4), Cue(Ultima2SoundCue.Cast, 12, Ultima2EffectPicture.Inverted)], Before);
        Assert.Equal([Ultima2EffectPicture.Inverted, Ultima2EffectPicture.Inverted, Ultima2EffectPicture.Plain],
            steps.Select(step => step.Picture));
        Assert.Equal([null, Ultima2SoundCue.Cast, null], steps.Select(step => step.Cue));
        // Measured in the original: 53.8, 798.2 and 53.8 ms.
        Assert.Equal(905.8, Ultima2DosTurn.Length(steps).TotalMilliseconds, 2.0);
    }

    [Fact]
    public void ATimeDoorReadsItsMapBetweenTheSweeps()
    {
        var transfer = TimeSpan.FromSeconds(4);
        var steps = Ultima2DosTurn.Steps([Cue(Ultima2SoundCue.Footsteps, 0), new(null, Ultima2TurnEvent.TimeDoor, 0, View: View(3)),
            Cue(Ultima2SoundCue.Transition, 0), Redraw(0, After), Cue(Ultima2SoundCue.Transition, 0), Turn(0)],
            Before, transfer);

        Assert.Equal([Ultima2SoundCue.Footsteps, Ultima2SoundCue.Transition, null, Ultima2SoundCue.Transition],
            steps.Select(step => step.Cue));
        Assert.Equal(transfer, steps[2].Duration);
        Assert.Equal([1, 3, 3, 2], steps.Select(step => step.View![0]));
        // The pause is part of the signal, so the second sweep cannot start early.
        var sequence = Ultima2Speaker.Sequence(steps);
        Assert.Equal(Ultima2DosTurn.Length(steps).TotalSeconds, sequence.Sum(period => (long)period) / (double)Ultima1DosAudio.ClockRate, 0.0001);
        Assert.True(sequence.Max() > 4 * Ultima1DosAudio.ClockRate);
    }

    [Fact]
    public void OtherTransfersComeBeforeTheOthersMove()
    {
        var steps = Ultima2DosTurn.Steps([Turn(6), Redraw(6, After), Cue(Ultima2SoundCue.MonsterApproach, 6)], Before,
            TimeSpan.FromSeconds(1), endsLine: true);
        Assert.Equal([1000, 0, 32], steps.Select(step => (int)Math.Round(step.Duration.TotalMilliseconds)));
        Assert.Equal([6, 7, 7], steps.Select(step => step.TextLength));
        Assert.Equal(TimeSpan.FromSeconds(1), Ultima2DosTurn.Length(Ultima2DosTurn.Steps([], Before, TimeSpan.FromSeconds(1))));
    }

    [Fact]
    public void WithSoundOffOnlyThePicturesTakeTime()
    {
        var steps = Ultima2DosTurn.Steps([Cue(Ultima2SoundCue.Refused, 3), Cue(Ultima2SoundCue.Cast, 3, Ultima2EffectPicture.Inverted)],
            Before, muted: true);
        Assert.All(steps, step => Assert.Null(step.Cue));
        Assert.Equal(Ultima2DosTurn.InversionInterval * 2, Ultima2DosTurn.Length(steps));
    }

    [Fact]
    public void TheInvalidMoveLineComesAfterTheReportOfTheStepAndBeforeTheBeep()
    {
        const string field = "\rFIELD", legs = "--LEGS\r", magic = "\rMAGIC";
        var (text, events) = Ultima2DosTurn.InsertRefusal(field + legs + magic, [Cue(Ultima2SoundCue.Damage, field.Length),
            Cue(Ultima2SoundCue.Refused, (field + legs).Length), Turn((field + legs).Length),
            Cue(Ultima2SoundCue.Cast, (field + legs + magic).Length)], "--NO");
        Assert.Equal(field + legs + "--NO" + magic, text);
        Assert.Equal([6, 17, 17, 23], events.Select(item => item.DialogueLength));
        Assert.Equal("--NO", Ultima2DosTurn.InsertRefusal(null, [], "--NO").Dialogue);
    }

    [Fact]
    public void AClickHoldsOneLongHalfWaveAndStepsRepeatIt()
    {
        var click = Ultima2Speaker.Periods(Ultima2SpeakerCue.Plane);
        Assert.Equal([325, 32768, 13700], click);
        var steps = Ultima2Speaker.Periods(Ultima2SoundCue.Footsteps);
        Assert.Equal(2, steps.Count(period => period == 32768));
        Assert.Equal(3, Ultima2Speaker.Periods(Ultima2SoundCue.Hoofbeats).Count(period => period == 32768));
        // Measured in the original between the starts of two clicks: 41.56 ms.
        Assert.Equal(41.56, (steps[1] + steps[2]) * 1000.0 / Ultima1DosAudio.ClockRate, 0.05);
    }

    [Fact]
    public void TheBeepIsASquareWaveOf932Hertz()
    {
        var beep = Ultima2Speaker.Periods(Ultima2SoundCue.Refused);
        Assert.All(beep[1..^1], period => Assert.Equal(2 * 0x500, period));
        // The ending's pair is the same sweep twice.
        Assert.Equal(Ultima2Speaker.Periods(Ultima2SoundCue.Transition)[..^1],
            Ultima2Speaker.Periods(Ultima2SpeakerCue.StrangeForce)[..(Ultima2Speaker.Periods(Ultima2SoundCue.Transition).Length - 1)]);
    }

    private static byte[] View(byte code) => Enumerable.Repeat(code, 200).ToArray();
    private static Ultima2DosTurnEvent Cue(Ultima2SoundCue cue, int text, Ultima2EffectPicture picture = Ultima2EffectPicture.Plain) =>
        new(cue, null, text, DosOnly: true, picture);
    private static Ultima2DosTurnEvent Turn(int text) => new(null, Ultima2TurnEvent.WorldTurn, text, DosOnly: true);
    private static Ultima2DosTurnEvent Redraw(int text, byte[] view) =>
        new(null, Ultima2TurnEvent.Redraw, text, DosOnly: true, View: view);
}
