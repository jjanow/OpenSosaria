using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1PreviewText;
using Line = OpenSosaria.Data.Ultima1DosFlightLine;
using Vitesse = OpenSosaria.Data.Ultima1IigsFlightLine;

namespace OpenSosaria.Client;

/// <summary>
/// The Vitesse program's flight lines (docs/re/ultima1/space-flight.md, "Vitesse flight lines"). Its message window
/// is a log like SPACE's, and each command and event prints the same lines in the same order, so the Vitesse pieces
/// fill the DOS line set and the DOS composition prints them. Used with the Vitesse pack when the module has them
/// (IIGS importer 1.2.0 on).
/// </summary>
internal sealed partial class Ultima1SurfaceClient
{
    /// <summary>The flight line pieces read from the player's Vitesse program, or null for an older module.</summary>
    internal IReadOnlyDictionary<Vitesse, string>? IigsFlightText { get; init; }

    private IReadOnlyDictionary<Line, string>? vitesseFlightLines;

    private IReadOnlyDictionary<Line, string>? VitesseFlightLines => DosPresentation || IigsFlightText is not { } text
        ? null
        : vitesseFlightLines ??= VitesseLines(text);

    /// <summary>The lift-off line: the Vitesse program's own with the Vitesse pack when the module has it.</summary>
    private string LiftedOffLine => VitesseText(Vitesse.LiftedOff) ?? FlightText?.LiftedOff ?? Ui("LiftedOff");

    private string CountdownSeparator =>
        VitesseText(Vitesse.CountdownSeparator) ?? FlightText?.CountdownSeparator ?? DefaultCountdownSeparator;

    private string? ShieldDrainedLine => VitesseText(Vitesse.ShieldDrained) ?? FlightText?.ShieldDrained;

    private string? VitesseText(Vitesse line) =>
        !DosPresentation && IigsFlightText is { } text ? text[line] : null;

