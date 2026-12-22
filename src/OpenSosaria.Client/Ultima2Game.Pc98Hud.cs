using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The PC-9801 command window, counters, full screens, space view and death screen.</summary>
internal sealed partial class Ultima2Game
{
    private const byte Pc98Red = 2;
    private const int Pc98LowCount = 100;
    private const int Pc98LowFuel = 10;
    private const int Pc98IdlePolls = 60;
    private const int Pc98CountdownStart = 10;
    private const int Pc98CountdownPolls = 5;
    private const int Pc98BlastCues = 20;
    // The sound numbers of the original's effect table.
    private const int Pc98CountdownSound = 0;
    private const int Pc98BlastSound = 1;
    private const int Pc98DeathSound = 2;
    // A key poll waits three timer counts, then the space view moves its stars.
    private static readonly TimeSpan Pc98KeyPoll = Pc98TitleTick * 3;
    // The star loops run as fast as the machine allows. Measured on a 16 MHz PC-9801RS in MAME.
    private static readonly TimeSpan Pc98TrailPoll = TimeSpan.FromMilliseconds(9.25);
    private static readonly TimeSpan Pc98SweepPoll = TimeSpan.FromMilliseconds(4.75);
    // One water step of the map, measured the same way, on top of the key poll it follows.
    private static readonly TimeSpan Pc98MapPoll = TimeSpan.FromMilliseconds(34);

    private readonly Queue<(TimeSpan Delay, Action Step)> pc98Script = new();
    private TimeSpan pc98ScriptClock;
    private TimeSpan pc98PollClock;
    private int pc98CursorFrame;
    private int pc98IdlePoll;
    private int pc98StatusPage;
    private string? pc98Dialogue;
    private Ultima2Pc98Starfield? pc98Stars;
    private (int Fuel, Ultima2SpaceCoordinates Coordinates) pc98SpaceCounters;
    private bool pc98Dying;
    private int[] pc98Counters = [0, 0, 0, 0];
    // The map stays in view through the countdown, although the rules have already left the ground.
    private IReadOnlyList<byte>? heldPc98Surface;
    // The counters keep the old position until the first half of the warp is over.
    private Ultima2SpaceCoordinates pc98RequestedCoordinates;

    /// <summary>Called when the original plays an entry of its effect table during these screens.</summary>
    partial void PlayPc98HudSound(int effect);

    private static string Pc98Label(string key) => CommandText.GetString(key) ?? key;

    private void ResetPc98Hud()
    {
        pc98Script.Clear();
        pc98ScriptClock = pc98PollClock = TimeSpan.Zero;
        pc98IdlePoll = pc98StatusPage = 0;
        pc98Dialogue = null;
        pc98Stars = null;
        heldPc98Surface = null;
        pc98Sleep = null;
        pc98Dying = false;
    }

    private void Pc98After(TimeSpan delay, Action step) => pc98Script.Enqueue((delay, step));

    private void AdvancePc98Hud(TimeSpan time)
    {
        if (page != Page.Play || game is null || game.PendingAutomaticSave is not null || turnDelay > TimeSpan.Zero)
            return;
        if (game.IsDead && !pc98Dying && pc98Script.Count == 0 && pc98Dialogue is null)
            StartPc98Death();
        if (pc98Script.Count != 0)
        {
            pc98ScriptClock += time;
            while (pc98Script.TryPeek(out var next) && pc98ScriptClock >= next.Delay)
            {
                pc98ScriptClock -= next.Delay;
                pc98Script.Dequeue().Step();
                dirty = true;
            }
            if (pc98Script.Count == 0)
                pc98ScriptClock = pc98PollClock = TimeSpan.Zero;
            return;
        }

        if (pc98Dialogue is null && IsPc98Asleep)
        {
            AdvancePc98Sleep(time);
            return;
        }

        var starsMove = pc98Stars is not null && !game.IsDead && game.Space is { Phase: not Ultima2SpacePhase.Landing };
        var interval = Pc98KeyPoll + (starsMove ? StarPoll(erase: true) : TimeSpan.Zero);
        pc98PollClock += time;
        while (pc98PollClock >= interval)
        {
            pc98PollClock -= interval;
            pc98CursorFrame++;
            dirty = true;
            if (!starsMove)
                continue;
            PollPc98Stars(erase: true);
            if (game.Space!.Phase == Ultima2SpacePhase.Orbit && ++pc98IdlePoll == Pc98IdlePolls)
            {
                commandWindow.Write(HudLabel("Pass", "PASS"));
                BeginSpacePrompt();
            }
        }
    }

