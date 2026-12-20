using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed class Ultima2Game : Game
{
    private enum Page { Banner, Menu, Demo, Creation, Play }
    private sealed record Button(string Label, Rectangle Bounds, Action Activate);

    private static readonly (char Key, Ultima2SurfaceCommand Command)[] Commands =
    [
        ('A', Ultima2SurfaceCommand.Attack), ('B', Ultima2SurfaceCommand.Board), ('C', Ultima2SurfaceCommand.Cast),
        ('D', Ultima2SurfaceCommand.Descend), ('E', Ultima2SurfaceCommand.Enter), ('F', Ultima2SurfaceCommand.Fire),
        ('G', Ultima2SurfaceCommand.Get), ('H', Ultima2SurfaceCommand.Hyperspace), ('I', Ultima2SurfaceCommand.Ignite),
        ('J', Ultima2SurfaceCommand.Jump), ('K', Ultima2SurfaceCommand.Climb), ('L', Ultima2SurfaceCommand.LaunchLand),
        ('M', Ultima2SurfaceCommand.Magic), ('N', Ultima2SurfaceCommand.Negate), ('O', Ultima2SurfaceCommand.Offer),
        ('P', Ultima2SurfaceCommand.PassLetter), ('Q', Ultima2SurfaceCommand.Quit), ('R', Ultima2SurfaceCommand.Ready),
        ('S', Ultima2SurfaceCommand.Steal), ('T', Ultima2SurfaceCommand.Transact), ('U', Ultima2SurfaceCommand.Unlock),
        ('V', Ultima2SurfaceCommand.View), ('W', Ultima2SurfaceCommand.Wear), ('X', Ultima2SurfaceCommand.Xit),
        ('Y', Ultima2SurfaceCommand.Yell), ('Z', Ultima2SurfaceCommand.Ztatus)
    ];
    private static readonly string?[] DemoPictures = ["PICOUT", "PICTWN", null, "PICDNG", "PICSPA", "PICMIN"];
    // [~] Provisional title interval until the title timing comparison.
    private static readonly TimeSpan DemoInterval = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan DirectionDeadline = TimeSpan.FromSeconds(5.44);
    private static readonly TimeSpan InteriorDeadline = TimeSpan.FromSeconds(7.30);
    // [~] The measured coast and northbound flight timings vary with the scene's redraw cost.
    private static readonly TimeSpan SurfaceDeadline = TimeSpan.FromSeconds(18.26);
    private static readonly TimeSpan FlightPollInterval = TimeSpan.FromMilliseconds(77);
    private static readonly TimeSpan StarPollInterval = TimeSpan.FromMilliseconds(23);
    private static readonly TimeSpan LandingPollInterval = TimeSpan.FromMilliseconds(93);
    private static readonly TimeSpan CollapseInterval = TimeSpan.FromMilliseconds(280);
    private static readonly TimeSpan TransitionCueInterval = TimeSpan.FromMilliseconds(1485);
    private static readonly TimeSpan ScrollInterval = TimeSpan.FromMilliseconds(100);
    private const int SurfaceIdleRedrawCount = 256;
    private const int DirectionPollCount = ushort.MaxValue + 1;
    private readonly Ultima2DosModule module;
    private readonly Ultima2DosSharedText labels;
    private readonly string saveDirectory;
    private readonly string savePath;
    private readonly StartupControls controls = new();
    private readonly List<Button> buttons = [];
    private readonly List<string> history = [];
    private Ultima2Canvas canvas = null!;
    private SpriteBatch sprites = null!;
    private Ultima2DosStartup? startup;
    private Ultima2CharacterCreation? creation;
    private Ultima2DosSurfaceSession? game;
    private IReadOnlyList<byte>? endingView;
    private Page page;
    private int demoIndex;
    private int focus;
    private int scroll;
    private int tilePhase;
    private int displayedTilePhase;
    private int idleRedraws;
    private bool padPicker;
    private bool dirty = true;
    private TimeSpan elapsed;
    private string? notice;

    internal Ultima2Game(Ultima2DosModule module, string saveDirectory)
    {
        this.module = module;
        labels = module.SharedText() ?? throw new InvalidDataException(
            "Re-import the Ultima II module to add the title and shared command text.");
        this.saveDirectory = saveDirectory;
        savePath = Path.Combine(saveDirectory, "PLAYER.U2.json");
        _ = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = Ultima2Canvas.Width,
            PreferredBackBufferHeight = Ultima2Canvas.Height
        };
        Window.Title = "OpenSosaria | Ultima II";
        IsMouseVisible = true;
        Window.TextInput += (_, input) =>
        {
            if (IsActive && EditingText && !char.IsControl(input.Character))
                Press(input.Character);
        };
    }

    private bool EditingText => creation?.Step == Ultima2CreationStep.Name ||
        game?.SharedPrompt == Ultima2SharedPrompt.Yell;

    protected override void LoadContent()
    {
        canvas = new(GraphicsDevice, module);
        sprites = new(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        if (dirty)
            Refresh();
        controls.Poll(IsActive, HandleKey, HandleAction, Click);
        if (IsActive)
        {
            elapsed += gameTime.ElapsedGameTime;
            Advance();
        }
        if (dirty)
            Refresh();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        sprites.Begin(samplerState: SamplerState.PointClamp);
        canvas.Draw(sprites);
        sprites.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        sprites?.Dispose();
        canvas?.Dispose();
        base.UnloadContent();
    }

    private void Advance()
    {
        if (page == Page.Banner && elapsed >= DemoInterval)
        {
            Show(Page.Menu);
            return;
        }
        if (page == Page.Demo && elapsed >= DemoInterval)
        {
            if (++demoIndex == DemoPictures.Length)
                Show(Page.Menu);
            else
                Changed();
            return;
        }
        if (game is null || game.IsDead || game.PendingAutomaticSave is not null)
            return;
        if (game.Ending is { } ending)
        {
            var interval = ending.Phase switch
            {
                Ultima2EndingPhase.Collapse when ending.RubbleBatches < Ultima2EndingFrame.CollapseBatchCount => CollapseInterval,
                Ultima2EndingPhase.Collapse => TimeSpan.Zero,
                Ultima2EndingPhase.StrangeForce => TransitionCueInterval * 2 + ScrollInterval,
                _ => ScrollInterval
            };
            if (elapsed < interval)
                return;
            var remainder = elapsed - interval;
            var frame = game.AdvanceEnding();
            endingView = frame.DisplayCodes ?? endingView;
            AddMessage(frame.Message);
            Changed();
            if (frame.Phase == ending.Phase)
                elapsed = remainder;
        }
        else if (game.IsFlying || game.Space is not null)
        {
            var flying = game.IsFlying;
            var spacePhase = game.Space?.Phase;
            var interval = flying ? FlightPollInterval : spacePhase == Ultima2SpacePhase.Landing
                ? LandingPollInterval : StarPollInterval;
            if (elapsed < interval)
                return;
            var remainder = elapsed - interval;
            var result = flying ? game.AdvanceFlight() : game.AdvanceSpace();
            Resolve(result, showResult: false);
            if (flying && game.IsFlying || spacePhase is not null && spacePhase == game.Space?.Phase)
                elapsed = remainder;
        }
        else if (game.SharedPrompt is null && game.EquipmentPrompt is null && game.MerchantPrompt is null &&
                 game.OfferPrompt is null && !game.IsVictorious && !game.IsFlying && game.Space is null)
        {
            if (game.WaitingForDirection && elapsed >= DirectionDeadline)
                Resolve(game.ExpireDirection());
            else if (!game.WaitingForDirection)
            {
                if (game.Interior is null)
                    AnimateSurfaceIdle();
                if (elapsed >= (game.Interior is null ? SurfaceDeadline : InteriorDeadline))
                    Resolve(game.Step(Ultima2SurfaceCommand.PassLetter), showResult: false);
            }
        }
    }

    private void AnimateSurfaceIdle()
    {
        var due = Math.Min(SurfaceIdleRedrawCount, (int)(elapsed / SurfaceDeadline * SurfaceIdleRedrawCount));
        var redraws = due - idleRedraws;
        if (redraws == 0)
            return;
        // The original redraws the current frame before rotating the image rows.
        displayedTilePhase = (tilePhase + redraws - 1) % Ultima2Canvas.AnimationPhases;
        tilePhase = (tilePhase + redraws) % Ultima2Canvas.AnimationPhases;
        idleRedraws = due;
        dirty = true;
    }

    private bool HandleKey(Keys key)
    {
        switch (key)
        {
            case Keys.Up: Move(Ultima2SurfaceCommand.North); break;
            case Keys.Down: Move(Ultima2SurfaceCommand.South); break;
            case Keys.Left: Move(Ultima2SurfaceCommand.West); break;
            case Keys.Right: Move(Ultima2SurfaceCommand.East); break;
            case Keys.PageUp: Scroll(1); break;
            case Keys.PageDown: Scroll(-1); break;
            case Keys.Enter: Press('\r'); break;
            case Keys.Back: Press('\b'); break;
            case Keys.Escape: Press('\x1b'); break;
            case Keys.Space when !EditingText: Press(' '); break;
            case >= Keys.A and <= Keys.Z when !EditingText: Press((char)key); break;
            case >= Keys.D0 and <= Keys.D9 when !EditingText: Press((char)key); break;
            case >= Keys.NumPad0 and <= Keys.NumPad9 when !EditingText: Press((char)('0' + key - Keys.NumPad0)); break;
            default:
                if (game?.SharedPrompt is Ultima2SharedPrompt.View or Ultima2SharedPrompt.Status ||
                    game?.Space?.Phase == Ultima2SpacePhase.Landing)
                    Press(' ');
                break;
        }
        return true;
    }

    private void HandleAction(StartupAction action, bool isPad)
    {
        if (!isPad)
            return;
        if (action == StartupAction.Options)
        {
            padPicker = !padPicker;
            dirty = true;
            return;
        }
        if (action == StartupAction.ShopHistoryOlder)
        {
            Scroll(1);
            return;
        }
        if (action == StartupAction.Attack && game is not null && !padPicker)
        {
            Command(Ultima2SurfaceCommand.Attack);
            return;
        }
        if (action is StartupAction.Previous or StartupAction.Next or StartupAction.Left or StartupAction.Right)
        {
            if (page == Page.Play && game is { IsDead: false, IsVictorious: false } && !padPicker &&
                !HasPrompt)
                Move(action switch
                {
                    StartupAction.Previous => Ultima2SurfaceCommand.North,
                    StartupAction.Next => Ultima2SurfaceCommand.South,
                    StartupAction.Left => Ultima2SurfaceCommand.West,
                    _ => Ultima2SurfaceCommand.East
                });
            else if (buttons.Count != 0)
            {
                focus = (focus + (action is StartupAction.Previous or StartupAction.Left ? -1 : 1) + buttons.Count) % buttons.Count;
                dirty = true;
            }
            return;
        }
        if (action == StartupAction.Confirm)
        {
            if (page != Page.Play || padPicker || HasPrompt || game is { IsDead: true } or { IsVictorious: true })
                ActivateFocused();
            else
                Press(' ');
        }
        else if (action == StartupAction.Erase)
        {
            if (EditingText)
                Press('\b');
            else
            {
                padPicker = false;
                dirty = true;
            }
        }
        else if (action == StartupAction.Statistics)
            Press('Z');
        else if (action == StartupAction.Pause)
            Press(' ');
        else if (action == StartupAction.Exit)
            Press('\x1b');
    }

    private bool HasPrompt => game is not null &&
        (game.PendingAutomaticSave is not null || game.SharedPrompt is not null ||
         game.MerchantPrompt is not null || game.OfferPrompt is not null ||
         game.EquipmentPrompt is not null || game.Space?.Phase == Ultima2SpacePhase.HyperspaceInput);

    private void Click(Point point)
    {
        var index = buttons.FindIndex(button => button.Bounds.Contains(point));
        if (index < 0)
            return;
        focus = index;
        ActivateFocused();
    }

    private void ActivateFocused()
    {
        if (buttons.Count > 0)
            buttons[Math.Clamp(focus, 0, buttons.Count - 1)].Activate();
    }

    private void Move(Ultima2SurfaceCommand direction)
    {
        if (page == Page.Play && game is not null)
        {
            if (game.SharedPrompt is Ultima2SharedPrompt.Status or Ultima2SharedPrompt.View ||
                game.Space?.Phase == Ultima2SpacePhase.Landing)
                Press(' ');
            else
                Command(direction);
        }
    }

    private void Press(char key)
    {
        if (page == Page.Play && game?.WaitingForDirection == true)
            return;
        notice = null;
        if (key is >= 'a' and <= 'z')
            key = char.ToUpperInvariant(key);
        switch (page)
        {
            case Page.Banner:
                Show(Page.Menu);
                break;
            case Page.Menu:
                if (key == 'D')
                {
                    demoIndex = 0;
                    Show(Page.Demo);
                }
                else if (key == 'C')
                    BeginCreation();
                else if (key == 'P')
                    BeginPlay();
                else if (key == '\x1b')
                    Exit();
                break;
            case Page.Demo:
                if (key == '\x1b')
                    Show(Page.Menu);
                else if (++demoIndex == DemoPictures.Length)
                    Show(Page.Menu);
                break;
            case Page.Creation:
                if (key == '\x1b')
                {
                    creation = null;
                    Show(Page.Menu);
                    break;
                }
                creation!.Press(key);
                if (creation.Step == Ultima2CreationStep.Complete)
                    SaveCharacter();
                break;
            case Page.Play:
                PlayKey(key);
                break;
        }
        Changed();
    }

    private void PlayKey(char key)
    {
        if (game is null)
            return;
        if (game.PendingAutomaticSave is not null)
        {
            SaveAutomatic();
            return;
        }
        if (game.IsDead || game.IsVictorious)
        {
            if (key is '\r' or '\x1b')
                Show(Page.Menu);
            return;
        }
        if (game.SharedPrompt == Ultima2SharedPrompt.Save)
        {
            SaveGame();
            return;
        }
        if (game.SharedPrompt is not null)
        {
            var result = game.PressSharedKey(key);
            if (result != Ultima2SurfaceResult.AwaitingSharedInput)
                Resolve(result);
            return;
        }
        if (game.Space?.Phase is Ultima2SpacePhase.HyperspaceInput or Ultima2SpacePhase.Landing)
        {
            Resolve(game.PressSpaceKey(key));
            return;
        }
        if (game.MerchantPrompt is not null)
        {
            Resolve(game.PressMerchantKey(key));
            return;
        }
        if (game.EquipmentPrompt is not null)
        {
            Resolve(game.PressEquipmentKey(key));
            return;
        }
        if (game.OfferPrompt is not null)
        {
            Resolve(game.PressOfferKey(key));
            return;
        }
        if (key == ' ')
            Command(Ultima2SurfaceCommand.Pass);
        else if (key is >= 'A' and <= 'Z')
            Command(Commands[key - 'A'].Command);
        else if (game.Space is not null)
            Resolve(game.PressSpaceKey(key));
    }

    private void Command(Ultima2SurfaceCommand command)
    {
        if (game is null || game.IsDead || game.IsVictorious || HasPrompt)
            return;
        ushort emptyDirectionPolls = 0;
        if (game.WaitingForDirection)
        {
            if (command is not (Ultima2SurfaceCommand.North or Ultima2SurfaceCommand.South or
                Ultima2SurfaceCommand.East or Ultima2SurfaceCommand.West))
                return;
            emptyDirectionPolls = (ushort)Math.Clamp((int)(elapsed / DirectionDeadline * DirectionPollCount),
                0, ushort.MaxValue);
        }
        padPicker = false;
        Resolve(game.Step(command, emptyDirectionPolls));
    }

    private void Resolve(Ultima2SurfaceResult result, bool showResult = true)
    {
        if (game is null)
            return;
        if (game.LastDialogue is { Length: > 0 } dialogue && game.SharedPrompt != Ultima2SharedPrompt.Yell)
            AddMessage(dialogue);
        else if (showResult && result is not (Ultima2SurfaceResult.AwaitingSharedInput or Ultima2SurfaceResult.AwaitingSave))
            AddMessage(result.ToString());
        if (result == Ultima2SurfaceResult.AwaitingSave)
            SaveGame();
        if (game.PendingAutomaticSave is not null)
            SaveAutomatic();
        if (!game.WaitingForDirection && !HasPrompt)
            displayedTilePhase = tilePhase;
        if (showResult)
            focus = 0;
        Changed();
    }

    private void BeginCreation()
    {
        if (File.Exists(savePath))
        {
            notice = "This Player Disk already has a character.";
            return;
        }
        try
        {
            startup = new(module);
            creation = startup.BeginCreation();
            Show(Page.Creation);
        }
        catch (InvalidOperationException exception)
        {
            notice = exception.Message;
        }
    }

    private void SaveCharacter()
    {
        var character = startup!.SaveCharacter();
        try
        {
            WriteSave(Ultima2DosCampaignSave.FromPlayer(character), replace: false);
            creation = null;
            Show(Page.Menu);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            notice = exception.Message;
            creation = null;
            Show(Page.Menu);
        }
    }

    private void BeginPlay()
    {
        try
        {
            Ultima2DosStart start;
            if (File.Exists(savePath))
            {
                using var stream = File.OpenRead(savePath);
                start = Ultima2DosCampaignSave.Read(stream).Open(module);
            }
            else
                start = new Ultima2DosStartup(module).Play();
            game = start.BeginSurface(unchecked((byte)Environment.TickCount));
            history.Clear();
            endingView = null;
            tilePhase = displayedTilePhase = 0;
            Show(Page.Play);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
            InvalidDataException or InvalidOperationException or System.Text.Json.JsonException)
        {
            notice = exception.Message;
        }
    }

    private void SaveGame()
    {
        try
        {
            WriteSave(game!.CaptureSave(), replace: true);
            var result = game.CompleteSave();
            AddMessage(result.ToString());
            notice = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            notice = exception.Message;
        }
        Changed();
    }

    private void SaveAutomatic()
    {
        if (game?.PendingAutomaticSave is not { } save)
            return;
        try
        {
            WriteSave(save, replace: true);
            game.CompleteAutomaticSave();
            notice = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            notice = exception.Message;
        }
        Changed();
    }

    private void WriteSave(Ultima2DosCampaignSave save, bool replace)
    {
        Directory.CreateDirectory(saveDirectory);
        var temporary = Path.Combine(saveDirectory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                save.Write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, savePath, overwrite: replace);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private void Show(Page next)
    {
        page = next;
        if (next != Page.Play)
            game = null;
        focus = scroll = 0;
        padPicker = false;
        Changed();
    }

    private void Changed()
    {
        elapsed = TimeSpan.Zero;
        idleRedraws = 0;
        dirty = true;
    }

    private void AddMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        history.AddRange(PreviewTextGrid.Wrap(message.Replace("\r\n", "\n").Replace('\r', '\n'), 64));
        scroll = 0;
    }

    private void Scroll(int direction)
    {
        var limit = game?.SharedPrompt == Ultima2SharedPrompt.Status
            ? Math.Max(0, game.StatusLines().Count - 32)
            : game?.SharedPrompt == Ultima2SharedPrompt.Yell
            ? Math.Max(0, PreviewTextGrid.Wrap((game.LastDialogue ?? "").Replace('\r', '\n'), 64).Count() - 14)
            : Math.Max(0, history.Count - 14);
        scroll = Math.Clamp(scroll + direction, 0, limit);
        dirty = true;
    }

    private void Refresh()
    {
        canvas.Clear();
        buttons.Clear();
        switch (page)
        {
            case Page.Banner:
                canvas.Picture("PICDRA");
                AddButton("Continue", () => Press('\r'));
                break;
            case Page.Menu:
                DrawMenu();
                break;
            case Page.Demo:
                if (DemoPictures[demoIndex] is { } picture)
                    canvas.Picture(picture);
                canvas.Text(labels.Startup[$"Demo{demoIndex + 1}a"].Trim(), 16, 410);
                canvas.Text(labels.Startup[$"Demo{demoIndex + 1}b"].Trim(), 16, 434);
                AddButton("Next", () => Press(' '));
                AddButton("Menu", () => Press('\x1b'));
                break;
            case Page.Creation:
                DrawCreation();
                break;
            case Page.Play:
                DrawPlay();
                break;
        }
        if (notice is not null)
            DrawLines(PreviewTextGrid.Wrap(notice, 64), 8, 638);
        focus = Math.Clamp(focus, 0, Math.Max(0, buttons.Count - 1));
        for (var index = 0; index < buttons.Count; index++)
            canvas.Button(buttons[index].Label, buttons[index].Bounds, index == focus && (padPicker || page != Page.Play || HasPrompt));
        canvas.Commit();
        dirty = false;
    }

    private void DrawMenu()
    {
        DrawLines(new[] { "Title", "Title1", "Title2", "Title3", "Copyright", "Publisher", "", "Type",
                "Demo", "Play", "Create", "Choice" }.Select(key => key.Length == 0 ? "" : labels.Startup[key]),
            96, 60, 26);
        AddButton("D  Demo", () => Press('D'));
        AddButton("P  Play", () => Press('P'));
        AddButton("C  Create", () => Press('C'));
        AddButton("Exit", Exit);
    }

    private void DrawCreation()
    {
        var current = creation!;
        canvas.Text(labels.Startup["Generation"].Trim(), 16, 20);
        canvas.Text(labels.Startup["Points"].Trim() + current.PointsRemaining, 16, 48);
        for (var index = 0; index < current.Attributes.Count; index++)
            canvas.Text(labels.Attributes[index].PadRight(16) + current.Attributes[index].ToString("D2"),
                16, 90 + index * 24);
        canvas.Text($"Race: {labels.Races[current.RaceIndex]}", 16, 244);
        canvas.Text($"Profession: {labels.Professions[current.ProfessionIndex]}", 16, 270);
        canvas.Text($"Sex: {current.Sex}", 16, 296);
        canvas.Text($"Name: {current.Name}", 16, 322);
        canvas.Text(current.Step == Ultima2CreationStep.Attributes ? labels.Attributes[(int)current.SelectedAttribute] :
            current.Step.ToString(), 16, 368);
        if (current.AllocationRejected)
            canvas.Text("Allocate at least ten points to each attribute.", 16, 396);
        switch (current.Step)
        {
            case Ultima2CreationStep.Attributes: Digits(); break;
            case Ultima2CreationStep.Race: Choices(labels.Races); break;
            case Ultima2CreationStep.Profession: Choices(labels.Professions); break;
            case Ultima2CreationStep.Sex:
                AddButton(labels.Status["Male"], () => Press('M'));
                AddButton(labels.Status["Female"], () => Press('F'));
                break;
            case Ultima2CreationStep.Name: TextKeys(); break;
            case Ultima2CreationStep.Confirm: YesNo(); break;
        }
        AddButton("Menu", () => Press('\x1b'));
    }

    private void DrawPlay()
    {
        var live = game!;
        if (live.SharedPrompt == Ultima2SharedPrompt.Status)
        {
            var lines = live.StatusLines();
            DrawLines(lines.Skip(Math.Min(scroll, Math.Max(0, lines.Count - 32))).Take(32), 8, 8);
            AddButton("Continue", () => Press(' '));
            AddButton("Scroll down", () => Scroll(1));
            AddButton("Scroll up", () => Scroll(-1));
            return;
        }
        if (live.SharedPrompt == Ultima2SharedPrompt.View)
        {
            canvas.Map(live.Snapshot().Map);
            AddButton("Continue", () => Press(' '));
        }
        else if (live.IsVictorious && endingView is not null)
            canvas.Surface(endingView, displayedTilePhase);
        else if (live.Space is { Phase: not Ultima2SpacePhase.Landing })
            canvas.Starfield(live.SpacePixels);
        else if (live.Interior is { } interior)
            canvas.Interior(live.Snapshot(), interior);
        else
            canvas.Surface(live.SurfaceView(), displayedTilePhase);

        canvas.Text($"H.P. {live.HitPoints:D4}   FOOD {live.FoodHundredths / 100:D4}   " +
            $"EXP. {live.Experience:D4}   GOLD {live.Gold:D4}", 8, 330);
        if (live.Interior is { } state)
            canvas.Text($"{live.Area}   Floor {state.Floor:D2}   {state.Facing}", 8, 350);
        else if (live.Space is { } space)
            canvas.Text($"{space.Coordinates.Xeno},{space.Coordinates.Yako},{space.Coordinates.Zabo}   Fuel {space.Fuel:D2}", 8, 350);
        else
            canvas.Text($"{live.Area}   {live.Position.X:D2},{live.Position.Y:D2}", 8, 350);
        var messages = history.Take(Math.Max(0, history.Count - scroll)).TakeLast(14);
        if (live.SharedPrompt == Ultima2SharedPrompt.Yell)
        {
            var yell = PreviewTextGrid.Wrap((live.LastDialogue ?? "").Replace('\r', '\n'), 64).ToArray();
            messages = yell.Take(Math.Max(0, yell.Length - scroll)).TakeLast(14);
        }
        DrawLines(messages, 8, 376);
        if (live.PendingAutomaticSave is not null)
            AddButton("Retry save", SaveAutomatic);
        else if (live.IsDead || live.IsVictorious)
        {
            if (live.IsDead)
                canvas.Text("The player has died.", 8, 616);
            AddButton("Menu", () => Press('\r'));
        }
        else if (live.SharedPrompt == Ultima2SharedPrompt.Save)
            AddButton("Retry save", SaveGame);
        else if (live.SharedPrompt == Ultima2SharedPrompt.Yell)
            TextKeys();
        else if (live.SharedPrompt == Ultima2SharedPrompt.View)
        {
            // The full map's acknowledgement is already available above.
        }
        else if (live.Space?.Phase == Ultima2SpacePhase.Landing)
            AddButton("Touch down", () => Press(' '));
        else if (live.Space?.Phase == Ultima2SpacePhase.HyperspaceInput ||
                 live.EquipmentPrompt is not null || live.OfferPrompt is not null ||
                 live.MerchantPrompt is { Input: not Ultima2MerchantInput.Confirmation })
            Digits();
        else if (live.MerchantPrompt is not null)
            YesNo();
        else
        {
            AddButton("↑  North / Forward", () => Move(Ultima2SurfaceCommand.North));
            AddButton("↓  South / Retreat", () => Move(Ultima2SurfaceCommand.South));
            AddButton("←  West / Left", () => Move(Ultima2SurfaceCommand.West));
            AddButton("→  East / Right", () => Move(Ultima2SurfaceCommand.East));
            if (!live.WaitingForDirection)
            {
                AddButton("Space  Pass", () => Press(' '));
                foreach (var (key, command) in Commands)
                    AddButton($"{key}  {CommandLabel(command)}", () => Press(key));
            }
        }
        AddButton("Older", () => Scroll(1));
        AddButton("Newer", () => Scroll(-1));
    }

    private void DrawLines(IEnumerable<string> lines, int x, int y, int spacing = Ultima2Canvas.RowHeight)
    {
        foreach (var line in lines)
        {
            canvas.Text(line, x, y);
            y += spacing;
        }
    }

    private void AddButton(string text, Action activate)
    {
        var column = buttons.Count % 2;
        var row = buttons.Count / 2;
        buttons.Add(new(text, new Rectangle(652 + column * 216, 8 + row * 32, 208, 29), activate));
    }

    private void Digits()
    {
        foreach (var key in "1234567890")
            AddButton(key.ToString(), () => Press(key));
    }

    private static string CommandLabel(Ultima2SurfaceCommand command) => command switch
    {
        Ultima2SurfaceCommand.PassLetter => "Pass",
        Ultima2SurfaceCommand.LaunchLand => "Launch / Land",
        _ => command.ToString()
    };

    private void Choices(string[] options)
    {
        for (var index = 0; index < options.Length; index++)
        {
            var key = (char)('1' + index);
            AddButton($"{key}  {options[index]}", () => Press(key));
        }
    }

    private void YesNo()
    {
        AddButton("Y  Yes", () => Press('Y'));
        AddButton("N  No", () => Press('N'));
    }

    private void TextKeys()
    {
        foreach (var key in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
            AddButton(key.ToString(), () => Press(key));
        AddButton("Space", () => Press(' '));
        AddButton("Erase", () => Press('\b'));
        AddButton("Enter", () => Press('\r'));
    }
}
