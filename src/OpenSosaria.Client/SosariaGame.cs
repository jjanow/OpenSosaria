using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSosaria.Client;

internal sealed class SosariaGame : Game
{
    private readonly StartupPreview? preview;
    private readonly StartupControls controls = new();
    private readonly byte[] scanlines = new byte[Data.Apple2TitlePack.PlateBytes];
    private readonly Color[] pixels = new Color[Apple2HighResolution.Width * Apple2HighResolution.Height];
    private SpriteBatch? sprites;
    private Texture2D? plateTexture;
    private StartupTextView? textView;
    private (int Plate, int BytesWritten)? displayedImage;
    private (TitleStage Stage, Core.AkalabethCreationStep Step, Core.AkalabethRoll? Roll, string Field,
        int Key, int Choice, int Purchases, bool ShopOpen, bool Cursor)? displayedText;
    private int padKey = -1;
    private int choiceIndex;

    public SosariaGame(StartupPreview? preview = null)
    {
        this.preview = preview;
        var graphics = new GraphicsDeviceManager(this);
        if (preview is not null)
        {
            graphics.PreferredBackBufferWidth = Apple2HighResolution.Width;
            graphics.PreferredBackBufferHeight = StartupTextView.Height;
            Window.TextInput += (_, input) =>
            {
                if (IsActive)
                    preview.Type(input.Character);
            };
        }
        Window.Title = preview is null ? "OpenSosaria" : "OpenSosaria | Title preview";
        IsMouseVisible = true;
    }

    protected override void LoadContent()
    {
        if (preview is null)
            return;
        sprites = new(GraphicsDevice);
        plateTexture = new(GraphicsDevice, Apple2HighResolution.Width, Apple2HighResolution.Height);
        textView = new(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        if (preview is not null)
        {
            preview.Title.Advance(gameTime.ElapsedGameTime);
            controls.Poll(IsActive, HandleAction, HandleClick);
        }
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        if (preview is not null)
        {
            sprites!.Begin(samplerState: SamplerState.PointClamp);
            if (preview.Title.Stage == TitleStage.Plates)
                DrawPlates();
            else
                DrawText(gameTime.TotalGameTime);
            sprites.End();
        }
        base.Draw(gameTime);
    }

    private void DrawPlates()
    {
        if (displayedImage != preview!.Title.Image)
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
        var cursor = (preview!.Title.Stage == TitleStage.Welcome || preview.Editing) &&
            elapsed.TotalMilliseconds % 1000 < 500;
        var state = (preview.Title.Stage, preview.Creation.Step, preview.Creation.Roll, preview.Field,
            padKey, choiceIndex, preview.PurchaseAttempts, preview.Shop is { IsOpen: true }, cursor);
        if (displayedText != state)
        {
            var confirm = controls.PadBindings.First(binding => binding.Value == StartupAction.Confirm).Key;
            textView!.Update(preview, cursor, padKey, choiceIndex, confirm.ToString());
            displayedText = state;
        }
        textView!.Draw(sprites!);
    }

    private void HandleAction(StartupAction action, bool pad)
    {
        switch (action)
        {
            case StartupAction.Confirm:
                if (preview!.ChoiceCount != 0)
                    Choose(choiceIndex);
                else if (pad && preview.Editing && padKey >= 0)
                    ActivateKey(padKey);
                else
                    preview.Accept();
                break;
            case StartupAction.Erase:
                preview!.Erase();
                break;
            case StartupAction.Previous:
            case StartupAction.Next:
                var direction = action == StartupAction.Next ? 1 : -1;
                var choices = preview!.ChoiceCount;
                if (choices > 0)
                    choiceIndex = (choiceIndex + choices + direction) % choices;
                else if (pad && preview.Editing)
                {
                    var count = StartupTextView.KeyLabels.Length;
                    padKey = padKey < 0 ? (direction > 0 ? 0 : count - 1) : (padKey + count + direction) % count;
                }
                break;
            case StartupAction.Exit:
                Exit();
                break;
        }
    }

    private void HandleClick(Point point)
    {
        if (preview!.Title.Continue())
            return;
        if (preview.ChoiceCount > 0)
        {
            for (var index = 0; index < preview.ChoiceCount; index++)
            {
                if (StartupTextView.ChoiceBounds(index).Contains(point))
                {
                    Choose(index);
                    return;
                }
            }
        }
        if (!preview.Editing)
            return;

        for (var index = 0; index < StartupTextView.KeyLabels.Length; index++)
        {
            if (StartupTextView.KeyBounds(index).Contains(point))
            {
                padKey = -1;
                ActivateKey(index);
                return;
            }
        }
    }

    private void Choose(int index)
    {
        var step = preview!.Creation.Step;
        preview.Choose(index);
        choiceIndex = preview.Creation.Step == step && preview.ChoiceCount > 0 ? index : 0;
    }

    private void ActivateKey(int index)
    {
        var label = StartupTextView.KeyLabels[index];
        switch (label)
        {
            case "Del": preview!.Erase(); break;
            case "Enter": preview!.Accept(); padKey = -1; break;
            default: preview!.Type(label[0]); break;
        }
    }

    protected override void UnloadContent()
    {
        textView?.Dispose();
        plateTexture?.Dispose();
        sprites?.Dispose();
        base.UnloadContent();
    }
}