    private void PollPc98Stars(bool erase)
    {
        var heading = game!.Space?.ViewCenter switch
        {
            (32, _) => (110, 80),
            (223, _) => (210, 80),
            (_, 16) => (160, 40),
            (_, 111) => (160, 120),
            _ => Ultima2Pc98Starfield.Ahead
        };
        if (pc98Stars!.Center != heading)
            pc98Stars.Steer(heading);
        var departures = pc98Stars.Poll(erase);
        // Only the polls that leave trails sound the stars that go.
        PlayPc98Stars(erase ? [] : departures, StarPoll(erase));
    }

    /// <summary>The length of one star poll. Without sound the engine effect no longer slows it.</summary>
    private TimeSpan StarPoll(bool erase) => (erase ? Pc98SweepPoll : Pc98TrailPoll) -
        (pc98SoundOff ? Ultima2Pc98Effects.Duration(Ultima2Pc98Effect.Engine) : TimeSpan.Zero);

    private void StartPc98Flight(bool launch, IReadOnlyList<byte>? ground)
    {
        heldPc98Surface = ground;
        var rules = module.SpaceRules()!;
        var later = rules.Messages["Warp"];
        var engaged = later[(later.TrimEnd('\r').LastIndexOf('\r') + 1)..];
        var prefix = rules.Messages[launch ? "LaunchRocket" : "Warp"];
        var message = game!.LastDialogue ?? "";
        var arrival = message.StartsWith(prefix, StringComparison.Ordinal) ? message[prefix.Length..] : message;
        var preparation = prefix.EndsWith(engaged, StringComparison.Ordinal) ? prefix[..^engaged.Length] : prefix;
        if (launch)
        {
            var line = preparation.IndexOf('\r') + 1;
            commandWindow.Write(preparation[..line]);
            Pc98After(Pc98TitleTick * 18, () => commandWindow.Write(preparation[line..] + "\r"));
            for (var number = Pc98CountdownStart; number >= 0; number--)
            {
                var digits = number.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(2, '.');
                for (var poll = 0; poll < Pc98CountdownPolls; poll++)
                    Pc98After(Pc98KeyPoll + Pc98MapPoll, () =>
                    {
                        if (ground is not null)
                            canvas.Pc98SurfaceAnimation!.Poll(ground);
                    });
                Pc98After(TimeSpan.Zero, () =>
                {
                    commandWindow.Write(digits, Pc98Red);
                    PlayPc98HudSound(Pc98CountdownSound);
                });
            }
            Pc98After(Pc98TitleTick * 18, () => commandWindow.Write("\r"));
            var blast = Pc98TitleTick +
                (pc98SoundOff ? TimeSpan.Zero : Ultima2Pc98Effects.Duration(Ultima2Pc98Effect.Refusal));
            for (var cue = 0; cue < Pc98BlastCues; cue++)
                Pc98After(cue == 0 ? TimeSpan.Zero : blast, () => PlayPc98HudSound(Pc98BlastSound));
            Pc98After(blast, () =>
            {
                pc98Stars = new();
                UpdatePc98SpaceCounters(rules.Planets[game!.Planet]);
            });
        }
        else
        {
            commandWindow.Write(preparation);
            pc98Stars ??= new();
            pc98Stars.Steer(Ultima2Pc98Starfield.Ahead);
            pc98Stars.Reseed();
            Polls(Ultima2Pc98Starfield.WarpPreparationPolls, erase: true);
        }
        Pc98After(TimeSpan.Zero, () =>
        {
            commandWindow.Write(engaged);
            pc98Stars!.Reseed();
        });
        Polls(Ultima2Pc98Starfield.LaunchTrailPolls, erase: false);
        Pc98After(TimeSpan.Zero, () =>
        {
            UpdatePc98SpaceCounters(launch ? rules.Planets[game!.Planet] : pc98RequestedCoordinates);
            pc98Stars!.Reseed();
        });
        Polls(Ultima2Pc98Starfield.LaunchSweepPolls, erase: true);
        Pc98After(TimeSpan.Zero, () =>
        {
            AddMessage(message, toCommandWindow: false);
            commandWindow.Write(arrival);
            if (!game!.IsDead)
                BeginSpacePrompt();
        });

        void Polls(int count, bool erase)
        {
            for (var poll = 0; poll < count; poll++)
                Pc98After(StarPoll(erase), () => PollPc98Stars(erase));
        }
    }

