using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1PreviewText;
using Line = OpenSosaria.Data.Ultima1DosFlightLine;

namespace OpenSosaria.Client;

/// <summary>
/// The lines SPACE prints for each flight command and event (docs/re/ultima1/space-flight.md, "Command and event
/// lines"), built from the strings the importer read from the player's SPACE.EXE. Used with the DOS pack when the
/// module has them (importer 1.10.0 on).
/// </summary>
internal sealed partial class Ultima1SurfaceClient
{
    // The key letters whose commands SPACE refuses with the surface command's name and a question mark (19bd).
    private static readonly Dictionary<char, Line> RefusedCommands = new()
    {
        ['a'] = Line.Attack, ['b'] = Line.Board, ['c'] = Line.Cast, ['d'] = Line.Drop, ['e'] = Line.Enter,
        ['g'] = Line.Get, ['k'] = Line.Klimb, ['o'] = Line.Open, ['q'] = Line.Quit, ['r'] = Line.Ready,
        ['s'] = Line.Steal, ['t'] = Line.Transact, ['u'] = Line.Unlock, ['x'] = Line.Exit
    };

    private IReadOnlyDictionary<Line, string>? FlightLines => DosPresentation ? FlightText?.Lines : VitesseFlightLines;

    /// <summary>Whether SPACE's command and event lines replace the Client's flight wording.</summary>
    internal bool UsesFlightLines => FlightLines is not null;

    /// <summary>
    /// The panel SPACE (21fc) or the Vitesse program (07eb3) draws over the view for the twentieth kill, while it is
    /// shown.
    /// </summary>
    internal IReadOnlyList<string>? SpaceAcePanel => spaceAcePanelShown && FlightLines is { } lines
        ? [lines[Line.SpaceAceFirst], lines[Line.SpaceAceSecond], lines[Line.SpaceAceThird]]
        : null;

    // SPACE waits five timer ticks with the panel shown (2242); the Vitesse program 180 ticks of its 60 Hz heartbeat
    // (07eff).
    private const int SpaceAcePanelTicks = 5;
    private const int VitesseSpaceAcePanelTicks = 180;

    private TimeSpan SpaceAcePanelTime =>
        DosPresentation ? TimerTick * SpaceAcePanelTicks : VitesseTick * VitesseSpaceAcePanelTicks;
    private bool spaceAcePanelShown;

    /// <summary>The open prompt line of a flight stage that waits for a key, or null.</summary>
    internal string? FlightPromptLine(Ultima1SpaceFlight flight) => flight.Stage switch
    {
        Ultima1SpaceStage.ShipChoice => FlightLines is { } lines ? lines[Line.ChooseShip] : Ui("ChooseBerth"),
        _ => null
    };

    /// <summary>
    /// The line SPACE prints for a key it does not accept as a flight command: the refused surface commands print
    /// their name with a question mark, every other key "Huh?" (0f0e); both play speaker cue 1. Null when the
    /// module lacks the lines.
    /// </summary>
    internal string? RefusedFlightKeyLine(char key) => FlightLines is { } lines
        ? lines[RefusedCommands.TryGetValue(char.ToLowerInvariant(key), out var line) ? line : Line.Unrecognized]
        : null;

    /// <summary>The lines of one flight step's alien fire, in the order SPACE prints them (31d7).</summary>
    private IEnumerable<string> AlienFireLines(Ultima1SpaceFlight flight, IReadOnlyDictionary<Line, string> lines)
    {
        foreach (var sound in flight.LastSounds)
        {
            if (sound == Ultima1SpaceSound.AlienFired)
                yield return lines[Line.AlienFires];
            else if (sound == Ultima1SpaceSound.ShieldHit)
                yield return lines[Line.PlayerHit];
        }
    }

