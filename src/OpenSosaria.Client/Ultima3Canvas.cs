using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>The window: the original's screen at three times its size, and a strip below it for our own prompts.</summary>
internal sealed class Ultima3Canvas : IDisposable
{
    internal const int Width = 1088, Height = 704, Scale = 3;
    internal const int ScreenLeft = (Width - Ultima3Screen.Width * Scale) / 2;
    internal const int StripTop = Ultima3Screen.Height * Scale + 4, StripHeight = Height - StripTop, RowHeight = 24;
    private const int TextSize = 16, Padding = 7;
    private readonly Texture2D screenTexture, stripTexture;
    private readonly uint[] screenPixels = new uint[Ultima3Screen.Width * Ultima3Screen.Height];
    private readonly SKBitmap strip = new(new SKImageInfo(Width, StripHeight, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKCanvas canvas;
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKTypeface typeface = SKTypeface.FromFamilyName("monospace");
    private readonly SKFont font;

    internal Ultima3Canvas(GraphicsDevice device)
    {
        screenTexture = new(device, Ultima3Screen.Width, Ultima3Screen.Height);
        stripTexture = new(device, Width, StripHeight);
        canvas = new(strip);
        font = new(typeface, TextSize);
    }

    internal void Show(Ultima3Screen screen) => Show(screen.Pixels, screen.Palette);

    /// <summary>Shows a screen of 320 by 200 pixels, each the number of a colour.</summary>
    internal void Show(ReadOnlySpan<byte> pixels, IReadOnlyList<(byte Red, byte Green, byte Blue)> palette)
    {
        var palettePixels = palette.Select(color => new Color(color.Red, color.Green, color.Blue).PackedValue).ToArray();
        for (var index = 0; index < screenPixels.Length; index++)
            screenPixels[index] = palettePixels[pixels[index]];
        screenTexture.SetData(screenPixels);
    }

    internal void ClearStrip() => canvas.Clear(SKColors.Black);
    internal void CommitStrip() => stripTexture.SetData(strip.Bytes);
    internal int ButtonWidth(string label) => (int)MathF.Ceiling(font.MeasureText(label)) + 2 * Padding;

    /// <summary>Writes in the strip. Positions are those of the window.</summary>
    internal void Text(string text, int x, int y, SKColor color)
    {
        paint.Color = color;
        canvas.DrawText(text, x, y - StripTop + 17, SKTextAlign.Left, font, paint);
    }

    internal void Button(string label, Rectangle bounds, bool focused)
    {
        paint.Color = focused ? new SKColor(0, 110, 110) : new SKColor(40, 40, 40);
        canvas.DrawRect(bounds.X, bounds.Y - StripTop, bounds.Width, bounds.Height, paint);
        Text(label, bounds.X + Padding, bounds.Y - 1, SKColors.White);
    }

    internal void Draw(SpriteBatch batch)
    {
        batch.Draw(screenTexture, new Rectangle(ScreenLeft, 0, Ultima3Screen.Width * Scale, Ultima3Screen.Height * Scale),
            Color.White);
        batch.Draw(stripTexture, new Vector2(0, StripTop), Color.White);
    }

    public void Dispose()
    {
        screenTexture.Dispose();
        stripTexture.Dispose();
        font.Dispose();
        typeface.Dispose();
        paint.Dispose();
        canvas.Dispose();
        strip.Dispose();
    }
}