    private void EnterPc98Coordinate(int digit)
    {
        pc98RequestedCoordinates = game!.Space!.DigitsEntered switch
        {
            0 => new(digit, 0, 0),
            1 => pc98RequestedCoordinates with { Yako = digit },
            _ => pc98RequestedCoordinates with { Zabo = digit }
        };
    }

    private void UpdatePc98SpaceCounters(Ultima2SpaceCoordinates coordinates) =>
        pc98SpaceCounters = (game!.Space?.Fuel ?? pc98SpaceCounters.Fuel, coordinates);

    private void BeginPc98SpacePrompt()
    {
        if (game?.Space is { } space)
        {
            pc98Stars ??= new();
            UpdatePc98SpaceCounters(space.Coordinates);
        }
        pc98IdlePoll = 0;
        commandWindow.BeginArrowPrompt();
    }

    private void StartPc98Death()
    {
        pc98Dying = true;
        for (var cue = 0; cue < 3; cue++)
            PlayPc98HudSound(Pc98DeathSound);
        if (commandWindow.Column > 1)
            commandWindow.Write("\r");
        commandWindow.Write(game!.Snapshot().Character.Name + Pc98Label("pc98-died") + "\r");
        Pc98After(Pc98TitleTick * 80, BeginPc98Acknowledgement);
        dirty = true;
    }

    private void BeginPc98Acknowledgement()
    {
        if (commandWindow.Column > 1)
            commandWindow.Write("\r");
        commandWindow.Write(Pc98Label("pc98-continue"));
        pc98PollClock = TimeSpan.Zero;
    }

    /// <summary>Handles the keys of the PC-9801 screens that the DOS rules do not know about.</summary>
    private bool PressPc98Key(char key)
    {
        if (pc98Script.Count != 0)
            return true;
        if (pc98Dying)
        {
            if (key is ' ' or '\r' or '\x1b')
                Show(Page.Menu);
            return true;
        }
        if (pc98Dialogue is not null)
        {
            if (key is ' ' or '\r')
            {
                pc98Dialogue = null;
                commandWindow.ClearBottomLine();
                if (!ReleasePc98Turn())
                {
                    commandWindow.Write("\r");
                    BeginCommandPrompt();
                }
            }
            return true;
        }
        if (game!.SharedPrompt == Ultima2SharedPrompt.Status &&
            pc98StatusPage + 1 < Ultima2Pc98StatusSheet.Pages(labels, game.Snapshot().Character).Count)
        {
            pc98StatusPage++;
            return true;
        }
        if (game.SharedPrompt is Ultima2SharedPrompt.Status or Ultima2SharedPrompt.View)
        {
            pc98StatusPage = 0;
            commandWindow.ClearBottomLine();
        }
        else if (game.Space?.Phase == Ultima2SpacePhase.HyperspaceInput && key is >= '0' and <= '9')
            EnterPc98Coordinate(key - '0');
        return false;
    }

    /// <summary>Draws the PC-9801 screens that replace the map. Returns false when the map stays.</summary>
    private bool DrawPc98Screen(Ultima2DosSurfaceSession live)
    {
        if (pc98Dying)
            canvas.Pc98Death();
        else if (pc98Stars is not null && (pc98Script.Count != 0 ||
                     live.Space is { Phase: not Ultima2SpacePhase.Landing }))
            canvas.Pc98Space(pc98Stars);
        else if (pc98Script.Count != 0 && heldPc98Surface is not null)
            canvas.Surface(heldPc98Surface, displayedTilePhase);
        else if (live.SharedPrompt == Ultima2SharedPrompt.Status)
            DrawPc98Status(live);
        else if (live.SharedPrompt == Ultima2SharedPrompt.View)
        {
            var snapshot = live.Snapshot();
            canvas.Pc98MapView(snapshot.Map, snapshot.Actors.Where(actor => actor.IsOccupied)
                .Select(actor => ((int)actor.X, (int)actor.Y)).Append(snapshot.Position));
            AddButton("Continue", () => Press(' '));
        }
        else if (live.EquipmentPrompt is { } prompt)
            DrawPc98List(live, prompt.Command);
        else
            return false;
        return true;
    }

