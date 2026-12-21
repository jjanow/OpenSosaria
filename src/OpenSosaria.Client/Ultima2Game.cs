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
    private static readonly TimeSpan TransitionCueInterval = TimeSpan.FromMilliseconds(1485);
    private static readonly TimeSpan FirstScrollInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Pc98TitleTick = TimeSpan.FromSeconds(2.0 * 0xD649 / 1_996_800);
    private const int SurfaceIdleRedrawCount = 64;
    private const int SurfaceMapLastCoordinate = 63;
    private const int DirectionPollCount = ushort.MaxValue + 1;
    private readonly Ultima2DosModule module;
    private readonly Ultima2Pc98Art? pc98Art;
    private readonly Ultima2DosSharedText labels;
    private readonly string saveDirectory;
    private readonly string savePath;
    private readonly StartupControls controls = new();
    private readonly List<Button> buttons = [];
    private readonly List<string> history = [];
    private readonly Ultima2CommandWindow commandWindow = new();
    private readonly Ultima2Speaker speaker = new();
    private Ultima2Canvas canvas = null!;
    private SpriteBatch sprites = null!;
    private Ultima2DosStartup? startup;
    private Ultima2CharacterCreation? creation;
    private Ultima2DosSurfaceSession? game;
    private IReadOnlyList<byte>? endingView;
    private IReadOnlyList<byte>? pendingCollapseView;
    private TimeSpan collapseInterval;
    private IReadOnlyList<byte>? previousSurfaceView;
    private TimeSpan movingRedrawInterval;
    private Ultima2DosStart? displayedInterior;
    private Ultima2InteriorState? displayedInteriorState;
    private TimeSpan turnDelay;
    private TimeSpan pageDelay;
    private bool hasShownDragon;
    private bool diskTransition;
    private IReadOnlyList<byte>? heldDiskSurface;
    private readonly Queue<(TimeSpan Due, string Text)> timedDialogue = new();
    private string? turnJournal;
    private IReadOnlyList<Ultima2WarpFrame> warpFrames = [];
    private int warpFrame;
    private bool warpStarted;
    private string? warpMessage;
    private string? warpEngaged;
    private int warpEngagementFrame;
    private Ultima2SpaceCoordinates? warpCoordinates;
    private Page page;
    private int demoIndex;
    private bool demoLoop;
    private bool titleEscape;
    private int pc98TitleFrame;
    private int pc98TitleCycles;
    private int pc98EndingScene = -1;
    private TimeSpan pc98TitleWait;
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

    internal Ultima2Game(Ultima2DosModule module, string saveDirectory, Ultima2Pc98Art? pc98Art = null)
    {
        this.module = module;
        this.pc98Art = pc98Art;
        labels = module.SharedText() ?? throw new InvalidDataException(
            "Re-import the Ultima II module to add the title and shared command text.");
        page = pc98Art is not null ? Page.Credits : labels.HasTitleCards ? Page.Presents : Page.Banner;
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
        canvas = new(GraphicsDevice, module, pc98Art) { AdapterFont = AdapterFont };
        sprites = new(GraphicsDevice);
        StartPagePlayback();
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
        if (pc98Art is not null && page is (Page.Credits or Page.Presents or Page.Banner))
        {
            AdvancePc98Title();
            return;
        }
        if (pageDelay > TimeSpan.Zero)
        {
            if (elapsed < pageDelay)
                return;
            elapsed -= pageDelay;
            pageDelay = TimeSpan.Zero;
            PlayTitleCue();
            dirty = true;
            return;
        }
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
            {
                Changed();
                StartPagePlayback();
            }
            return;
        }
        if (game is null || game.PendingAutomaticSave is not null)
            return;
        if (turnDelay > TimeSpan.Zero)
        {
            AdvanceTurnDialogue(elapsed);
            if (elapsed < turnDelay)
                return;
            AdvanceTurnDialogue(TimeSpan.MaxValue);
            turnDelay = TimeSpan.Zero;
            diskTransition = false;
            heldDiskSurface = null;
            displayedInteriorState = game.Interior;
            displayedInterior = displayedInteriorState is null ? null : game.Snapshot();
            if (ReadyForCommand)
            {
                if (game.Interior is null)
                    commandWindow.Write("\r");
                BeginCommandPrompt();
            }
            Changed();
            return;
        }
        if (warpFrames.Count != 0)
        {
            AdvanceWarp();
            return;
        }
        if (game.IsDead)
            return;
        if (pc98EndingScene >= 0 && pc98Art is not null)
        {
            if (elapsed >= Pc98TitleTick * 400 && pc98EndingScene + 1 < pc98Art.EndingScenes.Length)
            {
                pc98EndingScene++;
                Changed();
            }
            return;
        }
        if (game.Ending is { } ending)
        {
            if (pendingCollapseView is not null)
            {
                if (elapsed < collapseInterval)
                    return;
                endingView = pendingCollapseView;
                pendingCollapseView = null;
                if (ending.RubbleBatches < Ultima2EndingFrame.CollapseBatchCount)
                {
                    var collapseRemainder = elapsed - collapseInterval;
                    StartCollapseBatch();
                    Changed();
                    elapsed = collapseRemainder;
                    return;
                }
            }
            var interval = ending.Phase switch
            {
                Ultima2EndingPhase.Collapse => TimeSpan.Zero,
                Ultima2EndingPhase.StrangeForce => TransitionCueInterval * 2 + Ultima2DiskTiming.EndingMapRead + FirstScrollInterval,
                _ => movingRedrawInterval
            };
            if (elapsed < interval)
                return;
            var remainder = elapsed - interval;
            var frame = game.AdvanceEnding();
            if (frame.Phase == Ultima2EndingPhase.WorldScroll && frame.DisplayCodes is { } view)
            {
                movingRedrawInterval = MovingRedrawInterval(endingView, view, Motion.Flyover, Ultima2EarthArea.Surface, frame.Center);
                if (pc98Art is not null)
                    pc98EndingScene = 0;
            }
            endingView = frame.DisplayCodes ?? endingView;
            AddMessage(frame.Message);
            if (frame.Phase == Ultima2EndingPhase.StrangeForce)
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
                {
                    commandWindow.Write(HudLabel("Pass", "PASS"));
                    Resolve(game.Step(Ultima2SurfaceCommand.PassLetter), showResult: false);
                }
            }
        }
    }

    private void AdvancePc98Title()
    {
        if (elapsed < pc98TitleWait)
            return;
        if (page == Page.Credits)
            Show(Page.Presents);
        else if (page == Page.Presents)
            Show(Page.Banner);
        else if (pc98TitleCycles == 6)
            Show(Page.Presents);
        else
        {
            elapsed -= pc98TitleWait;
            pc98TitleFrame++;
            if (pc98TitleFrame == 6)
            {
                pc98TitleCycles++;
                pc98TitleFrame = 0; // The last patch restores the first image.
                pc98TitleWait = Pc98TitleTick * (pc98TitleCycles == 6 ? Random.Shared.Next(1, 19) :
                    Random.Shared.Next(1, 37) + 3);
            }
            else
                pc98TitleWait = Pc98TitleTick * 3;
            dirty = true;
        }
    }

    private void StartCollapseBatch()
    {
        var frame = game!.AdvanceEnding();
        pendingCollapseView = frame.DisplayCodes!;
        collapseInterval = MovingRedrawInterval(endingView, pendingCollapseView, Motion.Collapse, game.Area, frame.Center);
        speaker.Play(Ultima2SpeakerCue.Rubble);
    }

    internal static TimeSpan SurfaceRedrawInterval(IReadOnlyList<byte> view, Ultima2EarthArea area, (int X, int Y) position)
    {
        // IBM 5150 measurements include 256 empty BIOS polls and the redraw/row rotation.
        // Only the two animated pictures are copied again when the camera is stationary.
        var animatedTiles = view.Count(code => code is Ultima2Canvas.WaterDisplayCode or Ultima2Canvas.FieldDisplayCode);
        return TimeSpan.FromMilliseconds(44.15 + SettlementRedrawAdjustment(area, position) + 0.4294 * animatedTiles);
    }

    internal enum Motion { Plane, Landing, Flyover, Collapse }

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
            Motion.Flyover => 21.73,
            _ => 258.15
        };
        var outside = OutOfMapSquares(area, position);
        var boundaryAdjustment = motion == Motion.Collapse ? -0.0373 * outside :
            area == Ultima2EarthArea.Surface ? 0 : 0.593 - 0.0372 * outside;
        return TimeSpan.FromMilliseconds(milliseconds + 0.4294 * copiedTiles + 0.0031 * cachedWater +
            boundaryAdjustment);
    }

    private static double SettlementRedrawAdjustment(Ultima2EarthArea area, (int X, int Y) position)
    {
        if (area == Ultima2EarthArea.Surface)
            return 0;
        return 0.85 - 0.0344 * OutOfMapSquares(area, position);
    }

    private static int OutOfMapSquares(Ultima2EarthArea area, (int X, int Y) position)
    {
        if (area == Ultima2EarthArea.Surface)
            return 0;
        const int left = Ultima2EndingFrame.ViewWidth / 2 - 1;
        const int top = Ultima2EndingFrame.ViewHeight / 2;
        var width = Ultima2EndingFrame.ViewWidth - Math.Max(0, left - position.X) -
            Math.Max(0, position.X + left + 1 - SurfaceMapLastCoordinate);
        var height = Ultima2EndingFrame.ViewHeight - Math.Max(0, top - position.Y) -
            Math.Max(0, position.Y + top - 1 - SurfaceMapLastCoordinate);
        return Ultima2EndingFrame.ViewWidth * Ultima2EndingFrame.ViewHeight - width * height;
    }

    private void AnimateSurfaceIdle(TimeSpan interval)
    {
        var due = Math.Min(SurfaceIdleRedrawCount, (int)(elapsed / interval));
        var redraws = due - idleRedraws;
        if (redraws == 0)
            return;
        // The original redraws the current frame before rotating the image rows.
        var phases = pc98Art is null ? Ultima2Canvas.AnimationPhases : Ultima2Pc98Art.TileSize * 2;
        displayedTilePhase = (tilePhase + redraws - 1) % phases;
        tilePhase = (tilePhase + redraws) % phases;
        idleRedraws = due;
        dirty = true;
    }

    private void AdvanceWarp()
    {
        if (!warpStarted)
        {
            if (warpEngagementFrame == 0)
            {
                commandWindow.Reset();
                commandWindow.Width = pc98Art is null ? 32 : 30;
                AddMessage(warpEngaged);
                warpEngaged = null;
            }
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
            if (warpFrame == warpEngagementFrame && warpEngaged is not null)
            {
                AddMessage(warpEngaged);
                warpEngaged = null;
            }
            dirty = true;
        }
        warpFrames = [];
        warpStarted = false;
        AddMessage(warpMessage);
        warpMessage = null;
        warpCoordinates = null;
        if (game!.IsDead)
            speaker.StopSpace();
        else if (game.Space?.Phase == Ultima2SpacePhase.Orbit)
            BeginSpacePrompt();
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
        if (pageDelay > TimeSpan.Zero && page is not (Page.Presents or Page.Credits or Page.Banner or Page.Demo))
            return;
        if (turnDelay > TimeSpan.Zero && game?.PendingAutomaticSave is null)
            return;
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
                if (pc98Art is not null)
                    Show(Page.Menu);
                else if (key == '\x1b')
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
            RetryAutomaticSave();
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
            var yelling = game.SharedPrompt == Ultima2SharedPrompt.Yell;
            if (yelling && !char.IsControl(key))
                commandWindow.Write(key.ToString());
            else if (yelling && key == '\r')
            {
                commandWindow.Write("\r");
                AddMessage(game.LastDialogue, toCommandWindow: false);
            }
            if (game.SharedPrompt == Ultima2SharedPrompt.Status)
                commandWindow.Reset();
            var result = game.PressSharedKey(key);
            if (result != Ultima2SurfaceResult.AwaitingSharedInput)
                Resolve(result);
            return;
        }
        if (game.Space?.Phase is Ultima2SpacePhase.HyperspaceInput or Ultima2SpacePhase.Landing)
        {
            if (game.Space.Phase == Ultima2SpacePhase.HyperspaceInput && key is >= '0' and <= '9')
            {
                commandWindow.Write(key.ToString());
                if (game.Space.DigitsEntered == 2)
                    warpCoordinates = game.Space.Coordinates with { Zabo = key - '0' };
            }
            Resolve(game.PressSpaceKey(key));
            return;
        }
        if (game.MerchantPrompt is not null)
        {
            if (game.MerchantPrompt.Input != Ultima2MerchantInput.Confirmation && key is not (>= '0' and <= '9'))
                return;
            commandWindow.Write(key + "\r");
            Resolve(game.PressMerchantKey(key));
            return;
        }
        if (game.EquipmentPrompt is not null)
        {
            if (key is not (>= '0' and <= '9'))
                return;
            commandWindow.Write(key + "\r");
            Resolve(game.PressEquipmentKey(key));
            return;
        }
        if (game.OfferPrompt is not null)
        {
            if (key is not (>= '0' and <= '9'))
                return;
            commandWindow.Write(key + "\r");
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
        if (game is null || game.IsDead || game.IsVictorious || HasPrompt || warpFrames.Count != 0 || turnDelay > TimeSpan.Zero)
            return;
        ushort emptyDirectionPolls = 0;
        var directed = game.WaitingForDirection;
        if (game.WaitingForDirection)
        {
            if (command is not (Ultima2SurfaceCommand.North or Ultima2SurfaceCommand.South or
                Ultima2SurfaceCommand.East or Ultima2SurfaceCommand.West))
                return;
            emptyDirectionPolls = (ushort)Math.Clamp((int)(elapsed / DirectionDeadline * DirectionPollCount),
                0, ushort.MaxValue);
        }
        padPicker = false;
        var surfaceCommand = game.Interior is null && game.Space is null && !game.IsFlying;
        var movement = command is Ultima2SurfaceCommand.North or Ultima2SurfaceCommand.South or
            Ultima2SurfaceCommand.East or Ultima2SurfaceCommand.West;
        if (movement && surfaceCommand)
        {
            commandWindow.Write(HudLabel(command.ToString(), command.ToString().ToUpperInvariant()));
            if (directed && game.LastCommand is Ultima2SurfaceCommand.Transact or Ultima2SurfaceCommand.Offer or Ultima2SurfaceCommand.Steal)
                commandWindow.Write("\r");
        }
        else if (game.Space is null && !game.IsFlying && command is Ultima2SurfaceCommand.Pass or Ultima2SurfaceCommand.PassLetter)
            commandWindow.Write(HudLabel("Pass", "PASS"));

        var result = game.Step(command, emptyDirectionPolls);
        if (surfaceCommand && movement && !directed && result == Ultima2SurfaceResult.Blocked)
            commandWindow.Write(HudLabel("InvalidMove", "--Invalid move!"));
        if (command == Ultima2SurfaceCommand.Unlock && result == Ultima2SurfaceResult.AwaitingDirection)
            commandWindow.Write(HudLabel("UnlockDirection", "Unlock direction-"));
        Resolve(result);
    }

    private void Resolve(Ultima2SurfaceResult result, bool showResult = true)
    {
        if (game is null)
            return;
        var precedingSurface = previousSurfaceView;
        var transferInterval = result switch
        {
            Ultima2SurfaceResult.Entered => Ultima2DiskTiming.AreaRead +
                (game.Interior is null ? Ultima2DiskTiming.DialogueRead : TimeSpan.Zero),
            Ultima2SurfaceResult.Left or Ultima2SurfaceResult.Travelled => Ultima2DiskTiming.AreaRead,
            Ultima2SurfaceResult.LandingApproach when showResult => Ultima2DiskTiming.AreaRead,
            _ => TimeSpan.Zero
        };
        if (game.PendingAutomaticSave is not null)
            transferInterval += result == Ultima2SurfaceResult.Left ? Ultima2DiskTiming.PlayerWrite : Ultima2DiskTiming.EarthWrite;
        if (transferInterval > TimeSpan.Zero)
        {
            diskTransition = true;
            heldDiskSurface = precedingSurface;
        }
        var animation = game.TakeWarpFrames();
        var soundEvents = game.TakeSoundEvents();
        var cues = soundEvents.Select(item => item.Cue).ToArray();
        if (animation.Count != 0)
        {
            warpFrames = animation;
            warpFrame = 0;
            warpStarted = false;
            warpMessage = game.LastDialogue;
            var rules = module.SpaceRules();
            var initialLaunch = animation[0].Sweep;
            var prefix = rules?.Messages.GetValueOrDefault(initialLaunch ? "LaunchRocket" : "Warp");
            warpEngaged = null;
            warpEngagementFrame = animation.TakeWhile(frame => !frame.Sweep).Count();
            if (initialLaunch && rules is not null)
                warpCoordinates = rules.Planets[game.Planet];
            if (!string.IsNullOrEmpty(prefix) && warpMessage?.StartsWith(prefix, StringComparison.Ordinal) == true)
            {
                warpMessage = warpMessage[prefix.Length..];
                // The importer joins the preparation and engagement strings. The latter is the
                // final CR-terminated line of the later warp message in every module version.
                var laterWarp = rules?.Messages.GetValueOrDefault("Warp");
                var lastBreak = laterWarp?.TrimEnd('\r').LastIndexOf('\r') ?? -1;
                if (lastBreak >= 0 && laterWarp is not null && prefix.EndsWith(laterWarp[(lastBreak + 1)..], StringComparison.Ordinal))
                {
                    warpEngaged = laterWarp[(lastBreak + 1)..];
                    var preparation = prefix[..^warpEngaged.Length];
                    if (initialLaunch)
                    {
                        commandWindow.Write(preparation);
                        AddMessage(preparation, toCommandWindow: false);
                    }
                    else
                        AddMessage(preparation);
                }
                else
                    AddMessage(prefix);
            }
        }
        else if ((result switch
        {
            Ultima2SurfaceResult.AwaitingEquipmentInput => game.EquipmentPrompt?.Text,
            Ultima2SurfaceResult.AwaitingMerchantInput => game.MerchantPrompt?.Text,
            Ultima2SurfaceResult.AwaitingOfferInput => game.OfferPrompt?.Text,
            _ => game.LastDialogue
        }) is { Length: > 0 } dialogue)
        {
            if (soundEvents.Count > 0)
                QueueTurnDialogue(dialogue, soundEvents);
            else
                AddMessage(dialogue);
        }
        else if (result == Ultima2SurfaceResult.StoleHorse)
            AddMessage(CommandText.GetString("stole-horse"));
        else if (showResult && result is not (Ultima2SurfaceResult.AwaitingSharedInput or Ultima2SurfaceResult.AwaitingSave))
            AddMessage(result.ToString(), toCommandWindow: false);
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
        else if (game.Interior is null)
            previousSurfaceView = null;
        if (result == Ultima2SurfaceResult.Victorious)
        {
            endingView = precedingSurface ?? game.SurfaceView();
            StartCollapseBatch();
        }
        else if (game.IsFlying)
            speaker.Play(Ultima2SpeakerCue.Plane);
        else if (warpFrames.Count == 0 && !game.IsDead && game.Space is { Phase: not Ultima2SpacePhase.Landing })
            speaker.PlaySpaceFrame(game.SpaceSpeakerDivisors);
        else
        {
            speaker.StopSpace();
            speaker.PlayEffects(cues);
        }
        if (!game.WaitingForDirection && !HasPrompt)
            displayedTilePhase = tilePhase;
        if ((ReadyForCommand || game.PendingAutomaticSave is not null) && game.Interior is { } interior)
        {
            turnDelay = transferInterval + Ultima2Speaker.EffectInterval(cues) + canvas.InteriorRedrawInterval(game.Snapshot(), interior);
        }
        else if (displayedInterior is not null && game.Interior is null || cues.Length > 0 || transferInterval > TimeSpan.Zero)
        {
            turnDelay = transferInterval + Ultima2Speaker.EffectInterval(cues);
            if (turnDelay == TimeSpan.Zero)
            {
                displayedInterior = null;
                displayedInteriorState = null;
            }
        }
        if (ReadyForCommand && result != Ultima2SurfaceResult.AwaitingSave)
        {
            if (turnDelay == TimeSpan.Zero)
            {
                if (game.Interior is null)
                    commandWindow.Write("\r");
                BeginCommandPrompt();
            }
        }
        else if (showResult && animation.Count == 0 && game.Space?.Phase == Ultima2SpacePhase.Orbit &&
                 !string.IsNullOrEmpty(game.LastDialogue) && !game.IsDead)
            BeginSpacePrompt();
        if (showResult)
            focus = 0;
        Changed();
    }

    private void QueueTurnDialogue(string dialogue, IReadOnlyList<Ultima2DosSoundEvent> events)
    {
        timedDialogue.Clear();
        turnJournal = dialogue;
        var offset = 0;
        var due = TimeSpan.Zero;
        foreach (var sound in events)
        {
            var end = Math.Clamp(sound.DialogueLength, offset, dialogue.Length);
            if (end > offset)
                timedDialogue.Enqueue((due, dialogue[offset..end]));
            due += Ultima2Speaker.EffectInterval([sound.Cue]);
            offset = end;
        }
        if (offset < dialogue.Length)
            timedDialogue.Enqueue((due, dialogue[offset..]));
        AdvanceTurnDialogue(TimeSpan.Zero);
    }

    private void AdvanceTurnDialogue(TimeSpan time)
    {
        while (timedDialogue.TryPeek(out var entry) && entry.Due <= time)
        {
            commandWindow.Write(timedDialogue.Dequeue().Text);
            dirty = true;
        }
        if (timedDialogue.Count == 0 && turnJournal is not null)
        {
            AddMessage(turnJournal, toCommandWindow: false);
            turnJournal = null;
        }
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
            pageDelay = Ultima2DiskTiming.PlayerRead;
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
            pageDelay = Ultima2DiskTiming.PlayerWrite;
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
            commandWindow.Reset();
            endingView = null;
            pendingCollapseView = null;
            displayedInterior = null;
            displayedInteriorState = null;
            turnDelay = Ultima2DiskTiming.PlayRead;
            diskTransition = true;
            heldDiskSurface = null;
            timedDialogue.Clear();
            turnJournal = null;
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
            AddMessage(result.ToString(), toCommandWindow: false);
            turnDelay = Ultima2DiskTiming.EarthWrite;
            diskTransition = true;
            heldDiskSurface = previousSurfaceView;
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

    private void RetryAutomaticSave()
    {
        SaveAutomatic();
        if (!ReadyForCommand || turnDelay > TimeSpan.Zero)
            return;
        if (game!.Interior is { } interior)
            turnDelay = canvas.InteriorRedrawInterval(game.Snapshot(), interior);
        else
        {
            commandWindow.Write("\r");
            BeginCommandPrompt();
        }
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
            pc98EndingScene = -1;
            warpFrames = [];
            warpMessage = null;
            warpEngaged = null;
            warpCoordinates = null;
            warpStarted = false;
        }
        focus = scroll = 0;
        padPicker = false;
        Changed();
        StartPagePlayback();
    }

    private void StartPagePlayback()
    {
        if (pc98Art is not null && page is (Page.Credits or Page.Presents or Page.Banner))
        {
            pageDelay = TimeSpan.Zero;
            pc98TitleFrame = pc98TitleCycles = 0;
            pc98TitleWait = Pc98TitleTick * (page switch
            {
                Page.Credits => 150,
                Page.Presents => 50,
                _ => Random.Shared.Next(1, 37) + 3
            });
            speaker.Stop();
            return;
        }
        pageDelay = page switch
        {
            Page.Banner => hasShownDragon ? Ultima2DiskTiming.ReturningDragonRead : Ultima2DiskTiming.InitialDragonRead,
            Page.Demo => Ultima2DiskTiming.DemoPictureReads[demoIndex],
            _ => TimeSpan.Zero
        };
        if (page == Page.Banner)
            hasShownDragon = true;
        if (pageDelay == TimeSpan.Zero)
            PlayTitleCue();
        else
            speaker.Stop();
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

    private bool ReadyForCommand => game is { IsDead: false, IsVictorious: false, IsFlying: false, Space: null,
        WaitingForDirection: false } && !HasPrompt;

    private string HudLabel(string key, string fallback) => labels.Status.GetValueOrDefault(key, fallback);

    private void BeginCommandPrompt()
    {
        commandWindow.Width = 30;
        commandWindow.PositionAtPrompt();
        commandWindow.Write(HudLabel("Command", "CMD: "));
    }

    private void BeginSpacePrompt()
    {
        commandWindow.Width = pc98Art is null ? 32 : 30;
        commandWindow.PositionAtPrompt();
        commandWindow.Write(HudLabel("Command", "CMD: "));
    }

    private void AddMessage(string? message, bool toCommandWindow = true)
    {
        if (string.IsNullOrEmpty(message))
            return;
        if (toCommandWindow)
        {
            if (game?.IsVictorious == true)
                commandWindow.Width = 40;
            else if (game?.Space is not null)
                commandWindow.Width = pc98Art is null ? 32 : 30;
            commandWindow.Write(message);
        }
        if (string.IsNullOrWhiteSpace(message))
            return;
        var lines = message.Replace("\r\n", "\n").Replace('\r', '\n');
        history.AddRange(PreviewTextGrid.Wrap(lines, 64));
        scroll = 0;
    }

    private void Scroll(int direction)
    {
        var limit = game?.SharedPrompt == Ultima2SharedPrompt.Status
            ? Math.Max(0, StatusRows().Count - StatusPageRows)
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
        if (pageDelay > TimeSpan.Zero)
        {
            canvas.Commit();
            dirty = false;
            return;
        }
        switch (page)
        {
            case Page.Presents:
                if (pc98Art is not null)
                {
                    canvas.Pc98Origin();
                    canvas.TextCells(pc98Art.Presents, 14, 13);
                }
                else
                {
                    TitleCell("Presents1", 12, 10);
                    TitleCell("Presents2", 11, 12);
                }
                AddButton("Menu", () => Press('\x1b'));
                break;
            case Page.Credits:
                if (pc98Art is not null)
                {
                    canvas.Pc98CreditsBars();
                    ReadOnlySpan<int> columns = [16, 5, 2, 1, 6, 5, 5];
                    ReadOnlySpan<int> rows = [2, 6, 12, 16, 18, 20, 22];
                    for (var index = 0; index < pc98Art.Credits.Length; index++)
                        canvas.TextCells(pc98Art.Credits[index], columns[index], rows[index]);
                }
                else
                {
                    TitleCell("Credits1", 16, 8);
                    TitleCell("Credits2", 9, 10);
                    TitleCell("Credits3", 7, 12);
                    TitleCell("Credits4", 12, 14);
                }
                AddButton("Menu", () => Press('\x1b'));
                break;
            case Page.Banner:
                if (pc98Art is not null)
                    canvas.Pc98Title(pc98TitleFrame);
                else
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
        if (pc98Art is not null)
        {
            canvas.Pc98Frame();
            canvas.TextCells("*** " + pc98Art.Credits[0] + " ***", 11, 6);
            canvas.TextCells(labels.Startup["Create"].Trim(), 6, 13);
            canvas.TextCells(labels.Startup["Play"].Trim(), 6, 15);
            canvas.TextCells(labels.Startup["Demo"].Trim(), 6, 17);
            canvas.TextCells(labels.Startup["Choice"].Trim(), 6, 20);
        }
        else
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
        }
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
        if (pc98Art is not null)
            DrawPc98Creation(current);
        else
        {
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
        }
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

    private void DrawPc98Creation(Ultima2CharacterCreation current)
    {
        canvas.Pc98Frame();
        canvas.TextCells(labels.Startup["Generation"].Trim(), 5, 1);
        canvas.TextCells(labels.Startup["Points"].Trim(), 6, 4);
        canvas.TextCells(current.PointsRemaining.ToString("D2"), 33, 4);
        for (var index = 0; index < current.Attributes.Count; index++)
        {
            var selected = current.Step == Ultima2CreationStep.Attributes && index == (int)current.SelectedAttribute;
            canvas.TextCells(selected ? ">" : " ", 9, 6 + index);
            canvas.TextCells(labels.Attributes[index].Trim().PadRight(17) + current.Attributes[index].ToString("D2"),
                10, 6 + index);
        }
        canvas.TextCells($"Race: {labels.Races[current.RaceIndex]}", 10, 13);
        canvas.TextCells($"Profession: {labels.Professions[current.ProfessionIndex]}", 10, 14);
        canvas.TextCells($"Sex: {current.Sex}", 10, 15);
        canvas.TextCells($"Name: {current.Name}", 10, 16);
        canvas.TextCells(current.Step == Ultima2CreationStep.Attributes ? labels.Attributes[(int)current.SelectedAttribute] :
            current.Step.ToString(), 10, 19);
        if (current.AllocationRejected)
        {
            var row = 21;
            foreach (var line in PreviewTextGrid.Wrap("Allocate at least ten points to each attribute.", 34))
                canvas.TextCells(line, 3, row++);
        }
    }

    private void DrawPlay()
    {
        var live = game!;
        if (pc98EndingScene >= 0)
        {
            canvas.Pc98Ending(pc98EndingScene);
            DrawLines(history.TakeLast(14), 8, 426);
            AddButton("Menu", () => Press('\r'));
            return;
        }
        if (warpFrames.Count != 0 && live.PendingAutomaticSave is null && turnDelay == TimeSpan.Zero)
        {
            canvas.Starfield(warpFrames[warpFrame].Pixels);
            DrawHud(live);
            return;
        }
        if (live.SharedPrompt == Ultima2SharedPrompt.Status)
        {
            var lines = StatusRows();
            canvas.Pc98Frame(commands: pc98Art is not null);
            var inset = pc98Art is null ? 0 : 1;
            var row = inset;
            foreach (var line in lines.Skip(Math.Min(scroll, Math.Max(0, lines.Count - StatusPageRows))).Take(StatusPageRows))
                canvas.TextCells(line, inset, row++, textMode: true);
            if (pc98Art is not null)
                DrawHud(live);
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
        else if (diskTransition)
        {
            if (displayedInterior is { } previousInterior && displayedInteriorState is { } previousState)
                canvas.Interior(previousInterior, previousState);
            else if (heldDiskSurface is not null)
                canvas.Surface(heldDiskSurface, displayedTilePhase);
            else if (live.Space is not null)
                canvas.Starfield(live.SpacePixels);
        }
        else if (live.Space is { Phase: not Ultima2SpacePhase.Landing })
            canvas.Starfield(live.SpacePixels);
        else if (turnDelay > TimeSpan.Zero && displayedInterior is { } previousInterior && displayedInteriorState is { } previousState)
            canvas.Interior(previousInterior, previousState);
        else if (live.Interior is { } interior)
        {
            if (turnDelay == TimeSpan.Zero)
                canvas.Interior(displayedInterior ?? live.Snapshot(), displayedInteriorState ?? interior);
            else if (previousSurfaceView is not null)
                canvas.Surface(previousSurfaceView, displayedTilePhase);
        }
        else
            canvas.Surface(live.SurfaceView(), displayedTilePhase);

        if (live.IsDead)
            canvas.Pc98Death();
        DrawHud(live);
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
            AddButton("Retry save", RetryAutomaticSave);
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

    private int StatusPageRows => pc98Art is null ? 25 : 18;

    private IReadOnlyList<string> StatusRows() => game!.StatusLines()
        .SelectMany(line => PreviewTextGrid.Wrap(line, pc98Art is null ? 40 : 38)).ToArray();

    private void DrawHud(Ultima2DosSurfaceSession live)
    {
        var pc98Surface = pc98Art is not null;
        var row = pc98Surface ? 21 : 20;
        foreach (var line in commandWindow.Lines)
            canvas.TextCells(pc98Surface && commandWindow.Width <= 30 ? line[..30] : line, 0, row++);
        if (live.IsVictorious)
            return;
        if (live.Space is { } space && !(diskTransition && warpFrames.Count > 0))
        {
            var coordinates = warpCoordinates ?? space.Coordinates;
            if (pc98Art is not null)
            {
                var values = new[] { space.Fuel, coordinates.Xeno, coordinates.Yako, coordinates.Zabo };
                for (var index = 0; index < values.Length; index++)
                    canvas.TextCells($"{pc98Art.SpaceLabels[index]}{values[index],4}", 31, 21 + index);
                return;
            }
            canvas.TextCells(HudLabel("Fuel", "  FUEL=").TrimStart() + $"{space.Fuel:D2}", 32, 20);
            canvas.TextCells(HudLabel("Xeno", "  XENO=").TrimStart() + $"{coordinates.Xeno:D2}", 32, 21);
            canvas.TextCells(HudLabel("Yako", "  YAKO=").TrimStart() + $"{coordinates.Yako:D2}", 32, 22);
            canvas.TextCells(HudLabel("Zabo", "  ZABO=").TrimStart() + $"{coordinates.Zabo:D2}", 32, 23);
            return;
        }
        if (pc98Art is not null)
        {
            var values = new[] { live.HitPoints, live.FoodHundredths / 100, live.Experience, live.Gold };
            for (var index = 0; index < values.Length; index++)
                canvas.TextCells($"{pc98Art.CounterLabels[index]}{values[index],4}", 31, 21 + index);
            return;
        }
        canvas.TextCells(HudLabel("HitPoints", "H.P.=") + $"{live.HitPoints:D4}", 30, 20);
        canvas.TextCells(HudLabel("Food", "FOOD=") + $"{live.FoodHundredths / 100:D4}", 30, 21);
        canvas.TextCells(HudLabel("Experience", "EXP.=") + $"{live.Experience:D4}", 30, 22);
        canvas.TextCells(HudLabel("Gold", "GOLD=") + $"{live.Gold:D4}", 30, 23);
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
