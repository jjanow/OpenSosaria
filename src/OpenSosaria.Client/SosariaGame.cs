using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>Plays Akalabeth from an imported module.</summary>
internal sealed class SosariaGame : ScaledGame
{
    private readonly StartupPreview preview;
    private readonly byte[] scanlines = new byte[Data.Apple2TitlePack.PlateBytes];
    private readonly Color[] pixels = new Color[Apple2HighResolution.Width * Apple2HighResolution.Height];
    private SpriteBatch? sprites;
    private Texture2D? plateTexture;
    private StartupTextView? textView;
    private DynamicSoundEffectInstance? speaker;
    private bool speakerUnavailable;
    private (int Plate, int BytesWritten)? displayedImage;
    private (TitleStage Stage, Core.AkalabethCreationStep Step, Core.AkalabethRoll? Roll, string Field,
        int Key, int Choice, int Revision, bool Cursor)? displayedText;
    private int padKey = -1;
    private int choiceIndex;

    private readonly string? folder;
    private AkalabethSave? lastPrompt;
    private int promptRevision = -1;

    /// <param name="folder">Where the game is kept, if the player wants that, and its autosave stands beside.</param>
    public SosariaGame(StartupPreview preview, string? folder = null) : base(Apple2HighResolution.Width, StartupTextView.Height)
    {
        this.preview = preview;
        this.folder = folder;
        if (folder is not null)
            Autosaver = new(folder, () => preview.Surface is { CanSave: true }, () =>
                WithMap(new() { [SaveSlots.AkalabethFile] = AkalabethGameFile.ToBytes(preview.Surface!.ToSave()) },
                    Automap?.Copy("", [AkalabethAutomap.OwnerOf(preview.Surface!)])));
        Window.TextInput += (_, input) =>
        {
            if (TakesTyping)
                preview.Type(input.Character);
        };
        Window.Title = "OpenSosaria | Akalabeth";
        resumed = preview.Surface;
        // Without a folder the map lasts as long as the session.
        OfferAutomap(GameCatalog.Akalabeth, folder);
        preview.AutomapIsOn = Automap is not null;
        preview.SwitchAutomap = () =>
        {
            SwitchAutomap();
            preview.AutomapIsOn = Automap is not null;
        };
    }

    private protected override bool KeepsTime => preview.KeepsTime;

    /// <summary>A kept game that was taken up has its map beside it. Any other character begins with an empty one.</summary>
    private readonly AkalabethSurface? resumed;
    private AkalabethSurface? mapped;

    private protected override void Record()
    {
        if (Automap is null)
            return;
        if (preview.Surface is not { } surface)
        {
            Automap.Close();
            return;
        }
        if (surface != mapped || !Automap.IsRunning)
        {
            if (surface == resumed)
                Automap.Load("", [AkalabethAutomap.OwnerOf(surface)]);
            else
                Automap.FromFile(null, []);
        }
        mapped = surface;
        surface.Observe(Automap);
    }

    private protected override AutomapArt CreateMapArt() => new AkalabethAutomapArt(preview.OverworldArt);

    protected override void LoadContent()
    {
        sprites = new(GraphicsDevice);
        plateTexture = new(GraphicsDevice, Apple2HighResolution.Width, Apple2HighResolution.Height);
        textView = new(GraphicsDevice, preview.CharacterRom);
    }

    private protected override void Advance(GameTime gameTime)
    {
        Pass(() => preview.Advance(gameTime.ElapsedGameTime));
        controls.Poll(IsActive, HandlePromptKey, HandleAction, HandleClick);
        if (IsActive)
            Autosaver?.Pass(gameTime.ElapsedGameTime.TotalSeconds);
        NotePrompt();
        PlaySpeakerCues(preview.Hud);
        Resize(Apple2HighResolution.Width, preview.ShowingOptions ? StartupTextView.OptionsHeight : preview.Restarting ? StartupTextView.RestartHeight(preview) :
            preview.InCastle && preview.HasRetailCastle ? StartupTextView.RetailCastleHeight(preview) :
            preview.InShop ? StartupTextView.ShopHeight :
            preview.EditingStatistics ? StartupTextView.StatisticsHeight :
            preview.InDungeonView ? StartupTextView.DungeonHeight :
            preview.ChoosingCharacter ? StartupTextView.CharacterHeight :
            preview.Surface?.Step == AkalabethSurfaceStep.Command ? StartupTextView.SurfaceHeight : StartupTextView.Height);
    }

    /// <summary>Remembers the game at each prompt, so that it can be kept when the player leaves in the middle of something. A lost game is not.</summary>
    private void NotePrompt()
    {
        if (folder is null || promptRevision == preview.Revision || !ClientSettings.Current.IsOn(GameCatalog.Akalabeth, GameCatalog.KeepGame))
            return;
        promptRevision = preview.Revision;
        if (preview.Surface is { CanSave: true } surface)
            lastPrompt = surface.ToSave();
        else if (preview.Surface is null || preview.Restarting)
            lastPrompt = null;
    }

