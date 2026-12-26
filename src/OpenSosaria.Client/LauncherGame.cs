using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>The launcher's window: draws the pages of a <see cref="Launcher"/> and turns keys, clicks and buttons into its actions.</summary>
internal sealed class LauncherGame : ScaledGame
{
    private const int TextSize = 16, TitleSize = 26, TextRise = 17, WheelLines = 3, WheelNotch = 120;
    private const double RepeatDelay = 0.4, RepeatInterval = 0.06;
    /// <summary>How long a new key or button is waited for. Every key can be one, so none of them stops the wait.</summary>
    private const double CaptureSeconds = 6;
    private static readonly SKColor Plain = new(200, 200, 200), Bright = SKColors.White, Dim = new(130, 130, 130),
        FocusBack = new(0, 90, 90), Notice = new(255, 210, 110), BarBack = new(45, 45, 45);

    private readonly Launcher launcher;
    private readonly SKBitmap bitmap = new(new SKImageInfo(LauncherLayout.Width, LauncherLayout.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKCanvas canvas;
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKTypeface typeface = SKTypeface.FromFamilyName("monospace");
    private readonly SKFont font, titleFont;
    private SpriteBatch? sprites;
    private Texture2D? texture;
    private LauncherLayout layout = new(new("", []), _ => 0);
    private int shownRevision = -1, scroll, wheel;
    private bool padUsed, shownPad;
    private (Func<bool> IsDown, Action Act, double Wait)? held;
    private double captureRest;
    private KeyboardState captureKeys;
    private GamePadState capturePad;
    private Keys pressed;

    internal LauncherGame(GameLibrary library, string? message) : base(LauncherLayout.Width, LauncherLayout.Height)
    {
        launcher = new(library, ClientSettings.Current, controls, message) { WindowChanged = ApplyWindow };
        canvas = new(bitmap);
        font = new(typeface, TextSize);
        titleFont = new(typeface, TitleSize);
        Window.Title = Launcher.Own("title");
    }

    /// <summary>Whether a game was chosen. Its name is in the settings.</summary>
    internal bool Plays => launcher.Outcome == LauncherOutcome.Play;

    private protected override bool AsksToLeave => false;

    private protected override bool KeepsTime => true;

    private protected override void WindowChanged() => launcher.Refresh();

    protected override void LoadContent()
    {
        sprites = new(GraphicsDevice);
        texture = new(GraphicsDevice, LauncherLayout.Width, LauncherLayout.Height);
        wheel = Mouse.GetState().ScrollWheelValue;
    }

    private protected override void Advance(GameTime gameTime)
    {
        var seconds = gameTime.ElapsedGameTime.TotalSeconds;
        launcher.Update();
        if (launcher.Capturing is null)
        {
            controls.Poll(IsActive, key => { pressed = key; return false; }, HandleAction, Click);
            Repeat(seconds);
            (captureKeys, capturePad, captureRest) = (Keyboard.GetState(), GamePad.GetState(PlayerIndex.One), CaptureSeconds);
        }
        else
        {
            held = null;
            // Only notes what is down, so that the new key does nothing else.
            controls.Poll(false, _ => false, (_, _) => { }, _ => { });
            CaptureInput(seconds);
        }
        Wheel();
        if (launcher.Outcome != LauncherOutcome.Open)
            Exit();
    }

    private void HandleAction(StartupAction action, bool pad)
    {
        padUsed = pad;
        var key = pressed;
        Func<bool> isDown = pad ? () => controls.PadBindings.ContainsValue(action) &&
            GamePad.GetState(PlayerIndex.One).IsButtonDown(controls.ButtonFor(action)) : () => controls.IsDown(key);
        var page = layout.ListHeight / LauncherLayout.LineHeight - 2;
        switch (action)
        {
            case StartupAction.Previous: Hold(() => launcher.Move(-1)); break;
            case StartupAction.Next: Hold(() => launcher.Move(1)); break;
            case StartupAction.ShopHistoryOlder: Hold(() => launcher.MoveFar(-page)); break;
            case StartupAction.ShopHistoryNewer:
            case StartupAction.Attack when pad: Hold(() => launcher.MoveFar(page)); break;
            case StartupAction.Left: launcher.Change(-1); break;
            case StartupAction.Right: launcher.Change(1); break;
            case StartupAction.Confirm or StartupAction.Pass: launcher.Activate(); break;
            case StartupAction.Exit or StartupAction.Erase: launcher.Back(); break;
        }

        void Hold(Action act)
        {
            act();
            held = (isDown, act, RepeatDelay);
        }
    }

    private void Repeat(double seconds)
    {
        if (held is not { } key)
            return;
        if (!IsActive || !key.IsDown())
            held = null;
        else if (key.Wait > seconds)
            held = key with { Wait = key.Wait - seconds };
        else
        {
            key.Act();
            held = key with { Wait = RepeatInterval };
        }
    }

    private void Click(Point point)
    {
        padUsed = false;
        if (layout.At(point, scroll) is { } hit)
            launcher.Click(hit.Row, hit.Change);
        else if (layout.Scrolls && point.X >= LauncherLayout.BarLeft - 8 && point.Y >= LauncherLayout.ListTop && point.Y < layout.ListBottom)
        {
            var share = (point.Y - LauncherLayout.ListTop) / (double)layout.ListHeight;
            ScrollBy((int)(share * layout.ContentHeight) - layout.ListHeight / 2 - scroll);
        }
    }

    private void Wheel()
    {
        var now = Mouse.GetState().ScrollWheelValue;
        if (IsActive && now != wheel)
            ScrollBy((wheel - now) * WheelLines * LauncherLayout.LineHeight / WheelNotch);
        wheel = now;
    }

    private void ScrollBy(int pixels)
    {
        var line = LauncherLayout.LineHeight;
        scroll = Math.Clamp((int)Math.Round((scroll + pixels) / (double)line) * line, 0, layout.LargestScroll);
        Render();
    }

    private void CaptureInput(double seconds)
    {
        var (keys, pad, waiting) = (Keyboard.GetState(), GamePad.GetState(PlayerIndex.One), launcher.Capturing!.Value);
        captureRest -= seconds;
        if (captureRest <= 0 || Mouse.GetState().LeftButton == ButtonState.Pressed && captureRest < CaptureSeconds - 0.5)
            launcher.StopCapturing();
        else if (IsActive && !waiting.Pad)
        {
            foreach (var key in keys.GetPressedKeys().Where(captureKeys.IsKeyUp).Take(1))
                launcher.Capture(key);
        }
        else if (IsActive)
            foreach (var button in StartupControls.PadButtons.Where(button => pad.IsButtonDown(button) && capturePad.IsButtonUp(button)).Take(1))
                launcher.Capture(button);
        (captureKeys, capturePad) = (keys, pad);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (shownRevision != launcher.Revision || shownPad != padUsed)
        {
            layout = new(launcher.Page, Measure, launcher.Message ??
                (launcher.Focus < launcher.Page.Rows.Count ? launcher.Page.Rows[launcher.Focus].Help : null) ?? "");
            scroll = layout.ScrollTo(launcher.Focus, scroll);
            (shownRevision, shownPad) = (launcher.Revision, padUsed);
            Render();
        }
        GraphicsDevice.Clear(Color.Black);
        sprites!.Begin(samplerState: SamplerState.PointClamp);
        sprites.Draw(texture, Vector2.Zero, Color.White);
        sprites.End();
        base.Draw(gameTime);
    }

    private void Render()
    {
        canvas.Clear(SKColors.Black);
        paint.Color = Bright;
        canvas.DrawText(launcher.Page.Title, LauncherLayout.Margin, 44, SKTextAlign.Left, titleFont, paint);
        foreach (var line in layout.InSight(scroll))
        {
            var takesFocus = launcher.Page.Rows[line.Row].TakesFocus;
            if (takesFocus && line.Row == launcher.Focus)
                Box(LauncherLayout.Margin - 8, line.Top, LauncherLayout.TextWidth + 16, LauncherLayout.LineHeight, FocusBack);
            var color = !takesFocus ? Dim : line.Row == launcher.Focus ? Bright : Plain;
            Text(line.Text, LauncherLayout.Margin, line.Top, color);
            if (line.Value is null)
                continue;
            var arrows = launcher.Page.Rows[line.Row].Change is not null;
            Text(line.Value, LauncherLayout.ValueLeft + (arrows ? LauncherLayout.ArrowWidth : 0), line.Top, color);
            if (!line.HasArrows)
                continue;
            Text("<", LauncherLayout.ValueLeft, line.Top, color);
            Text(">", LauncherLayout.ValueLeft + LauncherLayout.ArrowWidth + font.MeasureText(line.Value) + 12, line.Top, color);
        }
        if (layout.Scrolls)
        {
            Box(LauncherLayout.BarLeft, LauncherLayout.ListTop, 8, layout.ListHeight, BarBack);
            Box(LauncherLayout.BarLeft, LauncherLayout.ListTop + layout.ListHeight * scroll / layout.ContentHeight, 8,
                layout.ListHeight * layout.ListHeight / layout.ContentHeight, Dim);
        }
        for (var index = 0; index < layout.Foot.Count; index++)
            Text(layout.Foot[index], LauncherLayout.Margin, layout.FootTop + index * LauncherLayout.LineHeight, launcher.Message is null ? Plain : Notice);
        Text(Prompt(), LauncherLayout.Margin, LauncherLayout.Height - LauncherLayout.LineHeight - 8, Dim);
        texture!.SetData(bitmap.Bytes);
    }

    private string Prompt()
    {
        string Name(StartupAction action) => padUsed ? controls.PadLabel(action) : controls.KeyboardLabel(action);
        return launcher.Capturing is not null ? Launcher.Own("prompt-capture") :
            Launcher.Own("prompt", Name(StartupAction.Previous), Name(StartupAction.Next), Name(StartupAction.Left), Name(StartupAction.Right),
                Name(StartupAction.Confirm), Name(StartupAction.Exit));
    }

    private float Measure(string text) => font.MeasureText(text);

    private void Text(string text, float x, int top, SKColor color)
    {
        paint.Color = color;
        canvas.DrawText(text, x, top + TextRise, SKTextAlign.Left, font, paint);
    }

    private void Box(int x, int y, int width, int height, SKColor color)
    {
        paint.Color = color;
        canvas.DrawRect(x, y, width, height, paint);
    }

    protected override void UnloadContent()
    {
        texture?.Dispose();
        sprites?.Dispose();
        base.UnloadContent();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            font.Dispose();
            titleFont.Dispose();
            typeface.Dispose();
            paint.Dispose();
            canvas.Dispose();
            bitmap.Dispose();
        }
        base.Dispose(disposing);
    }
}
