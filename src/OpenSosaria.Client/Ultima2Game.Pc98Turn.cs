using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>What a PC-9801 turn sounds and shows while it holds up play: effects, flashes and attack marks.</summary>
internal sealed partial class Ultima2Game
{
    private const int Pc98ArrivalCounts = 9;
    private const int Pc98TouchdownCounts = 18;

    private sealed record Pc98TurnMoment(TimeSpan End, Ultima2Pc98TurnStep Step, IReadOnlyList<byte>? View,
        (int X, int Y) Offset);

    private readonly List<Pc98TurnMoment> pc98Turn = [];
    private int pc98Moment;
    private (int X, int Y)? pc98AttackDirection;
    // Steps that wait until the dialogue box is closed.
    private List<Ultima2Pc98TurnStep> pc98HeldSteps = [];
    private bool pc98MinaxSeen;

    private Pc98TurnMoment? CurrentPc98Moment =>
        turnDelay > TimeSpan.Zero && pc98Moment < pc98Turn.Count ? pc98Turn[pc98Moment] : null;

    private void ResetPc98Turn()
    {
        pc98Turn.Clear();
        pc98HeldSteps = [];
        pc98Moment = 0;
        pc98AttackDirection = null;
    }

    private void NotePc98Attack(Ultima2SurfaceCommand command, bool directed) =>
        pc98AttackDirection = directed && game!.Interior is null &&
            game.LastCommand is Ultima2SurfaceCommand.Attack or Ultima2SurfaceCommand.Fire ? command switch
            {
                Ultima2SurfaceCommand.North => (0, -1),
                Ultima2SurfaceCommand.South => (0, 1),
                Ultima2SurfaceCommand.West => (-1, 0),
                Ultima2SurfaceCommand.East => (1, 0),
                _ => null
            } : null;

    /// <summary>The steps of a turn, with the scenes that the original adds to a time door and to a landing.</summary>
    private List<Ultima2Pc98TurnStep> Pc98TurnSteps(Ultima2SurfaceResult result, IReadOnlyList<Ultima2DosTurnEvent> events,
        TimeSpan transfer)
    {
        var steps = Ultima2Pc98Turn.Steps(events, pc98SoundOff);
        // Without sound no song is asked for, and the wait before it goes too.
        var songCounts = pc98SoundOff ? 0 : Ultima2Pc98SongChoice.ChangeWaitCounts;
        if (pc98SoundSwitched)
        {
            // The music driver is reset before the others move.
            steps.Insert(0, Ultima2Pc98Turn.Wait(Ultima2Pc98SongChoice.ChangeWaitCounts) with { AtTarget = true });
            pc98SoundSwitched = false;
        }
        if (result == Ultima2SurfaceResult.Travelled)
            return
            [
                .. steps,
                new(transfer, [], Mark: Ultima2Pc98Mark.Ground, AtTarget: true),
                Ultima2Pc98Turn.Step(Ultima2Pc98SoundEvent.TimeDoor, muted: pc98SoundOff),
                Ultima2Pc98Turn.Wait(Pc98ArrivalCounts + songCounts) with
                    { DialogueLength = int.MaxValue }
            ];
        if (result == Ultima2SurfaceResult.Landed && pc98MusicPlace?.Scene == Ultima2Pc98MusicScene.Space)
        {
            if (game!.Planet == EarthPlanet)
            {
                steps.Add(Ultima2Pc98Turn.Wait(Pc98TouchdownCounts));
                steps.AddRange(Ultima2Pc98Turn.RocketBurns(pc98SoundOff));
            }
            steps.Add(Ultima2Pc98Turn.Wait(Pc98TouchdownCounts + songCounts));
        }
        return steps;
    }

    /// <summary>
    /// Starts the steps on the picture they belong to: the player's own attack on the view <paramref name="before"/>
    /// the others moved, everything else on the present one. The caller sets the turn's length.
    /// </summary>
    private void StartPc98Turn(IReadOnlyList<Ultima2Pc98TurnStep> steps, IReadOnlyList<byte>? before)
    {
        pc98Turn.Clear();
        pc98Moment = 0;
        if (steps.Count == 0)
            return;
        var view = displayedInterior is null && game!.Interior is null &&
            game.Space is not { Phase: not Ultima2SpacePhase.Landing } ? game.SurfaceView() : null;
        var direction = pc98AttackDirection ?? default;
        pc98AttackDirection = null;
        var end = TimeSpan.Zero;
        foreach (var step in steps)
        {
            end += step.Duration;
            pc98Turn.Add(new(end, step, view is null ? null : step.AtTarget ? before ?? view : view,
                step.AtTarget ? direction : default));
        }
        pc98Audio?.Play(steps, Pace);
        AdvancePc98Turn(TimeSpan.Zero);
    }

    private void AdvancePc98Turn(TimeSpan time)
    {
        while (pc98Moment < pc98Turn.Count && time >= pc98Turn[pc98Moment].End)
        {
            pc98Moment++;
            dirty = true;
        }
    }

    /// <summary>Shows a dialogue box. What the turn sounds and shows follows once it is closed.</summary>
    private void OpenPc98Dialogue(string? text, List<Ultima2Pc98TurnStep> steps)
    {
        pc98Dialogue = text;
        AddMessage(text, toCommandWindow: false);
        BeginPc98Acknowledgement();
        pc98HeldSteps = steps;
    }

    /// <summary>Plays what a closed dialogue box held back. Returns false if there was nothing.</summary>
    private bool ReleasePc98Turn()
    {
        if (pc98HeldSteps.Count == 0)
            return false;
        var steps = pc98HeldSteps;
        pc98HeldSteps = [];
        StartPc98Turn(steps, null);
        turnDelay = Ultima2Pc98Turn.Length(steps);
        Changed();
        return true;
    }

    /// <summary>Draws the surface view of the present step with its mark.</summary>
    private void DrawPc98Moment(Pc98TurnMoment moment)
    {
        canvas.Pc98Mark = moment.Step.Mark;
        canvas.Pc98MarkOffset = moment.Offset;
        canvas.Surface(moment.View!, displayedTilePhase);
        canvas.Pc98Mark = Ultima2Pc98Mark.None;
        if (moment.Step.Flash != Ultima2Pc98Flash.None)
            canvas.Pc98Invert();
    }
}