    private void KeepGame()
    {
        if (lastPrompt is null)
            return;
        try
        {
            AkalabethGameFile.Write(folder!, lastPrompt);
            if (preview.Surface is { } surface)
                Automap?.Save("", [AkalabethAutomap.OwnerOf(surface)]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"The game was not kept. {exception.Message}");
        }
    }

    private void PlaySpeakerCues(MixedModeHud hud)
    {
        while (hud.TakeSpeakerCue() is { } cue)
        {
            if (speakerUnavailable)
                continue;

            try
            {
                speaker ??= new(Apple2Bell.SampleRate, AudioChannels.Mono);
                speaker.SubmitBuffer(cue);
                if (speaker.State == SoundState.Stopped)
                    speaker.Play();
            }
            catch (NoAudioHardwareException)
            {
                speakerUnavailable = true;
            }
        }
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        sprites!.Begin(samplerState: SamplerState.PointClamp);
        if (preview.Title.Stage == TitleStage.Plates)
            DrawPlates();
        else
            DrawText(gameTime.TotalGameTime);
        sprites.End();
        base.Draw(gameTime);
    }

    private void DrawPlates()
    {
        if (displayedImage != preview.Title.Image)
        {
            preview.Title.Compose(scanlines);
            Apple2HighResolution.Decode(scanlines, pixels);
            plateTexture!.SetData(pixels);
            displayedImage = preview.Title.Image;
        }
        sprites!.Draw(plateTexture, new Rectangle(0, 0, Apple2HighResolution.Width, StartupTextView.ScreenHeight), Color.White);
    }

    private void DrawText(TimeSpan elapsed)
    {
        var cursor = preview.ShowsCursor && Apple2TextRom.FlashInverse(elapsed);
        var state = (preview.Title.Stage, preview.Creation.Step, preview.Creation.Roll, preview.Field,
            padKey, choiceIndex, preview.Revision, cursor);
        if (displayedText != state)
        {
            textView!.Update(preview, cursor, padKey, choiceIndex, controls);
            displayedText = state;
        }
        textView!.Draw(sprites!);
    }

    private bool HandlePromptKey(Keys key)
    {
        if (preview.LeavingShop)
            return true;

        var unknownCommandKey = preview.Surface?.Step is AkalabethSurfaceStep.Command or AkalabethSurfaceStep.DungeonCommand &&
            (!controls.KeyboardBindings.TryGetValue(key, out var binding) ||
                binding is StartupAction.ShopHistoryOlder or StartupAction.ShopHistoryNewer or StartupAction.Options);
        if (!unknownCommandKey && !preview.ChoosingCharacter && !preview.InShop && !preview.AnsweringCastleOffer &&
            !preview.AcknowledgingCastle && preview.CombatChoiceCount == 0)
            return false;

        // Modifier keys alone do not produce a key at the retail prompt.
        if (key is Keys.LeftShift or Keys.RightShift or Keys.LeftControl or Keys.RightControl
            or Keys.LeftAlt or Keys.RightAlt or Keys.LeftWindows or Keys.RightWindows)
            return true;

        if (!unknownCommandKey && !preview.AcknowledgingCastle &&
            controls.KeyboardBindings.TryGetValue(key, out var choiceAction) &&
            choiceAction is StartupAction.Confirm or StartupAction.Previous or StartupAction.Next
                or StartupAction.Left or StartupAction.Right)
            return false;

        if (preview.ChoosingCharacter || preview.InShop)
        {
            if (controls.KeyboardBindings.TryGetValue(key, out var action) &&
                (action == StartupAction.Exit ||
                    preview.InShop && action is StartupAction.ShopHistoryOlder or StartupAction.ShopHistoryNewer))
                return false;

            if (preview.InShop)
            {
                var shopChoice = Array.IndexOf(StartupControls.ShopKeys, key);
                if (shopChoice >= 0)
                    Choose(shopChoice);
                else
                    preview.RejectShopKey(key is >= Keys.A and <= Keys.Z ? (char)key : null);
            }
            else if (preview.Creation.Step == AkalabethCreationStep.ReviewRoll)
                Choose(key == Keys.Y ? 0 : 1);
            else if (key is Keys.F or Keys.M)
                Choose(key == Keys.F ? 0 : 1);
            return true;
        }

        if (unknownCommandKey)
        {
            if (preview.Surface!.Step == AkalabethSurfaceStep.Command)
                preview.TakeSurfaceCommand(AkalabethSurfaceAction.Unknown);
            else
                preview.TakeDungeonCommand(AkalabethDungeonAction.Unknown);
            return true;
        }
        if (preview.AnsweringCastleOffer)
        {
            Choose(key == Keys.Y ? 0 : 1);
            return true;
        }
        if (preview.AcknowledgingCastle)
        {
            Choose(0);
            return true;
        }

        var index = preview.Surface!.Step switch
        {
            AkalabethSurfaceStep.DungeonWeapon => Math.Max(0, Array.IndexOf(StartupControls.WeaponKeys, key)),
            AkalabethSurfaceStep.DungeonAxeMode => Math.Max(0, Array.IndexOf(StartupControls.AxeModeKeys, key)),
            _ => key switch
            {
                >= Keys.D1 and <= Keys.D4 => key - Keys.D1,
                >= Keys.NumPad1 and <= Keys.NumPad4 => key - Keys.NumPad1,
                _ => -1
            }
        };
        if (index >= 0)
            Choose(index);
        else
            preview.RetryAmuletChoice(key switch
            {
                >= Keys.D0 and <= Keys.D9 => key - Keys.D0,
                >= Keys.NumPad0 and <= Keys.NumPad9 => key - Keys.NumPad0,
                _ => 0
            });
        return true;
    }