    /// <summary>
    /// Fills the DOS line set with the Vitesse pieces. A refused command prints its name from the key table with
    /// the trailing blanks backed over and a question mark (b342, b2e9); an accepted one prints the name alone.
    /// </summary>
    internal static IReadOnlyDictionary<Line, string> VitesseLines(IReadOnlyDictionary<Vitesse, string> text)
    {
        var question = text[Vitesse.QuestionMark];
        string Name(Vitesse line) => text[line].TrimEnd();
        string Refused(Vitesse line) => Name(line) + question;
        return new Dictionary<Line, string>
        {
            [Line.CounterClockwise] = text[Vitesse.CounterClockwise], [Line.Clockwise] = text[Vitesse.Clockwise],
            [Line.Thrust] = text[Vitesse.Thrust], [Line.Retro] = text[Vitesse.Retro],
            [Line.Left] = text[Vitesse.Left], [Line.Right] = text[Vitesse.Right],
            [Line.Climb] = text[Vitesse.Climb], [Line.Dive] = text[Vitesse.Dive],
            [Line.Unrecognized] = text[Vitesse.Unrecognized], [Line.View] = Name(Vitesse.View),
            [Line.QuestionMark] = question, [Line.ViewDocked] = text[Vitesse.ViewDocked],
            [Line.ViewDockedSecond] = text[Vitesse.ViewDockedSecond], [Line.NotEnoughFuel] = text[Vitesse.NotEnoughFuel],
            [Line.EnemiesRemain] = text[Vitesse.EnemiesRemain],
            [Line.EnemiesRemainSecond] = text[Vitesse.EnemiesRemainSecond],
            [Line.InformAndSearch] = Name(Vitesse.InformAndSearch), [Line.FireRefused] = Refused(Vitesse.Fire),
            [Line.Speed] = text[Vitesse.Speed], [Line.NoFuel] = text[Vitesse.NoFuel],
            [Line.DriftForever] = text[Vitesse.DriftForever], [Line.Crunch] = text[Vitesse.Crunch],
            [Line.Attack] = Refused(Vitesse.Attack), [Line.Board] = Refused(Vitesse.Board),
            [Line.Cast] = Refused(Vitesse.Cast), [Line.Drop] = Refused(Vitesse.Drop),
            [Line.Enter] = Refused(Vitesse.Enter), [Line.Get] = Refused(Vitesse.Get),
            [Line.Klimb] = Refused(Vitesse.Klimb), [Line.Open] = Refused(Vitesse.Open),
            [Line.Quit] = Refused(Vitesse.Quit), [Line.Ready] = Refused(Vitesse.Ready),
            [Line.Steal] = Refused(Vitesse.Steal), [Line.Transact] = Refused(Vitesse.Transact),
            [Line.Unlock] = Refused(Vitesse.Unlock), [Line.Exit] = Refused(Vitesse.Exit),
            // The top view's Pass keeps the DOS rules (a step), so it prints the name without the refusal.
            [Line.Pass] = Name(Vitesse.Pass), [Line.Center] = text[Vitesse.Center],
            [Line.HyperJump] = Name(Vitesse.HyperJump), [Line.HyperJumpFrontOnly] = text[Vitesse.HyperJumpFrontOnly],
            [Line.HyperJumpFrontOnlySecond] = text[Vitesse.HyperJumpFrontOnlySecond],
            [Line.HyperJumpUnderway] = text[Vitesse.HyperJumpUnderway], [Line.Lightspeed] = text[Vitesse.Lightspeed],
            [Line.HyperJumpCompleted] = text[Vitesse.HyperJumpCompleted],
            [Line.SpaceAceFirst] = text[Vitesse.SpaceAceFirst], [Line.SpaceAceSecond] = text[Vitesse.SpaceAceSecond],
            [Line.SpaceAceThird] = text[Vitesse.SpaceAceThird], [Line.Fire] = Name(Vitesse.Fire),
            // Fire without fuel prints the shared line (07dab, 07f2f).
            [Line.FireNotEnoughFuel] = text[Vitesse.NotEnoughFuel], [Line.Hit] = text[Vitesse.Hit],
            [Line.StillSpaceAce] = text[Vitesse.StillSpaceAce], [Line.Noise] = Name(Vitesse.Noise),
            [Line.NoiseOn] = text[Vitesse.ToggleOn], [Line.NoiseOff] = text[Vitesse.ToggleOff],
            [Line.Ztats] = Name(Vitesse.Ztats), [Line.StarMelt] = text[Vitesse.StarMelt],
            [Line.Landed] = text[Vitesse.Landed], [Line.HeatShield] = text[Vitesse.HeatShield],
            [Line.HeatShieldSecond] = text[Vitesse.HeatShieldSecond], [Line.AlienFires] = text[Vitesse.AlienFires],
            [Line.PlayerHit] = text[Vitesse.PlayerHit], [Line.Docked] = text[Vitesse.Docked],
            [Line.Vacuum] = text[Vitesse.Vacuum], [Line.VacuumSecond] = text[Vitesse.VacuumSecond],
            [Line.DockingFee] = text[Vitesse.DockingFee], [Line.DockingFeeSecond] = text[Vitesse.DockingFeeSecond],
            [Line.DockingFeeThird] = text[Vitesse.DockingFeeThird], [Line.ChooseShip] = text[Vitesse.ChooseShip],
            [Line.PortUnavailable] = text[Vitesse.PortUnavailable], [Line.ShipPrefix] = text[Vitesse.ShipPrefix],
            [Line.ShipSuffix] = text[Vitesse.ShipSuffix], [Line.PortLeft] = text[Vitesse.PortLeft],
            [Line.PortRight] = text[Vitesse.PortRight], [Line.PortTop] = text[Vitesse.PortTop],
            [Line.PortBottom] = text[Vitesse.PortBottom]
        };
    }
}
