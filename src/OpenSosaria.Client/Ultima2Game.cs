using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed class Ultima2Game : Game
{
    private static readonly System.Resources.ResourceManager CommandText =
        new("OpenSosaria.Client.CommandHudText", typeof(Ultima2Game).Assembly);
    private enum Page { Presents, Credits, Banner, Menu, Demo, Creation, Play }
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
    private static readonly (string Picture, int Caption, int SecondColumn)[] DemoScenes =
        [("PICOUT", 1, 0), ("PICTWN", 2, 2), ("PICDNG", 4, 1), ("PICSPA", 5, 1), ("PICMIN", 6, 8)];
    private static readonly TimeSpan PresentsInterval = TimeSpan.FromMilliseconds(3640);
    private static readonly TimeSpan CreditsInterval = TimeSpan.FromMilliseconds(3695);
    private static readonly TimeSpan DragonInterval = TimeSpan.FromMilliseconds(4910);
    private static readonly TimeSpan DemoInterval = TimeSpan.FromMilliseconds(3893);
    private static readonly TimeSpan DirectionDeadline = TimeSpan.FromSeconds(5.44);
    private static readonly TimeSpan InteriorDeadline = TimeSpan.FromSeconds(7.30);
    private static readonly TimeSpan StarPollInterval = TimeSpan.FromMilliseconds(23);
    private static readonly TimeSpan CollapseInterval = TimeSpan.FromMilliseconds(280);
    private static readonly TimeSpan TransitionCueInterval = TimeSpan.FromMilliseconds(1485);
    private static readonly TimeSpan FirstScrollInterval = TimeSpan.FromMilliseconds(100);
    private const int SurfaceIdleRedrawCount = 64;
    private const int SurfaceMapLastCoordinate = 63;
    private const int DirectionPollCount = ushort.MaxValue + 1;
    private readonly Ultima2DosModule module;
    private readonly Ultima2DosSharedText labels;
    private readonly string saveDirectory;
    private readonly string savePath;
    private readonly StartupControls controls = new();
    private readonly List<Button> buttons = [];
    private readonly List<string> history = [];
    private readonly List<string> commandHistory = [];
    private readonly Ultima2Speaker speaker = new();
    private Ultima2Canvas canvas = null!;
    private SpriteBatch sprites = null!;
    private Ultima2DosStartup? startup;
    private Ultima2CharacterCreation? creation;
    private Ultima2DosSurfaceSession? game;
    private IReadOnlyList<byte>? endingView;
    private IReadOnlyList<byte>? previousSurfaceView;
    private TimeSpan movingRedrawInterval;
    private IReadOnlyList<Ultima2WarpFrame> warpFrames = [];
    private int warpFrame;
    private bool warpStarted;
    private string? warpMessage;
    private Page page;
    private int demoIndex;
    private bool demoLoop;
    private bool titleEscape;
    private int focus;
    private int scroll;
    private int tilePhase;
    private int displayedTilePhase;
    private int idleRedraws;
    private TimeSpan? surfaceRedrawInterval;
    private bool padPicker;
    private bool dirty = true;
    private TimeSpan elapsed;
    private string? notice;
    internal DosAdapterFont? AdapterFont { get; init; }

    internal Ultima2Game(Ultima2DosModule module, string saveDirectory)
    {
        this.module = module;
        labels = module.SharedText() ?? throw new InvalidDataException(
            "Re-import the Ultima II module to add the title and shared command text.");
        page = labels.HasTitleCards ? Page.Presents : Page.Banner;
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
        canvas = new(GraphicsDevice, module) { AdapterFont = AdapterFont };
        sprites = new(GraphicsDevice);
        PlayTitleCue();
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
        speaker.Dispose();
        base.UnloadContent();
    }

    private void Advance()
    {
        if (page == Page.Presents && elapsed >= PresentsInterval)
        {
            Show(titleEscape ? Page.Menu : Page.Credits);
            return;
        }
        if (page == Page.Credits && elapsed >= CreditsInterval)
        {
            Show(titleEscape ? Page.Menu : Page.Banner);
            return;
        }
        if (page == Page.Banner && elapsed >= DragonInterval)
        {
            Show(demoLoop && !titleEscape ? Page.Demo : Page.Menu);
            return;
        }
        if (page == Page.Demo && elapsed >= DemoInterval)
        {
            if (++demoIndex == DemoScenes.Length)
            {
                demoIndex = 0;
                Show(labels.HasTitleCards ? Page.Presents : Page.Banner);
            }
            else
                Changed();
            return;
        }
        if (game is null || game.PendingAutomaticSave is not null)
            return;
        if (warpFrames.Count != 0)
        {
            AdvanceWarp();
            return;
        }
        if (game.IsDead)
            return;
        if (game.Ending is { } ending)
        {
            var interval = ending.Phase switch
            {
                Ultima2EndingPhase.Collapse when ending.RubbleBatches < Ultima2EndingFrame.CollapseBatchCount => CollapseInterval,
                Ultima2EndingPhase.Collapse => TimeSpan.Zero,
                Ultima2EndingPhase.StrangeForce => TransitionCueInterval * 2 + FirstScrollInterval,
                _ => movingRedrawInterval
            };
            if (elapsed < interval)
                return;
            var remainder = elapsed - interval;
            var frame = game.AdvanceEnding();
            if (frame.Phase == Ultima2EndingPhase.WorldScroll && frame.DisplayCodes is { } view)
                movingRedrawInterval = MovingRedrawInterval(endingView, view, Motion.Flyover, Ultima2EarthArea.Surface, frame.Center);
            endingView = frame.DisplayCodes ?? endingView;
            AddMessage(frame.Message);
            if (frame.Phase == Ultima2EndingPhase.Collapse && frame.RubbleBatches < Ultima2EndingFrame.CollapseBatchCount)
                speaker.Play(Ultima2SpeakerCue.Rubble);
            else if (frame.Phase == Ultima2EndingPhase.StrangeForce)
                speaker.Play(Ultima2SpeakerCue.StrangeForce);
            Changed();
            if (frame.Phase == ending.Phase)
                elapsed = remainder;
        }
        else if (game.IsFlying || game.Space is not null)
        {
            var flying = game.IsFlying;
            var spacePhase = game.Space?.Phase;
            var interval = flying || spacePhase == Ultima2SpacePhase.Landing ? movingRedrawInterval : StarPollInterval;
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
                var deadline = InteriorDeadline;
                if (game.Interior is null)
                {
                    surfaceRedrawInterval ??= SurfaceRedrawInterval(game.SurfaceView(), game.Area, game.Position);
                    AnimateSurfaceIdle(surfaceRedrawInterval.Value);
                    deadline = surfaceRedrawInterval.Value * SurfaceIdleRedrawCount;
                }
                if (elapsed >= deadline)
                    Resolve(game.Step(Ultima2SurfaceCommand.PassLetter), showResult: false);
            }
        }
    }

    internal static TimeSpan SurfaceRedrawInterval(IReadOnlyList<byte> view, Ultima2EarthArea area, (int X, int Y) position)
    {
        // IBM 5150 measurements include 256 empty BIOS polls and the redraw/row rotation.
        // Only the two animated pictures are copied again when the camera is stationary.
        var animatedTiles = view.Count(code => code is Ultima2Canvas.WaterDisplayCode or Ultima2Canvas.FieldDisplayCode);
        return TimeSpan.FromMilliseconds(44.15 + SettlementRedrawAdjustment(area, position) + 0.4294 * animatedTiles);
    }

    internal enum Motion { Plane, Landing, Flyover }

    internal static TimeSpan MovingRedrawInterval(IReadOnlyList<byte>? previous, IReadOnlyList<byte> view, Motion motion,
        Ultima2EarthArea area, (int X, int Y) position)
    {
        var copiedTiles = 0;
        var cachedWater = 0;
        for (var index = 0; index < view.Count; index++)
        {
            var code = view[index];
            if (previous is null || previous[index] != code || code == Ultima2Canvas.FieldDisplayCode ||
                code == Ultima2Canvas.WaterDisplayCode && motion != Motion.Plane)
                copiedTiles++;
            else if (code == Ultima2Canvas.WaterDisplayCode)
                cachedWater++;
        }
        var milliseconds = motion switch
        {
            Motion.Plane => 31.62,
            Motion.Landing => 21.78,
            _ => 21.73
        };
        return TimeSpan.FromMilliseconds(milliseconds + 0.4294 * copiedTiles + 0.0031 * cachedWater +
            SettlementRedrawAdjustment(area, position));
    }

    private static double SettlementRedrawAdjustment(Ultima2EarthArea area, (int X, int Y) position)
    {
        if (area == Ultima2EarthArea.Surface)
            return 0;
        const int left = Ultima2EndingFrame.ViewWidth / 2 - 1;
        const int top = Ultima2EndingFrame.ViewHeight / 2;
        var width = Ultima2EndingFrame.ViewWidth - Math.Max(0, left - position.X) -
            Math.Max(0, position.X + left + 1 - SurfaceMapLastCoordinate);
        var height = Ultima2EndingFrame.ViewHeight - Math.Max(0, top - position.Y) -
            Math.Max(0, position.Y + top - 1 - SurfaceMapLastCoordinate);
        var outOfMap = Ultima2EndingFrame.ViewWidth * Ultima2EndingFrame.ViewHeight - width * height;
        return 0.85 - 0.0344 * outOfMap;
    }

    private void AnimateSurfaceIdle(TimeSpan interval)
    {
        var due = Math.Min(SurfaceIdleRedrawCount, (int)(elapsed / interval));
        var redraws = due - idleRedraws;
        if (redraws == 0)
            return;
        // The original redraws the current frame before rotating the image rows.
        displayedTilePhase = (tilePhase + redraws - 1) % Ultima2Canvas.AnimationPhases;
        tilePhase = (tilePhase + redraws) % Ultima2Canvas.AnimationPhases;
        idleRedraws = due;
        dirty = true;
    }

    private void AdvanceWarp()
    {
        if (!warpStarted)
        {
            speaker.PlayWarp(warpFrames);
            warpStarted = true;
            elapsed = TimeSpan.Zero;
            dirty = true;
            return;
        }
        while (warpFrame < warpFrames.Count)
        {
            var interval = Ultima2Speaker.WarpFrameInterval(warpFrames[warpFrame]);
            if (elapsed < interval)
                return;
            elapsed -= interval;
            warpFrame++;
            dirty = true;
        }
        warpFrames = [];
        warpStarted = false;
        AddMessage(warpMessage);
        warpMessage = null;
        if (game!.IsDead)
            speaker.StopSpace();
        Changed();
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
        if (warpFrames.Count != 0 && game?.PendingAutomaticSave is null)
            return;
        notice = null;
        if (key is >= 'a' and <= 'z')
            key = char.ToUpperInvariant(key);
        switch (page)
        {
            case Page.Presents:
            case Page.Credits:
            case Page.Banner:
                if (key == '\x1b')
                    titleEscape = true;
                return;
            case Page.Menu:
                if (key == 'D')
                {
                    demoIndex = 0;
                    demoLoop = true;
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
                return;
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
        if (game is null || game.IsDead || game.IsVictorious || HasPrompt || warpFrames.Count != 0)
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
        var animation = game.TakeWarpFrames();
        if (animation.Count != 0)
        {
            warpFrames = animation;
            warpFrame = 0;
            warpStarted = false;
            warpMessage = game.LastDialogue;
        }
        else if (game.LastDialogue is { Length: > 0 } dialogue && game.SharedPrompt != Ultima2SharedPrompt.Yell)
            AddMessage(dialogue);
        else if (result == Ultima2SurfaceResult.StoleHorse)
            AddMessage(CommandText.GetString("stole-horse"));
        else if (showResult && result is not (Ultima2SurfaceResult.AwaitingSharedInput or Ultima2SurfaceResult.AwaitingSave))
            AddMessage(result.ToString());
        if (result == Ultima2SurfaceResult.AwaitingSave)
            SaveGame();
        if (game.PendingAutomaticSave is not null)
            SaveAutomatic();
        if (game.Interior is null && (game.Space is null || game.Space.Phase == Ultima2SpacePhase.Landing))
        {
            var view = game.SurfaceView();
            if (game.IsFlying || game.Space?.Phase == Ultima2SpacePhase.Landing)
                movingRedrawInterval = MovingRedrawInterval(previousSurfaceView, view,
                    game.IsFlying ? Motion.Plane : Motion.Landing, game.Area, game.Position);
            previousSurfaceView = view;
        }
        else
            previousSurfaceView = null;
        if (result == Ultima2SurfaceResult.Victorious)
            speaker.Play(Ultima2SpeakerCue.Rubble);
        else if (game.IsFlying)
            speaker.Play(Ultima2SpeakerCue.Plane);
        else if (warpFrames.Count == 0 && !game.IsDead && game.Space is { Phase: not Ultima2SpacePhase.Landing })
            speaker.PlaySpaceFrame(game.SpaceSpeakerDivisors);
        else
        {
            speaker.StopSpace();
            speaker.PlayEffects(game.TakeSoundCues());
        }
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
            previousSurfaceView = game.SurfaceView();
            history.Clear();
            commandHistory.Clear();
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
        titleEscape = false;
        if (next == Page.Menu)
            demoLoop = false;
        if (next != Page.Play)
        {
            game = null;
            warpFrames = [];
            warpMessage = null;
            warpStarted = false;
        }
        focus = scroll = 0;
        padPicker = false;
        Changed();
        PlayTitleCue();
    }

    private void PlayTitleCue()
    {
        switch (page)
        {
            case Page.Presents: speaker.Play(Ultima2SpeakerCue.Presents); break;
            case Page.Credits: speaker.Play(Ultima2SpeakerCue.Credits); break;
            case Page.Banner: speaker.Play(Ultima2SpeakerCue.Dragon); break;
            default: speaker.Stop(); break;
        }
    }

    private void Changed()
    {
        elapsed = TimeSpan.Zero;
        idleRedraws = 0;
        surfaceRedrawInterval = null;
        dirty = true;
    }

    private void AddMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        var lines = message.Replace("\r\n", "\n").Replace('\r', '\n');
        history.AddRange(PreviewTextGrid.Wrap(lines, 64));
        commandHistory.AddRange(PreviewTextGrid.Wrap(lines, 30));
        if (commandHistory.Count > 4)
            commandHistory.RemoveRange(0, commandHistory.Count - 4);
        scroll = 0;
    }

    private void Scroll(int direction)
    {
        var limit = game?.SharedPrompt == Ultima2SharedPrompt.Status
            ? Math.Max(0, StatusRows().Count - 25)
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
            case Page.Presents:
                TitleCell("Presents1", 12, 10);
                TitleCell("Presents2", 11, 12);
                AddButton("Menu", () => Press('\x1b'));
                break;
            case Page.Credits:
                TitleCell("Credits1", 16, 8);
                TitleCell("Credits2", 9, 10);
                TitleCell("Credits3", 7, 12);
                TitleCell("Credits4", 12, 14);
                AddButton("Menu", () => Press('\x1b'));
                break;
            case Page.Banner:
                canvas.Picture("PICDRA");
                AddButton("Menu", () => Press('\x1b'));
                break;
            case Page.Menu:
                DrawMenu();
                break;
            case Page.Demo:
                var scene = DemoScenes[demoIndex];
                canvas.Picture(scene.Picture);
                TitleCell($"Demo{scene.Caption}a", 0, 23);
                TitleCell($"Demo{scene.Caption}b", scene.SecondColumn, 24);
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
        TitleCell("Title", 15, 1);
        TitleCell("Title1", 16, 3);
        TitleCell("Title2", 16, 5);
        TitleCell("Title3", 14, 7);
        TitleCell("Copyright", 8, 22);
        TitleCell("Publisher", 11, 23);
        TitleCell("Type", 5, 11);
        TitleCell("Demo", 6, 13);
        TitleCell("Play", 6, 15);
        TitleCell("Create", 6, 17);
        TitleCell("Choice", 5, 19);
        AddButton("D  Demo", () => Press('D'));
        AddButton("P  Play", () => Press('P'));
        AddButton("C  Create", () => Press('C'));
        AddButton("Exit", Exit);
    }

    private void TitleCell(string key, int column, int row) =>
        canvas.TextCells(labels.Startup[key], column, row, textMode: page != Page.Demo);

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
        if (warpFrames.Count != 0 && live.PendingAutomaticSave is null)
        {
            canvas.Starfield(warpFrames[warpFrame].Pixels);
            DrawHud(live, false);
            return;
        }
        if (live.SharedPrompt == Ultima2SharedPrompt.Status)
        {
            var lines = StatusRows();
            var row = 0;
            foreach (var line in lines.Skip(Math.Min(scroll, Math.Max(0, lines.Count - 25))).Take(25))
                canvas.TextCells(line, 0, row++, textMode: true);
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

        DrawHud(live, !HasPrompt && !live.WaitingForDirection && !live.IsDead && !live.IsVictorious);
        if (live.Interior is { } state)
            canvas.Text($"{live.Area}   Floor {state.Floor:D2}   {state.Facing}", 8, 400);
        else if (live.Space is { } space)
            canvas.Text($"{space.Coordinates.Xeno},{space.Coordinates.Yako},{space.Coordinates.Zabo}   Fuel {space.Fuel:D2}", 8, 400);
        else
            canvas.Text($"{live.Area}   {live.Position.X:D2},{live.Position.Y:D2}", 8, 400);
        var messages = history.Take(Math.Max(0, history.Count - scroll)).TakeLast(14);
        if (live.SharedPrompt == Ultima2SharedPrompt.Yell)
        {
            var yell = PreviewTextGrid.Wrap((live.LastDialogue ?? "").Replace('\r', '\n'), 64).ToArray();
            messages = yell.Take(Math.Max(0, yell.Length - scroll)).TakeLast(14);
        }
        DrawLines(messages, 8, 426);
        if (live.PendingAutomaticSave is not null)
            AddButton("Retry save", SaveAutomatic);
        else if (live.IsDead || live.IsVictorious)
        {
            if (live.IsDead)
                canvas.Text("The player has died.", 8, 680);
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

    private IReadOnlyList<string> StatusRows() => game!.StatusLines()
        .SelectMany(line => PreviewTextGrid.Wrap(line, 40)).ToArray();

    private void DrawHud(Ultima2DosSurfaceSession live, bool commandPrompt)
    {
        string Label(string key, string fallback) => labels.Status.GetValueOrDefault(key, fallback);
        canvas.TextCells(Label("HitPoints", "H.P.=") + $"{live.HitPoints:D4}", 30, 20);
        canvas.TextCells(Label("Food", "FOOD=") + $"{live.FoodHundredths / 100:D4}", 30, 21);
        canvas.TextCells(Label("Experience", "EXP.=") + $"{live.Experience:D4}", 30, 22);
        canvas.TextCells(Label("Gold", "GOLD=") + $"{live.Gold:D4}", 30, 23);
        var rows = live.SharedPrompt == Ultima2SharedPrompt.Yell
            ? PreviewTextGrid.Wrap((live.LastDialogue ?? "").Replace('\r', '\n'), 30)
            : commandHistory;
        var visible = rows.TakeLast(commandPrompt ? 3 : 4).ToArray();
        var row = 24 - visible.Length - (commandPrompt ? 1 : 0);
        foreach (var line in visible)
            canvas.TextCells(line, 0, row++);
        if (commandPrompt)
            canvas.TextCells(Label("Command", "CMD: "), 0, row);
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