    /// <summary>The lines of an event SPACE reports during a flight step (31d7, 350a, 2665, 2731, 3567).</summary>
    private IEnumerable<string> FlightEventLines(Ultima1SpaceFlight flight, Ultima1SpaceEvent flightEvent,
        IReadOnlyDictionary<Line, string> lines, bool hit)
    {
        switch (flightEvent)
        {
            case Ultima1SpaceEvent.Collision:
                yield return lines[Line.Crunch];
                break;
            case Ultima1SpaceEvent.ShieldsDepleted when launchDeath:
                // The Vitesse program has no launch check; the Vitesse pack prints its drained line (07498).
                if (!DosPresentation)
                    yield return ShieldDrainedLine!;
                break;
            case Ultima1SpaceEvent.ShieldsDepleted:
                if (!hit)
                    yield return lines[Line.Crunch];
                yield return ShieldDrainedLine!;
                break;
            case Ultima1SpaceEvent.Incinerated:
                yield return lines[Line.StarMelt];
                break;
            case Ultima1SpaceEvent.ReentryBurned:
                yield return lines[Line.HeatShield];
                yield return lines[Line.HeatShieldSecond];
                break;
            case Ultima1SpaceEvent.Landed:
                yield return lines[Line.Landed];
                break;
            case Ultima1SpaceEvent.Docked:
                yield return lines[Line.Docked];
                break;
            case Ultima1SpaceEvent.NoSpaceSuit:
                yield return lines[Line.Docked];
                yield return lines[Line.Vacuum];
                yield return lines[Line.VacuumSecond];
                break;
            case Ultima1SpaceEvent.CannotPayDockingFee:
                yield return lines[Line.Docked];
                yield return lines[Line.DockingFee];
                yield return lines[Line.DockingFeeSecond];
                // The third line stays open on the prompt row until a key ends it (3622).
                yield return lines[Line.DockingFeeThird];
                break;
        }
    }

