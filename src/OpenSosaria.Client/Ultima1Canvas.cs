using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed class Ultima1Canvas : IDisposable
{
    internal const int Width = 1008;
    internal const int Height = 664;
    private const int SurfacePlayerFrame = 10;
    internal static readonly SKColor Ink = new(239, 234, 216);
    internal static readonly SKColor Muted = new(174, 183, 176);
    internal static readonly SKColor Brass = new(232, 189, 109);
    internal static readonly SKColor Panel = new(28, 40, 43);
    private static readonly SKColor Background = new(18, 27, 30);
    private static readonly SKColor Border = new(65, 78, 79);
    private static readonly SKColor[] EgaPalette =
    [
        new(0, 0, 0), new(0, 0, 170), new(0, 170, 0), new(0, 170, 170),
        new(170, 0, 0), new(170, 0, 170), new(170, 85, 0), new(170, 170, 170),
        new(85, 85, 85), new(85, 85, 255), new(85, 255, 85), new(85, 255, 255),
        new(255, 85, 85), new(255, 85, 255), new(255, 255, 85), new(255, 255, 255)
    ];

    private readonly Texture2D texture;
    private readonly SKBitmap bitmap = new(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKCanvas canvas;
    private readonly SKTypeface sans = SKTypeface.FromFamilyName("sans-serif");
    private readonly SKTypeface serif = SKTypeface.FromFamilyName("serif");
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKFont body;
    private readonly SKFont heading;
    private readonly SKImage castle;
    private readonly SKImage overworld;
    private readonly SKImage settlement;
    private readonly SKImage chamber;
    private readonly SKImage ending;

    internal Ultima1Canvas(GraphicsDevice device, Ultima1DosArt art)
    {
        texture = new(device, Width, Height);
        canvas = new(bitmap);
        body = new(sans, 16);
        heading = new(serif, 36);
        castle = LoadArt(art.Castle);
        overworld = LoadArt(art.Overworld);
        settlement = LoadArt(art.Settlement);
        chamber = LoadArt(art.Chamber);
        ending = LoadArt(art.Ending);
    }

    internal void Clear() => canvas.Clear(Background);

    internal void Commit() => texture.SetData(bitmap.Bytes);

    internal void Draw(SpriteBatch batch) => batch.Draw(texture, Vector2.Zero, Color.White);

    internal void Text(string text, int x, int baseline, SKColor? color = null, bool title = false)
    {
        paint.Color = color ?? Ink;
        canvas.DrawText(text, x, baseline, SKTextAlign.Left, title ? heading : body, paint);
    }

    internal int Measure(string text) => (int)Math.Ceiling(body.MeasureText(text));

    internal void Fill(Rectangle bounds, SKColor color)
    {
        paint.Color = color;
        canvas.DrawRect(Bounds(bounds), paint);
    }

    internal void Line(float x1, float y1, float x2, float y2, SKColor color)
    {
        paint.Color = color;
        canvas.DrawLine(x1, y1, x2, y2, paint);
    }

    internal void Disc(Point center, float radius, SKColor color)
    {
        paint.Color = color;
        canvas.DrawCircle(center.X, center.Y, radius, paint);
    }

    internal void Frame(Rectangle bounds, SKColor color)
    {
        Fill(bounds, Border);
        bounds.Inflate(-1, -1);
        Fill(bounds, color);
    }

    internal void Button(Rectangle bounds, string label, bool focused, bool enabled, string? shortcut = null)
    {
        Frame(bounds, focused ? new SKColor(74, 66, 43) : Panel);
        if (focused)
            Fill(new(bounds.X, bounds.Y, 3, bounds.Height), Brass);
        var x = bounds.X + 10;
        if (shortcut is not null)
        {
            Text(shortcut, x, bounds.Center.Y + 5, Brass);
            x += Math.Max(22, Measure(shortcut) + 8);
        }
        Text(label, x, bounds.Center.Y + 5, enabled ? Ink : Muted);
    }

    internal void Castle(Rectangle bounds) =>
        canvas.DrawImage(castle, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));

    internal void Ending(Rectangle bounds) =>
        canvas.DrawImage(ending, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));

    internal void ChamberTile(int frame, Rectangle bounds)
    {
        if (frame == Ultima1MondainEncounter.PlayerFrame)
            DrawTile(overworld, SurfacePlayerFrame, bounds);
        else if (frame > 0)
            DrawTile(chamber, frame - 1, bounds);
    }

    internal void Tile(ushort frame, Rectangle bounds, bool indoors) =>
        DrawTile(indoors ? settlement : overworld, frame, bounds);

    private void DrawTile(SKImage atlas, int frame, Rectangle bounds)
    {
        var size = atlas.Width;
        if (frame >= atlas.Height / size)
            return;
        canvas.DrawImage(atlas, new SKRect(0, frame * size, size, (frame + 1) * size),
            Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    internal IEnumerable<string> Wrap(IEnumerable<string> lines, int width)
    {
        foreach (var block in lines)
        foreach (var line in block.Replace("\r", "").Split('\n'))
        {
            var remaining = line.Trim();
            while (Measure(remaining) > width)
            {
                var end = remaining.Length - 1;
                while (end > 1 && Measure(remaining[..end]) > width)
                    end--;
                var space = remaining.LastIndexOf(' ', end);
                if (space > 0)
                    end = space;
                yield return remaining[..end].TrimEnd();
                remaining = remaining[end..].TrimStart();
            }
            yield return remaining;
        }
    }

    public void Dispose()
    {
        ending.Dispose();
        chamber.Dispose();
        settlement.Dispose();
        overworld.Dispose();
        castle.Dispose();
        heading.Dispose();
        body.Dispose();
        paint.Dispose();
        serif.Dispose();
        sans.Dispose();
        canvas.Dispose();
        bitmap.Dispose();
        texture.Dispose();
    }

    private static SKImage LoadArt(Ultima1IndexedArt art)
    {
        using var source = new SKBitmap(art.Width, art.Height * art.Frames);
        source.Pixels = art.Pixels.Span.ToArray().Select(pixel => EgaPalette[pixel]).ToArray();
        return SKImage.FromBitmap(source);
    }

    private static SKRect Bounds(Rectangle rectangle) =>
        new(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom);
}
