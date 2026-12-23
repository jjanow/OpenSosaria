using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>
/// The question whether to quit, over whatever a game shows. F10 opens it, or holding the gamepad's button for Escape, or on the
/// full screen, where the window has no frame, a click on the mark in the upper right corner.
/// </summary>
internal sealed class LeaveBox : IDisposable
{
    internal const double HoldSeconds = 1;
    internal const int Width = 480, Height = 168, MarkSize = 40;
    private const int ButtonTop = 112, ButtonWidth = 200, ButtonHeight = 36, TextSize = 16, ShownBelow = 80;
    internal static readonly Rectangle Stay = new(24, ButtonTop, ButtonWidth, ButtonHeight), Quit = new(256, ButtonTop, ButtonWidth, ButtonHeight);

    private SpriteBatch? sprites;
    private Texture2D? box, mark;
    private KeyboardState keys;
    private GamePadState pad;
    private MouseState mouse;
    private double heldSeconds;
    private bool open, onQuit, changed = true;

    internal bool IsOpen => open;

    /// <summary>Whether the box is open, or takes this moment's input.</summary>
    internal bool Update(ScaledGame game, double seconds)
    {
        var (nowKeys, nowPad, nowMouse) = (Keyboard.GetState(), GamePad.GetState(PlayerIndex.One), Mouse.GetState());
        var takes = open;
        if (game.IsActive)
        {
            bool Pressed(Keys key) => nowKeys.IsKeyDown(key) && keys.IsKeyUp(key);
            bool Action(StartupAction action) => Pressed(game.Controls.KeyFor(action)) || PadPressed(action);
            bool PadPressed(StartupAction action) =>
                nowPad.IsButtonDown(game.Controls.ButtonFor(action)) && pad.IsButtonUp(game.Controls.ButtonFor(action));
            var clicked = nowMouse.LeftButton == ButtonState.Pressed && mouse.LeftButton == ButtonState.Released;

            heldSeconds = nowPad.IsButtonDown(game.Controls.ButtonFor(StartupAction.Exit)) ? heldSeconds + seconds : 0;
            if (!open)
            {
                if (Pressed(ScaledGame.LeaveKey) || heldSeconds >= HoldSeconds && heldSeconds - seconds < HoldSeconds ||
                    clicked && ShowsMark(nowMouse, game.BackBuffer) && MarkPlace(game.BackBuffer).Contains(nowMouse.Position))
                    (open, onQuit, changed, takes) = (true, false, true, true);
            }
            else if (clicked)
            {
                var place = BoxPlace(game.BackBuffer);
                var point = new Point((nowMouse.X - place.X) * Width / place.Width, (nowMouse.Y - place.Y) * Height / place.Height);
                if (Quit.Contains(point))
                    game.Exit();
                else if (Stay.Contains(point))
                    open = false;
            }
            else if (Pressed(ScaledGame.LeaveKey) || Action(StartupAction.Exit) || PadPressed(StartupAction.Erase))
                open = false;
            else if (Action(StartupAction.Left) || Action(StartupAction.Right) || Action(StartupAction.Previous) || Action(StartupAction.Next))
                (onQuit, changed) = (!onQuit, true);
            else if (Action(StartupAction.Confirm))
            {
                if (onQuit)
                    game.Exit();
                open = false;
            }
        }
        (keys, pad, mouse) = (nowKeys, nowPad, nowMouse);
        return takes;
    }

    internal void Draw(ScaledGame game)
    {
        var showsMark = !open && game.IsActive && ShowsMark(mouse, game.BackBuffer);
        if (!open && !showsMark)
            return;
        sprites ??= new(game.GraphicsDevice);
        sprites.Begin(samplerState: SamplerState.LinearClamp);
        if (open)
        {
            box ??= new(game.GraphicsDevice, Width, Height);
            if (changed)
                box.SetData(DrawBox(onQuit));
            changed = false;
            sprites.Draw(box, BoxPlace(game.BackBuffer), Color.White);
        }
        else
        {
            if (mark is null)
            {
                mark = new(game.GraphicsDevice, MarkSize, MarkSize);
                mark.SetData(DrawMark());
            }
            sprites.Draw(mark, MarkPlace(game.BackBuffer), Color.White);
        }
        sprites.End();
    }

    /// <summary>The mark shows only on the full screen, while the pointer is near the upper edge.</summary>
    private static bool ShowsMark(MouseState mouse, Point window) =>
        ClientSettings.Current.FullScreen && mouse.Y >= 0 && mouse.Y < ShownBelow * Scale(window);

    private static int Scale(Point window) => Math.Max(1, window.Y / 900);

    internal static Rectangle MarkPlace(Point window) =>
        new(window.X - MarkSize * Scale(window), 0, MarkSize * Scale(window), MarkSize * Scale(window));

    internal static Rectangle BoxPlace(Point window)
    {
        var scale = Scale(window);
        return new((window.X - Width * scale) / 2, (window.Y - Height * scale) / 2, Width * scale, Height * scale);
    }

    private static byte[] DrawBox(bool onQuit) => Render(Width, Height, (canvas, paint, font) =>
    {
        canvas.Clear(new SKColor(130, 130, 130));
        Box(new(2, 2, Width - 4, Height - 4), new(20, 20, 20));
        Text(Launcher.Own("leave"), 24, 42, SKColors.White);
        Text(Launcher.Own("leave-help"), 24, 74, new(200, 200, 200));
        Button(Stay, Launcher.Own("leave-stay"), !onQuit);
        Button(Quit, Launcher.Own("leave-quit"), onQuit);

        void Button(Rectangle bounds, string label, bool focused)
        {
            Box(bounds, focused ? new(0, 110, 110) : new(60, 60, 60));
            Text(label, bounds.X + 12, bounds.Y + 24, SKColors.White);
        }

        void Box(Rectangle bounds, SKColor color)
        {
            paint.Color = color;
            canvas.DrawRect(bounds.X, bounds.Y, bounds.Width, bounds.Height, paint);
        }

        void Text(string text, float x, float y, SKColor color)
        {
            paint.Color = color;
            canvas.DrawText(text, x, y, SKTextAlign.Left, font, paint);
        }
    });

    private static byte[] DrawMark() => Render(MarkSize, MarkSize, (canvas, paint, _) =>
    {
        const int edge = 12;
        canvas.Clear(new SKColor(60, 60, 60));
        (paint.Color, paint.StrokeWidth) = (SKColors.White, 3);
        canvas.DrawLine(edge, edge, MarkSize - edge, MarkSize - edge, paint);
        canvas.DrawLine(MarkSize - edge, edge, edge, MarkSize - edge, paint);
    });

    private static byte[] Render(int width, int height, Action<SKCanvas, SKPaint, SKFont> draw)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true };
        using var typeface = SKTypeface.FromFamilyName("monospace");
        using var font = new SKFont(typeface, TextSize);
        draw(canvas, paint, font);
        return bitmap.Bytes;
    }

    public void Dispose()
    {
        box?.Dispose();
        mark?.Dispose();
        sprites?.Dispose();
    }
}