    /// <summary>
    /// The lines of a flight command, after the lines of the step that read its key. View is the view before the
    /// command; the event is the one the command itself reported.
    /// </summary>
    private IEnumerable<string> FlightCommandLines(Ultima1SpaceFlight flight, Ultima1SpaceCommand command,
        Ultima1SpaceView view, Ultima1SpaceEvent commandEvent, IReadOnlyDictionary<Line, string> lines)
    {
        var top = view == Ultima1SpaceView.Top;
        switch (command)
        {
            case <= Ultima1SpaceCommand.Down:
                yield return lines[(top ? Line.CounterClockwise : Line.Left) + (int)command];
                if (commandEvent == Ultima1SpaceEvent.Drifting)
                {
                    yield return lines[Line.NoFuel];
                    yield return lines[Line.DriftForever];
                }
                else if (commandEvent == Ultima1SpaceEvent.NotEnoughFuel)
                    yield return lines[Line.NotEnoughFuel];
                else if (commandEvent is Ultima1SpaceEvent.Collision or Ultima1SpaceEvent.ShieldsDepleted)
                {
                    // Steering at an aligned berth (16d3).
                    yield return lines[Line.Crunch];
                    if (commandEvent == Ultima1SpaceEvent.ShieldsDepleted)
                        yield return ShieldDrainedLine!;
                }
                break;
            case >= Ultima1SpaceCommand.Speed1 when top:
                yield return lines[Line.Unrecognized];
                break;
            case >= Ultima1SpaceCommand.Speed1:
                yield return lines[Line.Speed] + (command - Ultima1SpaceCommand.Speed1 + 1);
                if (commandEvent == Ultima1SpaceEvent.NotEnoughFuel)
                    yield return lines[Line.NotEnoughFuel];
                break;
            case Ultima1SpaceCommand.Center:
                yield return lines[top ? Line.Pass : Line.Center];
                break;
            case Ultima1SpaceCommand.ChangeView:
                switch (commandEvent)
                {
                    case Ultima1SpaceEvent.ViewBlockedAtBerth:
                        yield return lines[Line.View] + lines[Line.QuestionMark];
                        yield return lines[Line.ViewDocked];
                        yield return lines[Line.ViewDockedSecond];
                        break;
                    case Ultima1SpaceEvent.EnemyShipsRemain:
                        yield return lines[Line.View] + lines[Line.QuestionMark];
                        yield return lines[Line.EnemiesRemain];
                        yield return lines[Line.EnemiesRemainSecond];
                        break;
                    case Ultima1SpaceEvent.NotEnoughFuel:
                        yield return lines[Line.View];
                        yield return lines[Line.NotEnoughFuel];
                        break;
                    case Ultima1SpaceEvent.FatalViewCollision:
                        // OpenSosaria's own rule for a high-speed view change (docs/differences/ultima1.md).
                        yield return lines[Line.View];
                        yield return Ui("SpaceEventFatalViewCollision");
                        break;
                    default:
                        yield return lines[Line.View];
                        break;
                }
                break;
            case Ultima1SpaceCommand.Fire when top:
                yield return lines[Line.FireRefused];
                break;
            case Ultima1SpaceCommand.Fire:
                yield return lines[Line.Fire];
                if (commandEvent == Ultima1SpaceEvent.NotEnoughFuel)
                    yield return lines[Line.FireNotEnoughFuel];
                else if (commandEvent is Ultima1SpaceEvent.EnemyDestroyed or Ultima1SpaceEvent.SpaceAce)
                {
                    yield return lines[Line.Hit];
                    // The twentieth kill draws the rank panel instead (21fc).
                    if ((short)flight.Character.EnemyVesselsDestroyed > 20)
                        yield return lines[Line.StillSpaceAce];
                }
                break;
            case Ultima1SpaceCommand.HyperJump when top:
                yield return lines[Line.HyperJump] + lines[Line.QuestionMark];
                yield return lines[Line.HyperJumpFrontOnly];
                yield return lines[Line.HyperJumpFrontOnlySecond];
                break;
            case Ultima1SpaceCommand.HyperJump when commandEvent == Ultima1SpaceEvent.NotEnoughFuel:
                yield return lines[Line.HyperJump];
                yield return lines[Line.NotEnoughFuel];
                break;
            case Ultima1SpaceCommand.HyperJump:
                // The line stays open while the jump runs; the jump schedule updates and ends it.
                yield return lines[Line.HyperJump] + lines[Line.HyperJumpUnderway];
                break;
            case Ultima1SpaceCommand.Scan:
                yield return lines[Line.InformAndSearch];
                break;
            case Ultima1SpaceCommand.Status:
                yield return lines[Line.Ztats];
                break;
            case Ultima1SpaceCommand.ToggleSound:
                yield return lines[Line.Noise] + lines[flight.Character.SoundEnabled ? Line.NoiseOn : Line.NoiseOff];
                break;
        }
    }

    /// <summary>The HyperJump line once the star frames start ("Lightspeed!" appended at the cursor, 210c).</summary>
    private string? LightspeedLine => FlightLines is { } lines
        ? lines[Line.HyperJump] + lines[Line.HyperJumpUnderway] + lines[Line.Lightspeed]
        : null;

    /// <summary>
    /// The finished HyperJump line: SPACE moves the cursor back to column 10 (2119) and overwrites the rest with
    /// " completed." and the spaces after it (0cf6).
    /// </summary>
    private string? HyperJumpCompletedLine => FlightLines is { } lines
        ? (lines[Line.HyperJump] + lines[Line.HyperJumpCompleted]).TrimEnd()
        : null;

    /// <summary>The ship-choice lines after a key (3672): the prompt ends, then the port's result.</summary>
    private IEnumerable<string> ShipChoiceLines(Ultima1SpaceFlight flight, Ultima1SpaceCommand? command,
        Ultima1SpaceEvent flightEvent, IReadOnlyDictionary<Line, string> lines)
    {
        yield return lines[Line.ChooseShip];
        if (command is not { } arrow || arrow > Ultima1SpaceCommand.Down)
            yield break;
        if (flightEvent == Ultima1SpaceEvent.WrongBerth)
            yield return lines[Line.PortUnavailable];
        else if (flight.Stage != Ultima1SpaceStage.ShipChoice)
            yield return lines[Line.ShipPrefix] + lines[Line.PortLeft + (int)arrow] + lines[Line.ShipSuffix];
    }
}