    private void HandleAction(StartupAction action, bool pad)
    {
        if (preview.LeavingShop)
            return;

        if (preview.Title.Stage == TitleStage.Welcome && (action == StartupAction.Options ||
            preview.ShowingOptions && (action == StartupAction.Exit || pad && action == StartupAction.Erase)))
        {
            preview.ToggleOptions();
            choiceIndex = 0;
            return;
        }

        if (preview.InShop)
        {
            if (action == StartupAction.ShopHistoryOlder)
            {
                preview.PagePurchaseHistory(-1);
                return;
            }
            if (action == StartupAction.ShopHistoryNewer || (pad && action == StartupAction.Attack))
            {
                preview.PagePurchaseHistory(1);
                return;
            }
        }

        if (preview.Surface?.Step == AkalabethSurfaceStep.Command && !(pad && action == StartupAction.Exit))
        {
            var command = action switch
            {
                StartupAction.Previous => AkalabethSurfaceAction.North,
                StartupAction.Next or StartupAction.South => AkalabethSurfaceAction.South,
                StartupAction.Left => AkalabethSurfaceAction.West,
                StartupAction.Right => AkalabethSurfaceAction.East,
                StartupAction.Confirm => pad ? AkalabethSurfaceAction.Enter : AkalabethSurfaceAction.North,
                StartupAction.EnterLocation => AkalabethSurfaceAction.Enter,
                StartupAction.Pass => AkalabethSurfaceAction.Pass,
                StartupAction.Erase when pad => AkalabethSurfaceAction.Pass,
                StartupAction.Statistics => AkalabethSurfaceAction.Statistics,
                StartupAction.Pause => AkalabethSurfaceAction.TogglePause,
                StartupAction.Attack or StartupAction.Exit => AkalabethSurfaceAction.Attack,
                _ => (AkalabethSurfaceAction?)null
            };
            if (command is { } surfaceAction)
                preview.TakeSurfaceCommand(surfaceAction);
            return;
        }

        if (preview.Surface?.Step == AkalabethSurfaceStep.DungeonCommand && !(pad && action == StartupAction.Exit))
        {
            var command = action switch
            {
                StartupAction.Previous => AkalabethDungeonAction.Forward,
                StartupAction.Next or StartupAction.South => AkalabethDungeonAction.TurnAround,
                StartupAction.Left => AkalabethDungeonAction.TurnLeft,
                StartupAction.Right => AkalabethDungeonAction.TurnRight,
                StartupAction.Confirm => pad ? AkalabethDungeonAction.Climb : AkalabethDungeonAction.Forward,
                StartupAction.EnterLocation => AkalabethDungeonAction.Climb,
                StartupAction.Pass => AkalabethDungeonAction.Pass,
                StartupAction.Erase when pad => AkalabethDungeonAction.Pass,
                StartupAction.Statistics => AkalabethDungeonAction.Statistics,
                StartupAction.Pause => AkalabethDungeonAction.TogglePause,
                StartupAction.Attack or StartupAction.Exit => AkalabethDungeonAction.Attack,
                _ => (AkalabethDungeonAction?)null
            };
            if (command is { } dungeonAction)
                preview.TakeDungeonCommand(dungeonAction);
            return;
        }

        switch (action)
        {
            case StartupAction.Confirm:
                if (preview.ChoiceCount != 0)
                    Choose(choiceIndex);
                else if (pad && preview.Editing && (padKey >= 0 || preview.EditingCastleName))
                    ActivateKey(Math.Max(padKey, 0));
                else
                {
                    preview.Accept();
                    padKey = -1;
                }
                break;
            case StartupAction.Erase:
                preview.Erase();
                break;
            case StartupAction.Previous:
            case StartupAction.Next:
            case StartupAction.Left:
            case StartupAction.Right:
                var direction = action is StartupAction.Next or StartupAction.Right ? 1 : -1;
                var choices = preview.ChoiceCount;
                if (choices > 0)
                    choiceIndex = (choiceIndex + choices + direction) % choices;
                else if (pad && preview.Editing)
                {
                    var name = preview.EditingCastleName;
                    var count = StartupTextView.KeysFor(name).Length;
                    var distance = name && action is (StartupAction.Previous or StartupAction.Next)
                        ? StartupTextView.NameKeyColumns : 1;
                    padKey = !name && padKey < 0
                        ? (direction > 0 ? 0 : count - 1)
                        : (Math.Max(padKey, 0) + count + direction * distance) % count;
                }
                break;
            case StartupAction.Exit:
                if (!pad && preview.Restarting)
                    Choose(0);
                else
                    Exit();
                break;
        }
    }

