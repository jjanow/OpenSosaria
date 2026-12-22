using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>What a Sierra DOS turn sounds, prints and shows while it holds up play, and the sound switch
/// (docs/re/ultima2/dos-presentation.md, "Surface effects").</summary>
internal sealed partial class Ultima2Game
{
    private readonly record struct DosStatus(int HitPoints, int Food, int Experience, int Gold);

    private readonly List<(TimeSpan End, Ultima2DosTurnStep Step)> dosTurn = [];
    private int dosMoment;
    // The original writes the counters at the end of a turn.
    private DosStatus? shownStatus;
    // The turn's own text has already ended the line of the command.
    private bool commandLineEnded;
    private bool endingWaits;
    private string? pendingRefusal;

    private Ultima2DosTurnStep? CurrentDosStep =>
        turnDelay > TimeSpan.Zero && dosMoment < dosTurn.Count ? dosTurn[dosMoment].Step : null;

    private void ResetDosTurn()
    {
        dosTurn.Clear();
        dosMoment = 0;
        shownStatus = null;
        commandLineEnded = false;
        endingWaits = false;
        pendingRefusal = null;
    }

    /// <summary>Prepares the steps of a turn and prints the text that comes before the first pause. The caller plays
    /// the steps and sets the turn's length.</summary>
    private List<Ultima2DosTurnStep> StartDosTurn(string? reply, IReadOnlyList<Ultima2DosTurnEvent> events,
        IReadOnlyList<byte>? before, TimeSpan transfer)
    {
        commandLineEnded = game is { IsDead: false, IsVictorious: false, IsFlying: false, Space: null, Interior: null } &&
            events.Any(item => item.Event == Ultima2TurnEvent.WorldTurn);
        var steps = Ultima2DosTurn.Steps(events, displayedInterior is null && game!.Interior is null ? before : null,
            transfer, speaker.Muted, commandLineEnded);
        dosTurn.Clear();
        dosMoment = 0;
        var end = TimeSpan.Zero;
        foreach (var step in steps)
            dosTurn.Add((end += step.Duration, step));
        if (steps.Count > 0)
            QueueTurnDialogue(reply + (commandLineEnded ? "\r" : ""),
                steps.Select(step => (step.TextLength, step.Duration)), reply);
        AdvanceDosTurn(TimeSpan.Zero);
        return steps;
    }

    private void AdvanceDosTurn(TimeSpan time)
    {
        while (dosMoment < dosTurn.Count && time >= dosTurn[dosMoment].End)
        {
            dosMoment++;
            dirty = true;
        }
    }

    /// <summary>Ends the line of the last command before the next prompt. Interior turns print their own line end.</summary>
    private void EndCommandLine()
    {
        if (game?.Interior is null && !commandLineEnded)
            commandWindow.Write("\r");
        commandLineEnded = false;
    }

    private DosStatus DosStatusFor(Ultima2DosSurfaceSession live)
    {
        if (turnDelay <= TimeSpan.Zero || shownStatus is null)
            shownStatus = new(live.HitPoints, live.FoodHundredths, live.Experience, live.Gold);
        return shownStatus.Value;
    }

    /// <summary>How long an effect holds up the original, which is not at all with sound off.</summary>
    private TimeSpan EffectTime(Ultima2SpeakerCue cue) =>
        speaker.Muted ? TimeSpan.Zero : Ultima2Speaker.EffectInterval(cue);

    /// <summary>The part of a measured interval that an effect takes, when sound is off.</summary>
    private TimeSpan MutedTime(Ultima2SpeakerCue cue) =>
        speaker.Muted ? Ultima2Speaker.EffectInterval(cue) : TimeSpan.Zero;

    // The keyboard routine itself handles Control-S. It takes no turn and prints nothing.
    private bool HandleDosSoundKey(Keys key)
    {
        if (pc98Art is not null || page != Page.Play || !controls.ControlDown)
            return false;
        if (key == Keys.S)
            SwitchDosSound();
        return key is Keys.S or Keys.LeftControl or Keys.RightControl;
    }

    private void AddDosSoundButton()
    {
        if (pc98Art is null)
            AddButton(speaker.Muted ? "Ctrl+S  Sound on" : "Ctrl+S  Sound off", SwitchDosSound);
    }

    private void SwitchDosSound()
    {
        // The original reads no keys during an effect or a disk transfer.
        if (turnDelay > TimeSpan.Zero || pageDelay > TimeSpan.Zero || warpFrames.Count != 0)
            return;
        padPicker = false;
        speaker.Muted = !speaker.Muted;
        surfaceRedrawInterval = null;
        dirty = true;
    }
}
