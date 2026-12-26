using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>
/// The map of what was seen, over the whole window. Its key or button opens and closes it, or a click on the mark in the upper right corner, which
/// shows while the pointer is near the upper edge. A map larger than the window is moved with the arrows, the gamepad or the mouse.
/// </summary>
internal sealed class AutomapBox : IDisposable
{
    internal const int MarkSize = 40, PlanCell = 32;
    private const int Margin = 8, TitleHeight = 40, LineHeight = 20, TextSize = 14, ShownBelow = 80;
    private const double PixelsPerSecond = 640;

    private SpriteBatch? sprites;
    private Texture2D? texture, mark;
    private KeyboardState keys;
    private GamePadState pad;
    private MouseState mouse;
    private bool changed, padUsed, dragging;
    private Vector2 corner;
    private Point drawnWindow;

    internal bool IsOpen { get; private set; }

    /// <summary>Notes what is down while something else takes the input.</summary>
    internal void Wait() => (keys, pad, mouse) = (Keyboard.GetState(), GamePad.GetState(PlayerIndex.One), Mouse.GetState());

    /// <summary>Whether the map is open, or takes this moment's input.</summary>
    internal bool Update(ScaledGame game, double seconds)
    {
        var (lastKeys, lastPad, lastMouse) = (keys, pad, mouse);
        Wait();
        var takes = IsOpen;
        if (!game.IsActive)
            return takes;
        var window = game.BackBuffer;
        var clicked = mouse.LeftButton == ButtonState.Pressed && lastMouse.LeftButton == ButtonState.Released;
        var onMark = clicked && ShowsMark(window) && MarkPlace(window).Contains(mouse.Position);
        var byPad = PadPressed(StartupAction.Map);
        if (!IsOpen)
        {
            if (game.Automap is not { IsRunning: true } || !(KeyPressed(StartupAction.Map) || byPad || onMark))
                return false;
            (IsOpen, changed, padUsed, dragging) = (true, true, byPad, false);
            Centre(game);
            return true;
        }
        if (KeyPressed(StartupAction.Map) || KeyPressed(StartupAction.Exit) || byPad || PadPressed(StartupAction.Exit) || PadPressed(StartupAction.Erase) || onMark)
        {
            IsOpen = false;
            return true;
        }
        var step = Vector2.Zero;
        if (Held(StartupAction.Left)) step.X--;
        if (Held(StartupAction.Right)) step.X++;
        if (Held(StartupAction.Previous)) step.Y--;
        if (Held(StartupAction.Next)) step.Y++;
        step += pad.ThumbSticks.Left * new Vector2(1, -1);
        step *= (float)(PixelsPerSecond * seconds);
        step.Y += (lastMouse.ScrollWheelValue - mouse.ScrollWheelValue) / 2;
        dragging = clicked || dragging && mouse.LeftButton == ButtonState.Pressed;
        if (dragging && !clicked)
            step -= (mouse.Position - lastMouse.Position).ToVector2() / Scale(window);
        if (step != Vector2.Zero)
            Move(game, corner + step);
        return takes;

        bool KeyPressed(StartupAction action) => keys.IsKeyDown(game.Controls.KeyFor(action)) && lastKeys.IsKeyUp(game.Controls.KeyFor(action));
        bool PadPressed(StartupAction action) => pad.IsButtonDown(game.Controls.ButtonFor(action)) && lastPad.IsButtonUp(game.Controls.ButtonFor(action));
        bool Held(StartupAction action)
        {
            if (pad.IsButtonDown(game.Controls.ButtonFor(action)))
                changed |= !padUsed && (padUsed = true);
            else if (keys.IsKeyDown(game.Controls.KeyFor(action)))
                changed |= padUsed && !(padUsed = false);
            else
                return false;
            return true;
        }
    }

    /// <summary>The part of the window that the map has, in its own pixels.</summary>
    internal static Point ViewSize(Point window)
    {
        var scale = Scale(window);
        return new(window.X / scale - 2 * Margin, window.Y / scale - TitleHeight - 2 * LineHeight - Margin);
    }

    /// <summary>The upper left corner of what is shown of a map: inside it, or so that a small map stands in the middle.</summary>
    internal static Vector2 Limit(Vector2 corner, Point map, Point view) => new(Limit(corner.X, map.X, view.X), Limit(corner.Y, map.Y, view.Y));
    private static float Limit(float corner, int map, int view) => map <= view ? (map - view) / 2 : Math.Clamp(corner, 0, map - view);

    private static Point MapSize(ScaledGame game, AutomapPlace place)
    {
        var size = place.IsDungeon ? PlanCell : game.MapArt.TileSize;
        return new(place.Width * size, place.Height * size);
    }

    private void Centre(ScaledGame game)
    {
        if (game.Automap!.Position is not { } here)
            return;
        var size = here.Place.IsDungeon ? PlanCell : game.MapArt.TileSize;
        var view = ViewSize(game.BackBuffer);
        Move(game, new((here.X + 0.5f) * size - view.X / 2, (here.Y + 0.5f) * size - view.Y / 2));
    }

    private void Move(ScaledGame game, Vector2 to)
    {
        if (game.Automap!.Position is not { } here)
            return;
        to = Limit(to, MapSize(game, here.Place), ViewSize(game.BackBuffer));
        changed |= to.ToPoint() != corner.ToPoint();
        corner = to;
    }

