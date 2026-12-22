using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed partial class Ultima2Pc98Canvas
{
    private const int PromptX = 16;
    private const int PromptY = 384;
    private const int FirstMessageY = 128;
    private const int MessageSpacing = 32;

    /// <summary>The message window over the map. The original shows it between the tremor and the collapse.</summary>
    internal void CollapseMessage(SKCanvas canvas)
    {
        Rect(canvas, 62, 46, 514, 210, Palette[0]);
        Rect(canvas, 68, 52, 502, 2, Palette[1]);
        Rect(canvas, 68, 248, 502, 2, Palette[1]);
        Rect(canvas, 68, 52, 2, 198, Palette[1]);
        Rect(canvas, 568, 52, 2, 198, Palette[1]);
        var y = FirstMessageY;
        foreach (var line in art.CollapseText.Message.Split('\r'))
        {
            EndingText(canvas, line, (Ultima2Pc98Art.ScreenWidth / Ultima2Pc98Art.GlyphSize / 2 - line.Length / 2) *
                Ultima2Pc98Art.GlyphSize, y);
            y += MessageSpacing;
        }
        Rect(canvas, PromptX, PromptY, art.CollapseText.ContinuePrompt.Length * Ultima2Pc98Art.GlyphSize,
            Ultima2Pc98Art.GlyphSize, Palette[0]);
        EndingText(canvas, art.CollapseText.ContinuePrompt, PromptX, PromptY);
    }

    internal void BlackCells(SKCanvas canvas, ReadOnlySpan<int> cells)
    {
        foreach (var cell in cells)
            Rect(canvas, Margin + cell % Ultima2Pc98SurfaceAnimation.Columns * Tile, Margin + cell / Ultima2Pc98SurfaceAnimation.Columns * Tile, Tile, Tile, Palette[0]);
    }

    /// <summary>The first picture part-way through loading, when each plane has reached a different row.</summary>
    internal void EndingReveal(SKCanvas canvas, int blueRows, int redRows, int greenRows)
    {
        using var image = Image(Reveal(art.EndingPictures[0], blueRows, redRows, greenRows),
            Ultima2Pc98Art.ScreenWidth, Ultima2Pc98Art.ScreenHeight);
        canvas.DrawImage(image, 0, 0);
    }

    internal static byte[] Reveal(ReadOnlySpan<byte> picture, int blueRows, int redRows, int greenRows)
    {
        var pixels = new byte[picture.Length];
        for (var index = 0; index < pixels.Length; index++)
        {
            var row = index / Ultima2Pc98Art.ScreenWidth;
            var planes = (row < blueRows ? 1 : 0) | (row < redRows ? 2 : 0) | (row < greenRows ? 4 : 0);
            pixels[index] = (byte)(picture[index] & planes);
        }
        return pixels;
    }

    internal void Ending(SKCanvas canvas, int page)
    {
        var scene = art.EndingScenes[page];
        var picture = endingPictures[scene.PictureIndex] ??= Image(art.EndingPictures[scene.PictureIndex],
            Ultima2Pc98Art.ScreenWidth, Ultima2Pc98Art.ScreenHeight);
        canvas.DrawImage(picture, 0, 0);
        foreach (var caption in scene.Captions)
        {
            // The original blacks out the picture behind each character on the graphics page it is writing, which is
            // the page on the screen only for the first picture.
            if (page == 0)
                Rect(canvas, caption.X, caption.Y, caption.Text.Length * Ultima2Pc98Art.GlyphSize,
                    Ultima2Pc98Art.GlyphSize, Palette[0]);
            EndingText(canvas, caption.Text, caption.X, caption.Y);
        }
    }

    private void EndingText(SKCanvas canvas, string text, int x, int y)
    {
        foreach (var character in text)
        {
            DrawGlyph(canvas, character, x, y, SKColors.White);
            x += Ultima2Pc98Art.GlyphSize;
        }
    }
}
