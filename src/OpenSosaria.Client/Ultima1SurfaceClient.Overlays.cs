using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1PreviewText;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1SurfaceClient
{
    private static readonly Ultima1Choice[] SpaceCommands =
    [
        new('v', Ui("ViewChange")), new('f', Ui("Fire")), new('h', Ui("HyperJump")),
        new('i', Ui("SectorScan")), new('z', Ui("Ztats")), new('n', Ui("Noise")),
        new(' ', Ui("CenterReticle"))
    ];

    internal Ultima1SpaceEvent SpaceEvent { get; private set; }

    /// <summary>True when the DOS presentation pack is active: flight messages and status follow SPACE.</summary>
    internal bool DosPresentation { get; init; }

    /// <summary>
    /// SPACE's own lines from the module (importer 1.8.0 on); null keeps the Client's wording. Both packs use them:
    /// the Vitesse program prints the same lift-off, separator and shield-drained lines.
    /// </summary>
    internal Ultima1DosSpaceText? FlightText { get; init; }

    /// <summary>
    /// After a death in flight the DOS status rows keep SPACE's Shld and Fuel labels over the zeroed hits and food
    /// until resurrection ends: OUT redraws the labels (bdfb) only after its death routine (c47c) returns. The
    /// Vitesse program redraws Hits and Food (b1bf) as soon as its death screen is drawn, without a wait.
    /// </summary>
    internal bool ShowsFlightStatusLabels => DosPresentation && flightDeath && !session.IsAlive;
    internal bool ShowsFlightDeathLog => flightDeath && UsesFlightLines;

    // The flight ended on the call that ended lift-off: SPACE's launch check (3ade) found no shields.
    private bool launchDeath;
    private bool flightDeath;

    private static IReadOnlyList<Ultima1Choice> SpaceChoices(Ultima1SpaceFlight flight) => flight.Stage switch
    {
        Ultima1SpaceStage.Flight when flight.View == Ultima1SpaceView.Front =>
            [.. SpaceCommands, .. Enumerable.Range(1, 8).Select(speed =>
                new Ultima1Choice((char)('0' + speed), Ui("SetSpeed", speed)))],
        Ultima1SpaceStage.Flight => SpaceCommands,
        Ultima1SpaceStage.ShipChoice => [],
        Ultima1SpaceStage.LiftOff => [new('\r', Ui("Launch"))],
        _ => [new('\r', Ui("Continue"))]
    };

    private static IReadOnlyList<Ultima1Choice> MondainSceneChoices(Ultima1MondainStage stage) => stage switch
    {
        Ultima1MondainStage.Arrival or Ultima1MondainStage.Victory => [new('\r', Ui("Continue"))],
        _ => []
    };

    // Flight pace (docs/re/ultima1/space-flight.md, "Pace"). The DOS timer tick is 65,536 clocks of the 1.193 MHz
    // timer; a CGA frame is 262 lines of 912 dots at 14.318 MHz, 19,912 timer clocks.
    private static readonly TimeSpan TimerTick = TimeSpan.FromTicks(549_254);
    private static readonly TimeSpan Retrace = TimeSpan.FromTicks(166_884);
    // The top view waits two timer ticks after each poll (3c2d: 5b6d(2)).
    private const int TopViewPollTicks = 2;
    // Retrace periods an XT front-view frame takes up to the end of its retrace wait's first retrace, as first
    // assumed for a poll: the loop's pass (the star frame, the alien ship and the key read with its cursor) ends in
    // the third, or in the fourth while an alien ship is shown. The wait (3355) then counts the rest of the table
    // value at DS:0c9e, 9 - speed. After the pass the period follows its own work on the cycle-exact model (a
    // plain pass reaches the fourth when its star frame replaces enough stars; DosCommandPace.cs, EndFlightWork).
    private const int FrontFrameRetraces = 3;
    private const int FrontFrameRetracesWithTarget = 4;
    private const int SlowestRetraceWait = 9;
    // The jump's warp (2058): clearing the stars, printing "Lightspeed!" and making the streaks' star field (20c7 to
    // 2138; 72.8 ms on the cycle-exact model with the IBM BIOS and a CGA card, from the last speed-up frame's end click to
    // the first streak's click; 86Box gave 81), then 201 star frames in mode 1 and 200 in mode 3 with no wait (2138,
    // 215d), each as long as the XT takes to draw it (medians on the cycle-exact model).
    private static readonly TimeSpan WarpSetup = TimeSpan.FromMilliseconds(72.8);
    private static readonly TimeSpan StreakFrame = TimeSpan.FromMilliseconds(29.15);
    private static readonly TimeSpan WarpFrame = TimeSpan.FromMilliseconds(40.20);
    // The keyboard buffer of the PC BIOS holds 15 keys; SPACE reads one per poll.
    private const int FlightKeyLimit = 15;

    private readonly Queue<(char Key, OverworldAction? Direction)> flightKeys = new();
    // Time left until the next flight poll reads a key or advances the flight.
    private TimeSpan flightWait;
    // Timed steps of a running command (the jump's frames and line, the Space Ace panel), soonest last.
    private readonly List<(TimeSpan At, Action Step)> flightMarks = [];

    /// <summary>The time one flight poll takes in the current view (top view: two timer ticks; front view: the frame
    /// and its retrace wait).</summary>
    internal static TimeSpan FlightPollPeriod(Ultima1SpaceView view, int speed, bool target = false) =>
        view == Ultima1SpaceView.Front
            ? Retrace * ((target ? FrontFrameRetracesWithTarget : FrontFrameRetraces) + SlowestRetraceWait - speed - 1)
            : TimerTick * TopViewPollTicks;

    private bool AdvanceSpace(Ultima1SpaceFlight flight, int ticks, TimeSpan elapsed)
    {
        if (flight.Stage == Ultima1SpaceStage.LiftOff)
        {
            var countdown = flight.Countdown;
            flightKeys.Clear();
            flightMarks.Clear();
            jumpFilm = null;
            flight.AdvanceLiftOff(ticks);
            ReportLiftOff(flight, countdown, ranOut: true);
            RecordSpaceEvent(flight, flight.LastEvent);
            // The DOS launch holds the first poll for its chart and the home sector's drawing.
            flightWait = LaunchHold(flight);
            return flight.Countdown != countdown;
        }

        var changed = AdvanceVitessePage(flight, elapsed);
        flightWait -= elapsed;
        vitesseFlushLeft -= elapsed;
        while (true)
        {
            changed |= RunFlightMarks(all: flightWait <= TimeSpan.Zero);
            if (flightWait > TimeSpan.Zero || flight.Stage != Ultima1SpaceStage.Flight)
                break;
            var period = DosPresentation
                ? FlightPollPeriod(flight.View, flight.Speed, flight.Target is not null)
                : VitesseStepPeriod(flight.View);
            var view = flight.View;
            Ultima1SpaceCommand? command = null;
            BeginFlightWork(flight);
            if (flightKeys.TryDequeue(out var queued))
            {
                MarkFlightKeyRead();
                command = SpaceCommand(queued.Key, queued.Direction);
                RunFlightKey(flight, queued.Key, queued.Direction);
                period = FlightStepAfterKey(view, period);
            }
            else
            {
                flight.Poll();
                CueSpace(flight, null, flight.LastEvent);
                if (UsesFlightLines && flight.IdleTimeout)
                    messages.Add(FlightLines![flight.View == Ultima1SpaceView.Top
                        ? Ultima1DosFlightLine.Pass : Ultima1DosFlightLine.Center]);
                RecordSpaceEvent(flight, flight.LastEvent);
            }
            // The DOS pack also holds the loop for the poll's work: cues, lines, counters and Fire's lasers.
            flightWait += period + EndFlightWork(flight, command, view);
            changed = true;
        }
        if (flight.Stage != Ultima1SpaceStage.Flight && flightMarks.Count == 0)
            flightWait = TimeSpan.Zero;
        // Keys typed during flight stay in the buffer for the next prompt, as SPACE's reads do.
        while (flight.Stage is not (Ultima1SpaceStage.Flight or Ultima1SpaceStage.Returned) &&
               flightKeys.TryDequeue(out var pending))
        {
            InputSpace(flight, pending.Key, pending.Direction);
            changed = true;
        }
        return changed;
    }

    // Marks hold the wait left when they run. A finished wait runs the rest: they belong to the command before it.
    private bool RunFlightMarks(bool all)
    {
        var ran = false;
        while (flightMarks.Count > 0 && (all || flightMarks[^1].At >= flightWait))
        {
            var step = flightMarks[^1].Step;
            flightMarks.RemoveAt(flightMarks.Count - 1);
            step();
            ran = true;
        }
        return ran;
    }

    /// <summary>
    /// Adds the time a command spends after the poll that read its key, with steps at offsets from its start. The
    /// poll's own period is added after the command runs, so the command's time comes first in the wait.
    /// </summary>
    private void ExtendFlightCommand(TimeSpan duration, IEnumerable<(TimeSpan Offset, Action Step)> steps)
    {
        var start = flightWait;
        flightWait += duration;
        flightMarks.AddRange(steps.Select(step => (start + duration - step.Offset, step.Step)));
        flightMarks.Sort((a, b) => a.At.CompareTo(b.At));
    }

    private void InputSpace(Ultima1SpaceFlight flight, char key, OverworldAction? direction)
    {
        if (KeepVitessePageKey(key, direction))
            return;
        if (flight.Stage == Ultima1SpaceStage.Status && key is not ('\r' or ' '))
            return;
        if (flight.Stage == Ultima1SpaceStage.Flight)
        {
            // SPACE reads one key per poll, after the poll's flight step (3ade); keys wait in the buffer.
            if (DropsVitesseKey())
                return;
            if (TakeVitesseMoveAtOnce(flight, key, direction))
                return;
            if (flightKeys.Count < FlightKeyLimit && (SpaceCommand(key, direction) is not null ||
                    key != '\0' && RefusedFlightKeyLine(key) is not null))
                flightKeys.Enqueue((key, direction));
            return;
        }
        var stageBefore = flight.Stage;
        RunFlightKey(flight, key, direction);
        HoldVitesseDismissal(flight, stageBefore);
    }

    private static Ultima1SpaceCommand? SpaceCommand(char key, OverworldAction? direction) => direction switch
    {
        OverworldAction.North => Ultima1SpaceCommand.Up,
        OverworldAction.South => Ultima1SpaceCommand.Down,
        OverworldAction.West => Ultima1SpaceCommand.Left,
        OverworldAction.East => Ultima1SpaceCommand.Right,
        _ => key switch
        {
            'v' => Ultima1SpaceCommand.ChangeView, 'f' => Ultima1SpaceCommand.Fire,
            'h' => Ultima1SpaceCommand.HyperJump, 'i' => Ultima1SpaceCommand.Scan,
            'z' => Ultima1SpaceCommand.Status, 'n' => Ultima1SpaceCommand.ToggleSound,
            ' ' => Ultima1SpaceCommand.Center,
            >= '1' and <= '8' => Ultima1SpaceCommand.Speed1 + (key - '1'),
            _ => (Ultima1SpaceCommand?)null
        }
    };

    private void RunFlightKey(Ultima1SpaceFlight flight, char key, OverworldAction? direction)
    {
        var command = SpaceCommand(key, direction);
        var stage = flight.Stage;
        if (command is null && stage == Ultima1SpaceStage.Flight)
        {
            // A key SPACE does not dispatch still ends a poll: the flight steps, then the refusal (0f0e, 19bd).
            if (RefusedFlightKeyLine(key) is not { } refusal)
                return;
            flight.PressUnrecognized();
            CueSpace(flight, null, flight.LastEvent);
            RecordSpaceEvent(flight, flight.StepEvent);
            if (flight.Stage != Ultima1SpaceStage.Flight)
                return;
            messages.Add(refusal);
            // The Vitesse program clears the sound flag around the front view's "Huh?" (7b68).
            if (flight.Character.SoundEnabled && (DosPresentation || flight.View == Ultima1SpaceView.Top))
                PlayFlightCue(Ultima1SoundCue.Rejection);
            HoldVitesseRefusal(flight);
            return;
        }

        // Inventory accepts Return or Space. The other panels accept any key.
        if (command is null && key == '\0')
            return;

        SpaceEvent = Ultima1SpaceEvent.None;
        PlaySpaceCommandCue(flight, command);
        var countdown = flight.Countdown;
        var view = flight.View;
        var startSpeed = flight.Speed;
        var alien = flight.InspectSector(flight.SectorPosition.X, flight.SectorPosition.Y).Enemies > 0;
        var still = flight.Drift == (0, 0);
        var flightEvent = flight.Press(command ?? Ultima1SpaceCommand.Center);
        if (stage == Ultima1SpaceStage.Flight)
        {
            HoldVitesseCommand(flight, command, view, still);
            DrawVitessePage(flight, stage);
        }
        ReportLiftOff(flight, countdown);
        if (countdown != 0 && flight.Stage == Ultima1SpaceStage.Flight)
            flightWait = LaunchHold(flight);
        CueSpace(flight, command, flightEvent);
        if (stage == Ultima1SpaceStage.Flight && FlightLines is { } lines)
        {
            RecordSpaceEvent(flight, flight.StepEvent);
            if (flight.StepEvent == Ultima1SpaceEvent.None || flight.Stage == Ultima1SpaceStage.Flight ||
                flight.CommandEvent != Ultima1SpaceEvent.None)
            {
                messages.AddRange(FlightCommandLines(flight, command!.Value, view, flight.CommandEvent, lines));
                RecordSpaceEvent(flight, flight.CommandEvent, fromCommand: true);
            }
            if (command == Ultima1SpaceCommand.HyperJump && flight.CommandEvent == Ultima1SpaceEvent.SectorChanged)
            {
                if (DosPresentation)
                    ScheduleJump(flight);
                else
                    ScheduleVitesseJump(flight, startSpeed, alien);
            }
            else if (command == Ultima1SpaceCommand.Fire && (short)flight.Character.EnemyVesselsDestroyed == 20 &&
                     flight.CommandEvent == Ultima1SpaceEvent.SpaceAce)
                ExtendFlightCommand(SpaceAcePanelTime,
                    [(TimeSpan.Zero, () => spaceAcePanelShown = true),
                        (SpaceAcePanelTime, () => spaceAcePanelShown = false)]);
            // Fire in top view and the digits there are refused with cue 1 (163c through 19bd, 0f0e).
            if (flight.Character.SoundEnabled && view == Ultima1SpaceView.Top &&
                command is Ultima1SpaceCommand.Fire or >= Ultima1SpaceCommand.Speed1)
                PlayFlightCue(Ultima1SoundCue.Rejection);
        }
        else if (stage == Ultima1SpaceStage.ShipChoice && FlightLines is { } choiceLines)
        {
            messages.AddRange(ShipChoiceLines(flight, command, flightEvent, choiceLines));
            RecordSpaceEvent(flight, flightEvent, fromCommand: true);
        }
        else if (stage == Ultima1SpaceStage.Flight)
        {
            if (command == Ultima1SpaceCommand.HyperJump && flightEvent == Ultima1SpaceEvent.SectorChanged)
            {
                if (DosPresentation)
                    ScheduleJump(flight);
                else
                    ScheduleVitesseJump(flight, startSpeed, alien);
            }
            RecordSpaceEvent(flight, flightEvent);
        }
        else
            RecordSpaceEvent(flight, flightEvent);
    }

    /// <summary>
    /// Times the jump to light speed after the poll that read its key (2058) from the Core's film: the speed-up and
    /// slowing frames at the front view's pace for their speed, the clearing before "Lightspeed!", then the streak
    /// and warp frames. Each frame clicks as it starts; the DOS pack also draws it.
    /// </summary>
    private void ScheduleJump(Ultima1SpaceFlight flight)
    {
        if (flight.LastJump is not { } film)
            return;
        var steps = new List<(TimeSpan, Action)>();
        var at = TimeSpan.Zero;
        // The jump runs as soon as its key's poll ends, so its picture starts now.
        if (DosPresentation)
            StartJumpPicture(film);
        foreach (var frame in film.Frames)
        {
            var (period, cue) = frame.Stage switch
            {
                Ultima1JumpStage.Clearing => (WarpSetup, (Ultima1SoundCue?)null),
                Ultima1JumpStage.Streaks => (StreakFrame, Ultima1SoundCue.StreakFrame),
                Ultima1JumpStage.Warp => (WarpFrame, Ultima1SoundCue.WarpFrame),
                _ => (FlightPollPeriod(Ultima1SpaceView.Front, frame.Speed, frame.Target is not null),
                    Ultima1SoundCue.SpaceFrame)
            };
            steps.Add((at, () =>
            {
                if (cue is { } click && flight.Character.SoundEnabled)
                    playCue(click);
                if (DosPresentation)
                    DrawJumpFrame(film, frame);
            }));
            at += period;
            if (frame.Stage == Ultima1JumpStage.Clearing && LightspeedLine is { } lightspeed)
                steps.Add((at, () => ReplaceOpenLine(lightspeed)));
        }
        // One step, as marks at the same time run in no set order.
        steps.Add((at, () =>
        {
            if (HyperJumpCompletedLine is { } completed)
                ReplaceOpenLine(completed);
            if (DosPresentation)
                EndJumpPicture(film);
        }));
        ExtendFlightCommand(at, steps);
    }

    private void ReplaceOpenLine(string line)
    {
        if (messages.Count > 0)
            messages[^1] = line;
    }

    /// <summary>
    /// Records a flight event: its cue, the Vitesse panel's event and its lines. With SPACE's lines a step prints
    /// its alien fire and event lines; a command's own lines come from the command.
    /// </summary>
    private void RecordSpaceEvent(Ultima1SpaceFlight flight, Ultima1SpaceEvent flightEvent, bool fromCommand = false)
    {
        IReadOnlyList<string> lines = FlightLines is { } dos
            ? fromCommand ? [] : [.. AlienFireLines(flight, dos), .. FlightEventLines(flight, flightEvent, dos,
                hit: flight.LastSounds.Contains(Ultima1SpaceSound.ShieldHit))]
            : SpaceEventLine(flightEvent) is { } line ? [line] : [];
        if (flightEvent == Ultima1SpaceEvent.None && lines.Count == 0)
            return;
        if (flightEvent != Ultima1SpaceEvent.None)
        {
            SpaceEvent = flightEvent;
            PlaySpaceEventCue(flightEvent);
        }
        if (session.Space is not null)
        {
            // SPACE prints each event as a line of its message window (5b4c), which keeps scrolling during flight;
            // so does the Vitesse program (b11f).
            if (DosPresentation || UsesFlightLines)
                messages.AddRange(lines);
            return;
        }
        flightDeath = !session.IsAlive;
        Report(lines);
    }

    // SPACE 3a4e prints the countdown on one message line and then the lift-off line; both stay in the log.
    private void ReportLiftOff(Ultima1SpaceFlight flight, int lastShown, bool ranOut = false)
    {
        launchDeath = false;
        if (lastShown == 0 || flight.Stage == Ultima1SpaceStage.LiftOff)
            return;
        // A countdown that runs out ends on one.
        messages.AddRange([CountdownLine(ranOut ? 1 : lastShown), LiftedOffLine]);
        launchDeath = flight.Stage == Ultima1SpaceStage.Returned;
    }

    /// <summary>
    /// The countdown line for the last number shown, with SPACE's separator when the module has it. The Vitesse
    /// program prints the separator after every number, the last one too (071c5), from column 1 of its 30-column
    /// window; its character routine (0bf0) draws nothing past the last column, so the final separator is lost.
    /// </summary>
    internal string CountdownLine(int lastShown)
    {
        var line = CountdownLine(lastShown, CountdownSeparator, !DosPresentation);
        return DosPresentation || line.Length <= VitesseCountdownColumns ? line : line[..VitesseCountdownColumns];
    }

    // Columns 1 to 29 of the Vitesse message window.
    private const int VitesseCountdownColumns = 29;

    internal const string DefaultCountdownSeparator = "..";

    /// <summary>
    /// The countdown as SPACE prints it from ten down to the last number shown, each followed by the separator
    /// except the final one; a key that skips the countdown leaves the separator after the number it interrupted.
    /// </summary>
    internal static string CountdownLine(int lastShown, string separator, bool separatorAfterOne = false) =>
        string.Concat(Enumerable.Range(lastShown, 11 - lastShown).Reverse()
            .Select(number => number == 1 && !separatorAfterOne ? "1" : number + separator));

    /// <summary>
    /// The message line for a flight event, or null when none is printed. With the DOS pack, SPACE prints nothing
    /// when the launch check finds no shields (3ade) and its shield-drained line before the other shield deaths
    /// (16d3, 31d7, 350a). The Vitesse program has no launch check and prints its drained line before every shield
    /// death (07498, 08208), so the Vitesse pack prints it for the launch death too.
    /// </summary>
    internal string? SpaceEventLine(Ultima1SpaceEvent flightEvent) => flightEvent switch
    {
        Ultima1SpaceEvent.None => null,
        Ultima1SpaceEvent.ShieldsDepleted when DosPresentation && launchDeath => null,
        Ultima1SpaceEvent.ShieldsDepleted when ShieldDrainedLine is { } drained => drained,
        _ => Ui("SpaceEvent" + flightEvent)
    };

    private static string SpaceDirectionLabel(Ultima1SpaceFlight space, OverworldAction action)
    {
        if (space.Stage == Ultima1SpaceStage.ShipChoice || space.View == Ultima1SpaceView.Front)
            return action.ToString();
        return action switch
        {
            OverworldAction.North => "Thrust", OverworldAction.South => "Retro",
            OverworldAction.West => "TurnLeft", OverworldAction.East => "TurnRight",
            _ => action.ToString()
        };
    }

    private bool AdvanceMondain(Ultima1MondainEncounter mondain, int ticks)
    {
        if (ticks == 0)
            return false;

        var stage = mondain.Stage;
        mondain.AdvanceScene(ticks);
        pollTicks += ticks;
        var turns = mondain.Turns;
        while (pollTicks >= PollInterval)
        {
            pollTicks -= PollInterval;
            mondain.Poll();
        }
        if (mondain.Turns != turns)
        {
            CueChamber(mondain);
            Report(mondain.Messages);
        }
        return stage != mondain.Stage || mondain.Stage is Ultima1MondainStage.Chamber;
    }

    private void InputMondain(Ultima1MondainEncounter mondain, char key, OverworldAction? direction)
    {
        if (mondain.Stage != Ultima1MondainStage.Chamber)
        {
            if (mondain.Stage == Ultima1MondainStage.Arrival && key is '\r' or ' ')
                mondain.Acknowledge();
            else if (mondain.Stage == Ultima1MondainStage.Victory && (key != '\0' || direction is not null))
                mondain.SkipVictoryNotice();
            return;
        }

        var turns = mondain.Turns;
        if (mondain.ZtatsPage is not null)
        {
            if (key is '\r' or ' ')
                mondain.Acknowledge();
        }
        else if (mondain.ReadyMenu is not null)
            mondain.ChooseReadyItem(key is >= 'a' and <= 'z' ? key - 'a' : null);
        else if (mondain.ReadyCategoryPrompt is not null)
            mondain.ChooseReadyCategory(EquipmentCategory(key));
        else if (mondain.NeedsDirection)
            mondain.ChooseDirection(direction);
        else if (direction is { } movement)
            mondain.TakeAction(movement);
        else if (key is '8' or '2' or '4' or '6')
            mondain.AttackShortcut(key switch
            {
                '8' => OverworldAction.North, '2' => OverworldAction.South,
                '4' => OverworldAction.West, _ => OverworldAction.East
            });
        else
            mondain.TakeAction(key switch
            {
                ' ' => Ultima1MondainCommand.Pass, 'a' => Ultima1MondainCommand.Attack,
                'c' => Ultima1MondainCommand.Cast, 'g' => Ultima1MondainCommand.Get,
                'i' => Ultima1MondainCommand.Inform, 'n' => Ultima1MondainCommand.ToggleSound,
                'r' => Ultima1MondainCommand.Ready, 'z' => Ultima1MondainCommand.Ztats,
                'b' => Ultima1MondainCommand.Board, 'd' => Ultima1MondainCommand.Drop,
                'e' => Ultima1MondainCommand.Enter, 'f' => Ultima1MondainCommand.Fire,
                'h' => Ultima1MondainCommand.HyperJump, 'k' => Ultima1MondainCommand.Klimb,
                'o' => Ultima1MondainCommand.Open, 'q' => Ultima1MondainCommand.Quit,
                's' => Ultima1MondainCommand.Steal, 't' => Ultima1MondainCommand.Transact,
                'u' => Ultima1MondainCommand.Unlock, 'v' => Ultima1MondainCommand.View,
                'x' => Ultima1MondainCommand.Exit, _ => Ultima1MondainCommand.Unrecognized
            });

        if (mondain.Turns != turns)
        {
            CueChamber(mondain);
            Report(mondain.Messages);
        }
    }

    private static Ultima1EquipmentKind? EquipmentCategory(char key) => key switch
    {
        'w' => Ultima1EquipmentKind.Weapon, 'a' => Ultima1EquipmentKind.Armour,
        's' => Ultima1EquipmentKind.Spell, _ => null
    };
}