    private void HandleClick(Point point)
    {
        if (preview.ShowingOptions)
        {
            for (var index = 0; index < preview.ChoiceCount; index++)
            {
                if (StartupTextView.OptionBounds(index).Contains(point))
                {
                    Choose(index);
                    break;
                }
            }
            return;
        }
        if (preview.Title.Stage == TitleStage.Welcome && StartupTextView.WelcomeOptionsBounds.Contains(point))
        {
            preview.ToggleOptions();
            choiceIndex = 0;
            return;
        }
        if (preview.LeavingShop || preview.Title.Continue())
            return;
        if (preview.InShop)
        {
            if (StartupTextView.ShopHistoryButtonBounds(older: true).Contains(point))
            {
                preview.PagePurchaseHistory(-1);
                return;
            }
            if (StartupTextView.ShopHistoryButtonBounds(older: false).Contains(point))
            {
                preview.PagePurchaseHistory(1);
                return;
            }
        }
        if (preview.Surface?.Step == AkalabethSurfaceStep.Command)
        {
            if (StartupTextView.SurfaceActionAt(point) is { } action)
                preview.TakeSurfaceCommand(action);
            return;
        }
        if (preview.Surface?.Step == AkalabethSurfaceStep.DungeonCommand)
        {
            if (StartupTextView.DungeonActionAt(point) is { } action)
                preview.TakeDungeonCommand(action);
            return;
        }
        if (preview.ChoiceCount > 0)
        {
            for (var index = 0; index < preview.ChoiceCount; index++)
            {
                var bounds = preview.Surface?.Step switch
                {
                    AkalabethSurfaceStep.Statistics => StartupTextView.StatisticsReturnBounds,
                    AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonAttackPause
                        => StartupTextView.DungeonChoiceBounds(index),
                    _ when preview.CombatChoiceCount > 0 => StartupTextView.DungeonChoiceBounds(index),
                    _ when preview.InCastle => StartupTextView.CastleChoiceBounds(index, preview),
                    _ when preview.ChoosingCharacter => StartupTextView.CharacterChoiceBounds(index),
                    _ when preview.InShop => StartupTextView.ShopChoiceBounds(index),
                    _ when preview.Restarting => StartupTextView.RestartBounds(preview),
                    _ => Rectangle.Empty
                };
                if (bounds.Contains(point))
                {
                    Choose(index);
                    return;
                }
            }
        }
        if (!preview.Editing || preview.EditingStatistics)
            return;

        var name = preview.EditingCastleName;
        for (var index = 0; index < StartupTextView.KeysFor(name).Length; index++)
        {
            if (StartupTextView.KeyBounds(index, name, StartupTextView.NameKeyboardTop(preview)).Contains(point))
            {
                padKey = -1;
                ActivateKey(index);
                return;
            }
        }
    }

    private void Choose(int index)
    {
        var step = preview.Creation.Step;
        var surfaceStep = preview.Surface?.Step;
        var showingOptions = preview.ShowingOptions;
        preview.Choose(index);
        choiceIndex = !preview.LeavingShop && preview.ShowingOptions == showingOptions && preview.Creation.Step == step &&
            preview.Surface?.Step == surfaceStep ? index : 0;
    }

    private void ActivateKey(int index)
    {
        var label = StartupTextView.KeysFor(preview.EditingCastleName)[index];
        switch (label)
        {
            case "Del": preview.Erase(); break;
            case "Enter": preview.Accept(); padKey = -1; break;
            case "Space": preview.Type(' '); break;
            default: preview.Type(label[0]); break;
        }
    }

    protected override void UnloadContent()
    {
        KeepGame();
        speaker?.Dispose();
        textView?.Dispose();
        plateTexture?.Dispose();
        sprites?.Dispose();
        base.UnloadContent();
    }
}