    internal void Draw(ScaledGame game)
    {
        var window = game.BackBuffer;
        var showsMark = game.IsActive && game.Automap is { IsRunning: true } && ShowsMark(window);
        if (!IsOpen && !showsMark)
            return;
        sprites ??= new(game.GraphicsDevice);
        sprites.Begin(samplerState: SamplerState.PointClamp);
        if (IsOpen)
        {
            var (scale, size) = (Scale(window), new Point(window.X / Scale(window), window.Y / Scale(window)));
            if (window != drawnWindow)
            {
                Move(game, corner);
                (drawnWindow, changed) = (window, true);
            }
            if (texture is null || (texture.Width, texture.Height) != (size.X, size.Y))
            {
                texture?.Dispose();
                texture = new(game.GraphicsDevice, size.X, size.Y);
                changed = true;
            }
            if (changed)
            {
                var pixels = Compose(game, size, window);
                game.Look?.Apply(System.Runtime.InteropServices.MemoryMarshal.Cast<uint, Color>(pixels.AsSpan()));
                texture.SetData(pixels);
            }
            changed = false;
            sprites.Draw(texture, new Rectangle(0, 0, size.X * scale, size.Y * scale), Color.White);
        }
        if (IsOpen || showsMark)
        {
            if (mark is null)
            {
                mark = new(game.GraphicsDevice, MarkSize, MarkSize);
                mark.SetData(DrawMark());
            }
            sprites.Draw(mark, MarkPlace(window), Color.White);
        }
        sprites.End();
    }

    private bool ShowsMark(Point window) => IsOpen || mouse.Y >= 0 && mouse.Y < ShownBelow * Scale(window) && mouse.X >= 0 && mouse.X < window.X;
    private static int Scale(Point window) => Math.Max(1, window.Y / 900);

    /// <summary>Beside the place of the mark that asks whether to quit.</summary>
    internal static Rectangle MarkPlace(Point window)
    {
        var left = LeaveBox.MarkPlace(window);
        return new(left.X - MarkSize * Scale(window), 0, MarkSize * Scale(window), MarkSize * Scale(window));
    }

    // Drawing

    private uint[] Compose(ScaledGame game, Point size, Point window)
    {
        var position = game.Automap!.Position;
        using var bitmap = new SKBitmap(new SKImageInfo(size.X, size.Y, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true };
        using var typeface = SKTypeface.FromFamilyName("monospace");
        using var font = new SKFont(typeface, TextSize);
        canvas.Clear(new SKColor(20, 20, 20));
        Text(position is null ? Launcher.Own("map-none") : position.Place.IsDungeon ? Launcher.Own("map-level", position.Place.Level) : Launcher.Own("map-title"),
            26, SKColors.White);
        Text(Launcher.Own("map-help", Name(StartupAction.Previous), Name(StartupAction.Next), Name(StartupAction.Left), Name(StartupAction.Right)),
            size.Y - LineHeight - 5, new(200, 200, 200));
        Text(Launcher.Own("map-close", Name(StartupAction.Map), Name(StartupAction.Exit)), size.Y - 5, new(200, 200, 200));
        var view = ViewSize(window);
        paint.Color = SKColors.Black;
        canvas.DrawRect(Margin, TitleHeight, view.X, view.Y, paint);
        if (position is not null)
        {
            canvas.ClipRect(new(Margin, TitleHeight, Margin + view.X, TitleHeight + view.Y));
            canvas.Translate(Margin - (int)corner.X, TitleHeight - (int)corner.Y);
            if (position.Place.IsDungeon)
                AutomapPlan.Draw(canvas, game.Automap, position, PlanCell);
            else
                DrawTiles(canvas, game, position, view);
        }
        canvas.Flush();
        return System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(bitmap.GetPixelSpan()).ToArray();

        string Name(StartupAction action) => padUsed ? game.Controls.PadLabel(action) : game.Controls.KeyboardLabel(action);

        void Text(string text, float y, SKColor color)
        {
            paint.Color = color;
            canvas.DrawText(text, Margin, y, SKTextAlign.Left, font, paint);
        }
    }

    private void DrawTiles(SKCanvas canvas, ScaledGame game, AutomapPosition position, Point view)
    {
        var (map, art, place) = (game.Automap!, game.MapArt, position.Place);
        var size = art.TileSize;
        var pictures = new Dictionary<uint[], SKBitmap>(ReferenceEqualityComparer.Instance);
        for (var y = Math.Max(0, (int)corner.Y / size); y < place.Height && y * size < corner.Y + view.Y; y++)
            for (var x = Math.Max(0, (int)corner.X / size); x < place.Width && x * size < corner.X + view.X; x++)
            {
                if (map[place, x, y] is null)
                    continue;
                var pixels = art.Tile(map, place, x, y);
                if (!pictures.TryGetValue(pixels, out var picture))
                {
                    picture = new(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Opaque));
                    pixels.AsSpan().CopyTo(System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(picture.GetPixelSpan()));
                    pictures.Add(pixels, picture);
                }
                canvas.DrawBitmap(picture, x * size, y * size);
            }
        foreach (var picture in pictures.Values)
            picture.Dispose();
        AutomapPlan.Frame(canvas, position, size);
    }

    /// <summary>A folded map.</summary>
    private static uint[] DrawMark()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(MarkSize, MarkSize, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White, StrokeWidth = 2, IsStroke = true, StrokeJoin = SKStrokeJoin.Round };
        canvas.Clear(new SKColor(60, 60, 60));
        using var path = new SKPath();
        path.AddPoly([new(9, 13), new(16, 10), new(24, 13), new(31, 10), new(31, 27), new(24, 30), new(16, 27), new(9, 30)]);
        canvas.DrawPath(path, paint);
        canvas.DrawLine(16, 10, 16, 27, paint);
        canvas.DrawLine(24, 13, 24, 30, paint);
        canvas.Flush();
        return System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(bitmap.GetPixelSpan()).ToArray();
    }

    public void Dispose()
    {
        texture?.Dispose();
        mark?.Dispose();
        sprites?.Dispose();
    }
}