    private void DrawPc98Status(Ultima2DosSurfaceSession live)
    {
        var character = live.Snapshot().Character;
        var pages = Ultima2Pc98StatusSheet.Pages(labels, character);
        canvas.Pc98Frame(commands: true);
        canvas.Pc98BarTitle(top: true, 13, 25, Pc98Label("pc98-inventory"));
        if (pc98StatusPage + 1 < pages.Count)
            canvas.Pc98BarTitle(top: false, 16, 23, Pc98Label("pc98-more"));
        foreach (var span in Ultima2Pc98StatusSheet.Heading(labels, character, Pc98Label("pc98-player"))
                     .Concat(pages[Math.Min(pc98StatusPage, pages.Count - 1)]))
            canvas.Pc98Text(span.Text, span.Column, span.Row, span.Color);
        AddButton("Continue", () => Press(' '));
    }

    private void DrawPc98List(Ultima2DosSurfaceSession live, Ultima2SurfaceCommand command)
    {
        var character = live.Snapshot().Character;
        var (names, amount) = command switch
        {
            Ultima2SurfaceCommand.Ready => (labels.Weapons, (Func<int, int>)character.WeaponAmount),
            Ultima2SurfaceCommand.Wear => (labels.Armour, character.ArmourAmount),
            _ => (labels.Spells, character.SpellAmount)
        };
        canvas.Pc98Frame(commands: true);
        canvas.Pc98BarTitle(top: true, 16, 23, Pc98Label("pc98-equip"));
        var row = 5;
        for (var id = 0; id < names.Length; id++)
            if (id == 0 || amount(id) != 0)
                canvas.Pc98Text($"{id}) {names[id]}", 13, row++);
    }

    private void DrawPc98Hud(Ultima2DosSurfaceSession live)
    {
        if (pc98Dialogue is not null)
        {
            canvas.Pc98DialogueBox(pc98Dialogue);
            AddButton("Continue", () => Press(' '));
        }
        const int top = 20;
        var row = 0;
        foreach (var line in commandWindow.Lines)
        {
            for (var column = 0; column < commandWindow.Width; column++)
                if (line[column] == Ultima2CommandWindow.Arrow)
                    canvas.Pc98Arrow(column, top + row);
                else if (line[column] != ' ')
                    canvas.Pc98Text(line[column].ToString(), column, top + row, commandWindow.ColorAt(row, column));
            row++;
        }
        if (pc98Script.Count == 0 && turnDelay == TimeSpan.Zero && !IsPc98Asleep && live is { IsVictorious: false, PendingAutomaticSave: null } &&
            live.SharedPrompt != Ultima2SharedPrompt.Save && commandWindow.Column < commandWindow.Width)
            canvas.Pc98Cursor(commandWindow.Column, top + commandWindow.Row, pc98CursorFrame);

        string[] names;
        int[] values;
        int[] warnings;
        if (pc98Stars is not null && !pc98Dying &&
            (pc98Script.Count != 0 || live.Space is { Phase: not Ultima2SpacePhase.Landing }))
        {
            var (fuel, coordinates) = pc98SpaceCounters;
            names = pc98Art!.SpaceLabels;
            values = [fuel, coordinates.Xeno, coordinates.Yako, coordinates.Zabo];
            warnings = [Pc98LowFuel, 0, 0, 0];
        }
        else
        {
            names = pc98Art!.CounterLabels;
            // A launch that kills shows the living player's numbers until the flight is over.
            // An attack takes its toll once its marks are gone.
            if (pc98Script.Count == 0 && CurrentPc98Moment is null || pc98Dying)
                pc98Counters = [live.HitPoints, live.FoodHundredths / 100, live.Experience, live.Gold];
            values = pc98Counters;
            warnings = [Pc98LowCount, Pc98LowCount, 0, 0];
        }
        for (var index = 0; index < values.Length; index++)
        {
            canvas.Pc98Text(names[index], 31, 21 + index);
            canvas.Pc98Text($"{Math.Clamp(values[index], 0, 9999),4}", 36, 21 + index,
                values[index] < warnings[index] ? Pc98Red : Ultima2CommandWindow.White);
        }
    }
}
