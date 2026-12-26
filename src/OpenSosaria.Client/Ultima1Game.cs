using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1PreviewText;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1Game : ScaledGame
{
    private static readonly TimeSpan DosTick = TimeSpan.FromTicks(549_254);
    private static readonly OverworldAction[] Directions =
    [
        OverworldAction.North, OverworldAction.South, OverworldAction.West, OverworldAction.East
    ];

    private readonly Ultima1Startup startup;
    private readonly Ultima1DosArt art;
    private readonly Ultima1CharacterLabels labels;
    private readonly Ultima1SoundPlayer sound;
    private readonly List<Button> buttons = [];
    private readonly List<Button> pointerOnly = [];
    private Ultima1Canvas view = null!;
    private SpriteBatch sprites = null!;
    private Ultima1SurfaceClient? surface;
    private TimeSpan clockRemainder;
    private object? page;
    private int focus;
    private int columns = 1;
    private int scroll;
    private int scrollLimit;
    private int alphabetPage;
    private bool pad;
    private bool commandPicker;
    private bool dirty = true;
    private bool showAllocationCue;

    internal Ultima1Game(Ultima1Startup startup, Ultima1DosArt art,
        Func<Ultima1SoundCue, Ultima1SoundSample?>? presentationAudio = null, string? rosterDirectory = null) : base(Ultima1Canvas.Width, Ultima1Canvas.Height)
    {
        this.startup = startup;
        this.art = art;
        labels = startup.ReadCharacterLabels();
        sound = new(presentationAudio ?? new PcSpeaker(startup.ReadDosAudio()).GetSample);
        Window.Title = $"OpenSosaria | {Ui("GameTitle")}";
        if (rosterDirectory is not null)
            Autosaver = new(rosterDirectory, () => surface is { CanSaveCopy: true }, () =>
            {
                using var stream = new MemoryStream();
                surface!.Session.CaptureCharacter().WriteTo(stream);
                return WithMap(new() { [$"PLAYER{startup.Overworld!.Slot}.U1"] = stream.ToArray() },
                    Automap?.Copy(MapSlot, [surface.Session.AutomapOwner], surface.Session.Turns));
            });
        OfferAutomap(GameCatalog.Ultima1, startup.RosterDirectory);
        Window.TextInput += (_, input) =>
        {
            if (TakesTyping && EditingName && !char.IsControl(input.Character))
            {
                pad = false;
                Send(input.Character);
            }
        };
    }

    /// <summary>The player's DOS adapter font (<c>--adapter-font</c>); null keeps the stand-in face.</summary>
    internal DosAdapterFont? AdapterFont { get; init; }

    protected override void LoadContent()
    {
        view = new(GraphicsDevice, art) { AdapterFont = AdapterFont };
        sprites = new(GraphicsDevice);
    }

    private protected override void Advance(GameTime gameTime)
    {
        if (dirty)
            Refresh();
        controls.Poll(IsActive, HandleKey, HandleAction, Click);

        Pass(() => LetPass(gameTime.ElapsedGameTime));
        if (IsActive)
            Autosaver?.Pass(gameTime.ElapsedGameTime.TotalSeconds);

        if (dirty)
            Refresh();
        sound.Update();
        UpdateIigsMusic();
    }

    private void LetPass(TimeSpan elapsed)
    {
        clockRemainder += elapsed;
        var ticks = (int)(clockRemainder.Ticks / DosTick.Ticks);
        clockRemainder -= ticks * DosTick;
        if (IigsAttract)
            dirty |= AdvanceIigsAttract(elapsed);
        else if (surface is null)
        {
            var previous = startup.Stage;
            var hadPublisherCaption = startup.ShowsPublisherCaption;
            startup.AdvanceTitle(ticks);
            dirty |= previous != startup.Stage || hadPublisherCaption != startup.ShowsPublisherCaption;
            dirty |= AdvanceDosTitle();
        }
        else if (IsActive)
            dirty |= surface.Advance(ticks, elapsed) | AdvanceIigsAnimation(elapsed);
    }

    /// <summary>The attract panels are waited for, and what the surface client says.</summary>
    private protected override bool KeepsTime => !IsActive || (surface?.KeepsTime ?? startup.Stage >= Ultima1StartupStage.Menu);

    private void Play(Ultima1SoundCue cue) => sound.Play(cue, KeepsTime ? 1 : Pace);

    protected override void Draw(GameTime gameTime)
    {
        sprites.Begin(samplerState: SamplerState.PointClamp);
        view.Draw(sprites);
        sprites.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        sound.Dispose();
        DisposeIigsMusic();
        sprites?.Dispose();
        view?.Dispose();
        base.UnloadContent();
    }

    private Ultima1Session? mapped;
    /// <summary>The folder holds a map for each of the roster's characters.</summary>
    private string MapSlot => startup.Overworld!.Slot.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private protected override void Record()
    {
        if (Automap is null)
            return;
        if (surface?.Session is not { } session)
        {
            Automap.Close();
            return;
        }
        if (session != mapped || !Automap.IsRunning)
            Automap.Load(MapSlot, [session.AutomapOwner], session.Turns);
        mapped = session;
        session.Observe(Automap, art.Iigs?.Dungeon is null ? Ultima1Session.DosSight : Ultima1Session.VitesseSight);
    }

    private protected override AutomapArt CreateMapArt() => new Ultima1AutomapArt(art);

    private bool EditingName => startup.Creation?.Step == Ultima1CreationStep.Name;

    private bool HandleKey(Keys key)
    {
        if (key is Keys.LeftShift or Keys.RightShift or Keys.LeftControl or Keys.RightControl or
            Keys.LeftAlt or Keys.RightAlt or Keys.LeftWindows or Keys.RightWindows or Keys.CapsLock or Keys.NumLock)
            return true;
        if (controls.KeyboardBindings.TryGetValue(key, out var binding) && binding is StartupAction.Confirm or
            StartupAction.Erase or StartupAction.Exit or StartupAction.Previous or StartupAction.Next or
            StartupAction.Left or StartupAction.Right or StartupAction.Pass or StartupAction.ShopHistoryOlder or
            StartupAction.ShopHistoryNewer)
            return false;

        pad = false;
        commandPicker = false;
        if (!EditingName)
            Send(key switch
            {
                >= Keys.A and <= Keys.Z => (char)key,
                >= Keys.D0 and <= Keys.D9 => (char)key,
                >= Keys.NumPad0 and <= Keys.NumPad9 => (char)('0' + key - Keys.NumPad0),
                _ => '\0'
            });
        return true;
    }

    private void HandleAction(StartupAction action, bool gamepad)
    {
        dirty |= pad != gamepad;
        pad = gamepad;
        if (!gamepad)
            commandPicker = false;
        if (action is StartupAction.ShopHistoryOlder or StartupAction.ShopHistoryNewer)
        {
            Scroll(action == StartupAction.ShopHistoryOlder ? 1 : -1);
            return;
        }
        if (gamepad && action == StartupAction.Pause)
        {
            Scroll(-1);
            return;
        }
        if (startup.Stage < Ultima1StartupStage.Menu)
        {
            Send('\r');
            return;
        }
        if (surface?.Session.Mondain?.Stage == Ultima1MondainStage.Complete && action == StartupAction.Exit)
        {
            Exit();
            return;
        }
        if (surface is { UsesDirections: true } play)
        {
            if (gamepad && play.IsCommand && action == StartupAction.Options)
            {
                commandPicker = !commandPicker;
                focus = 0;
                dirty = true;
                return;
            }
            if (gamepad && commandPicker && action is StartupAction.Exit or StartupAction.Erase)
            {
                commandPicker = false;
                dirty = true;
                return;
            }
            if (!commandPicker && Direction(action) is { } direction)
            {
                Move(direction);
                return;
            }
            if (!commandPicker && gamepad && play.IsCommand && action is StartupAction.Confirm or StartupAction.Erase
                or StartupAction.Statistics or StartupAction.Attack)
            {
                Send(action switch
                {
                    StartupAction.Confirm when play.Session.Space is not null => 'v',
                    StartupAction.Confirm when play.Session.Mondain is not null => 'g',
                    StartupAction.Confirm when play.Session.AreaEntry is Ultima1DungeonEntry => 'k',
                    StartupAction.Confirm => 'e', StartupAction.Erase => ' ',
                    StartupAction.Statistics => 'z',
                    _ => play.Session.Space is null ? 'a' : 'f'
                });
                return;
            }
        }
        if (startup.Creation?.Step == Ultima1CreationStep.Attributes)
        {
            if (Direction(action) is { } direction)
                SendAllocation(direction);
            else if (action is StartupAction.Pass or StartupAction.Confirm)
                Send(' ');
            else if (action is StartupAction.Exit or StartupAction.Erase)
                Send('\x1b');
            return;
        }
        if (EditingName && !gamepad)
        {
            if (action is StartupAction.Erase or StartupAction.Left)
                Send('\b');
            if (action == StartupAction.Confirm)
                Send('\r');
            return;
        }
        if (Direction(action) is { } selection && (gamepad || surface is null))
        {
            Select(selection);
            return;
        }
        if (surface?.Session.Space is not null && Direction(action) is { } flightDirection)
        {
            Move(flightDirection);
            return;
        }
        switch (action)
        {
            case StartupAction.Confirm when gamepad || surface?.IsHandoff == true || (surface is null &&
                startup.Stage is not Ultima1StartupStage.LoadError):
                if (buttons.Count != 0)
                    buttons[focus].Activate();
                break;
            case StartupAction.Exit or StartupAction.Erase when gamepad:
                Send(EditingName && action == StartupAction.Erase ? '\b' : '\x1b');
                break;
            default:
                Send(action switch
                {
                    StartupAction.Confirm => '\r', StartupAction.Pass => ' ',
                    StartupAction.Exit => '\x1b', StartupAction.Erase => '\b', _ => '\0'
                });
                break;
        }
    }

    private void Send(char key)
    {
        dirty = true;
        if (surface is { } play)
        {
            commandPicker = false;
            IigsFlightInput(() => play.Input(key));
            if (play.Session.HasQuit)
            {
                Automap?.Save(MapSlot, [play.Session.AutomapOwner], play.Session.Turns);
                startup.ReturnAfterQuit();
                surface = null;
            }
            return;
        }

        if (startup.Stage == Ultima1StartupStage.SaveError && key == '\r' ||
            startup.Stage == Ultima1StartupStage.LoadError && key == ' ')
            showAllocationCue = false;
        if (IigsAttract)
        {
            EndIigsAttract();
            return;
        }
        var previous = startup.Creation?.Step;
        startup.Press(new ConsoleKeyInfo(key, key switch
        {
            '\r' => ConsoleKey.Enter, '\x1b' => ConsoleKey.Escape, '\b' => ConsoleKey.Backspace,
            ' ' => ConsoleKey.Spacebar, _ => 0
        }, false, false, false));
        if (startup.AllocationCue)
        {
            showAllocationCue = true;
            Play(Ultima1SoundCue.Allocation);
        }
        if (previous != startup.Creation?.Step)
        {
            showAllocationCue = false;
            alphabetPage = 0;
        }
        if (startup.Stage == Ultima1StartupStage.Overworld)
            surface = new(startup.StartSession(), Play)
            {
                DosPresentation = art.Iigs is null,
                FlightText = art.FlightText,
                IigsFlightText = art.Iigs?.FlightText,
                VitesseMusic = () => iigsMusicPlayback is { State: Microsoft.Xna.Framework.Audio.SoundState.Playing }
            };
    }

    private void Move(OverworldAction direction)
    {
        IigsFlightInput(() => surface!.Input('\0', direction));
        dirty = true;
    }

    private void SendAllocation(OverworldAction direction)
    {
        startup.Press(new ConsoleKeyInfo('\0', direction switch
        {
            OverworldAction.North => ConsoleKey.UpArrow, OverworldAction.South => ConsoleKey.DownArrow,
            OverworldAction.West => ConsoleKey.LeftArrow, _ => ConsoleKey.RightArrow
        }, false, false, false));
        showAllocationCue = false;
        dirty = true;
    }

    private void Click(Point point)
    {
        pad = false;
        foreach (var button in pointerOnly.Concat(buttons))
        {
            if (!button.Bounds.Contains(point))
                continue;
            button.Activate();
            dirty = true;
            return;
        }
    }

    private void Select(OverworldAction direction)
    {
        if (buttons.Count == 0)
            return;
        var step = direction switch
        {
            OverworldAction.North => -columns, OverworldAction.South => columns,
            OverworldAction.West => -1, _ => 1
        };
        focus = ((focus + step) % buttons.Count + buttons.Count) % buttons.Count;
        dirty = true;
    }

    private void Scroll(int direction)
    {
        scroll = Math.Clamp(scroll + direction, 0, scrollLimit);
        dirty = true;
    }

    private static OverworldAction? Direction(StartupAction action) => action switch
    {
        StartupAction.Previous => OverworldAction.North, StartupAction.Next => OverworldAction.South,
        StartupAction.Left => OverworldAction.West, StartupAction.Right => OverworldAction.East, _ => null
    };

    private sealed record Button(Rectangle Bounds, Action Activate);
}
