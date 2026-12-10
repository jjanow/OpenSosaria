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

    /// <summary>SPACE's own lines from the module (DOS pack, importer 1.8.0 on); null keeps the Client's wording.</summary>
    internal Ultima1DosSpaceText? DosFlightText { get; init; }

    /// <summary>
    /// After a death in flight the DOS status rows keep SPACE's Shld and Fuel labels over the zeroed hits and food
    /// until resurrection ends: OUT redraws the labels (bdfb) only after its death routine (c47c) returns.
    /// </summary>
    internal bool ShowsFlightStatusLabels => DosPresentation && flightDeath && !session.IsAlive;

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

    private bool AdvanceSpace(Ultima1SpaceFlight flight, int ticks)
    {
        if (flight.Stage == Ultima1SpaceStage.LiftOff)
        {
            var countdown = flight.Countdown;
            flight.AdvanceLiftOff(ticks);
            ReportLiftOff(flight, countdown, ranOut: true);
            RecordSpaceEvent(flight.LastEvent);
            return flight.Countdown != countdown;
        }

        pollTicks += ticks;
        var changed = false;
        while (pollTicks >= PollInterval && flight.Stage == Ultima1SpaceStage.Flight)
        {
            pollTicks -= PollInterval;
            flight.Poll();
            CueSpace(flight, null, flight.LastEvent);
            RecordSpaceEvent(flight.LastEvent);
            changed = true;
        }
        if (flight.Stage != Ultima1SpaceStage.Flight)
            pollTicks = 0;
        return changed;
    }

    private void InputSpace(Ultima1SpaceFlight flight, char key, OverworldAction? direction)
    {
        if (flight.Stage == Ultima1SpaceStage.Status && key is not ('\r' or ' '))
            return;

        var command = direction switch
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
        if (command is null && flight.Stage == Ultima1SpaceStage.Flight)
            return;

        // Inventory accepts Return or Space. The other panels accept any key.
        if (command is not null || key != '\0')
        {
            SpaceEvent = Ultima1SpaceEvent.None;
            PlaySpaceCommandCue(flight, command);
            var countdown = flight.Countdown;
            var flightEvent = flight.Press(command ?? Ultima1SpaceCommand.Center);
            ReportLiftOff(flight, countdown);
            CueSpace(flight, command, flightEvent);
            RecordSpaceEvent(flightEvent);
        }
    }

    // SPACE 3a4e prints the countdown on one message line and then the lift-off line; both stay in the log.
    private void ReportLiftOff(Ultima1SpaceFlight flight, int lastShown, bool ranOut = false)
    {
        launchDeath = false;
        if (lastShown == 0 || flight.Stage == Ultima1SpaceStage.LiftOff)
            return;
        // A countdown that runs out ends on one.
        messages.AddRange([CountdownLine(ranOut ? 1 : lastShown), DosFlightText?.LiftedOff ?? Ui("LiftedOff")]);
        launchDeath = flight.Stage == Ultima1SpaceStage.Returned;
    }

    /// <summary>The countdown line for the last number shown, with SPACE's separator when the module has it.</summary>
    internal string CountdownLine(int lastShown) =>
        CountdownLine(lastShown, DosFlightText?.CountdownSeparator ?? DefaultCountdownSeparator);

    internal const string DefaultCountdownSeparator = "..";

    /// <summary>
    /// The countdown as SPACE prints it from ten down to the last number shown, each followed by the separator
    /// except the final one; a key that skips the countdown leaves the separator after the number it interrupted.
    /// </summary>
    internal static string CountdownLine(int lastShown, string separator) =>
        string.Concat(Enumerable.Range(lastShown, 11 - lastShown).Reverse()
            .Select(number => number == 1 ? "1" : number + separator));

    /// <summary>
    /// The message line for a flight event, or null when none is printed. With the DOS pack, SPACE prints nothing
    /// when the launch check finds no shields (3ade) and its shield-drained line before the other shield deaths
    /// (16d3, 31d7, 350a).
    /// </summary>
    internal string? SpaceEventLine(Ultima1SpaceEvent flightEvent) => flightEvent switch
    {
        Ultima1SpaceEvent.None => null,
        Ultima1SpaceEvent.ShieldsDepleted when DosPresentation && launchDeath => null,
        Ultima1SpaceEvent.ShieldsDepleted when DosFlightText is { } text => text.ShieldDrained,
        _ => Ui("SpaceEvent" + flightEvent)
    };

    private void RecordSpaceEvent(Ultima1SpaceEvent flightEvent)
    {
        if (flightEvent == Ultima1SpaceEvent.None)
            return;
        SpaceEvent = flightEvent;
        PlaySpaceEventCue(flightEvent);
        if (session.Space is not null)
            return;
        flightDeath = !session.IsAlive;
        if (SpaceEventLine(flightEvent) is { } line)
            Report(line);
    }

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
