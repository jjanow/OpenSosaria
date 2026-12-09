using Microsoft.Xna.Framework;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>The DOS title panels composed from the imported logo, pennants, captions and castle picture.</summary>
internal sealed partial class Ultima1Canvas
{
    private const int ScreenWidth = 320;
    private const int ScreenHeight = 200;
    private const int CellSize = 8;
    private SKFont? dosCellFont;
    private byte[]? castleScreen;
    private int[]? dissolveSteps;

    /// <summary>Draws one DOS title panel at twice its size.</summary>
    /// <param name="dissolveStep">How many dissolve register steps have run; ignored outside the logo panel.</param>
    /// <param name="pennants">The pennant frame for each pennant, or null before the first redraw.</param>
    internal void DosTitle(Ultima1DosArt art, Ultima1DosTitle title, Ultima1StartupStage stage, int dissolveStep,
        bool showsPresents, int[]? pennants, Rectangle bounds)
    {
        var screen = new byte[ScreenWidth * ScreenHeight];
        Ultima1DosTitleLine[] lines = [];
        switch (stage)
        {
            case Ultima1StartupStage.Castle:
                castleScreen ??= art.Castle.Pixels.ToArray();
                castleScreen.CopyTo(screen, 0);
                if (pennants is not null)
                    for (var i = 0; i < Ultima1DosTitle.PennantX.Length; i++)
                        DrawPennant(title, screen, Ultima1DosTitle.PennantX[i], pennants[i]);
                // The castle screen is shown through its own palette registers.
                for (var i = 0; i < screen.Length; i++)
                    screen[i] = (byte)title.CastleColor(screen[i]);
                break;
            case Ultima1StartupStage.Transition:
                DrawTransitionLogo(title, screen);
                lines = title.Panels.Transition;
                break;
            default:
                DrawDissolvedLogo(title, screen, stage == Ultima1StartupStage.Copyright ? dissolveStep : int.MaxValue);
                lines = stage switch
                {
                    Ultima1StartupStage.Copyright => showsPresents ? title.Panels.Publisher : [],
                    Ultima1StartupStage.Publisher => title.Panels.Release,
                    _ => title.Panels.Original
                };
                break;
        }

        using (var bitmap = new SKBitmap(ScreenWidth, ScreenHeight))
        {
            bitmap.Pixels = screen.Select(index => EgaPalette[index]).ToArray();
            using var image = SKImage.FromBitmap(bitmap);
            canvas.DrawImage(image, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));
        }

        // The original prints through the adapter's ROM font; each character keeps its text cell here.
        var scale = bounds.Width / ScreenWidth;
        if (dosCellFont is null)
        {
            // Stretch a monospace face so each glyph fills its cell, as the adapter's 8 by 8 font does.
            dosCellFont = new(SKTypeface.FromFamilyName("monospace", SKFontStyle.Bold), CellSize * scale + 3);
            dosCellFont.ScaleX = (CellSize - 1) * scale / dosCellFont.MeasureText("M");
        }
        foreach (var line in lines)
        {
            paint.Color = EgaPalette[line.Color];
            for (var i = 0; i < line.Text.Length; i++)
            {
                var x = bounds.X + (line.Column + i) * CellSize * scale + CellSize * scale / 2;
                var baseline = bounds.Y + (line.Row + 1) * CellSize * scale - 3;
                canvas.DrawText(line.Text[i].ToString(), x, baseline, SKTextAlign.Center, dosCellFont, paint);
            }
        }
    }

    private void DrawDissolvedLogo(Ultima1DosTitle title, byte[] screen, int steps)
    {
        dissolveSteps ??= title.DissolveSteps();
        var count = Math.Min(steps, dissolveSteps.Length);
        for (var step = 0; step < count; step++)
        {
            if (dissolveSteps[step] < 0)
                continue;
            foreach (var (column, row) in title.DissolveCellPixels(dissolveSteps[step]))
                Plot(screen, Ultima1DosTitle.LogoX + column, Ultima1DosTitle.LogoY + row, Ultima1DosTitle.LogoColor);
        }
        if (count == dissolveSteps.Length)
            Plot(screen, Ultima1DosTitle.DissolveFinalPixel.X, Ultima1DosTitle.DissolveFinalPixel.Y,
                Ultima1DosTitle.LogoColor);
    }

    // The transition redraw skips the seam column, so the right part sits one pixel further left.
    private static void DrawTransitionLogo(Ultima1DosTitle title, byte[] screen)
    {
        for (var row = 0; row < Ultima1DosTitle.LogoHeight; row++)
            for (int column = 0, x = Ultima1DosTitle.LogoX; column < Ultima1DosTitle.LogoWidth; column++)
            {
                if (column == Ultima1DosTitle.TransitionSkippedColumn)
                    continue;
                if (title.LogoPixel(column, row))
                    Plot(screen, x, Ultima1DosTitle.LogoY + row, Ultima1DosTitle.LogoColor);
                x++;
            }
    }

    private static void DrawPennant(Ultima1DosTitle title, byte[] screen, int left, int frame)
    {
        var size = Ultima1DosTitle.PennantSize;
        var pixels = title.Pennants.Pixels.Span;
        for (var row = 0; row < size; row++)
            for (var column = 0; column < size; column++)
                Plot(screen, left + column, Ultima1DosTitle.PennantY + row,
                    pixels[(frame * size + row) * size + column] != 0
                        ? Ultima1DosTitle.PennantColor : Ultima1DosTitle.PennantBackground);
    }

    /// <summary>Clears the outdoor view and draws the DOS death skull at its original place, at the view's scale.</summary>
    internal void DosDeath(Ultima1IndexedArt skull, Rectangle bounds)
    {
        Fill(bounds, SKColors.Black);
        var scale = bounds.Width / 304;
        paint.Color = EgaPalette[Ultima1DosDeath.Color];
        var pixels = skull.Pixels.Span;
        for (var y = 0; y < skull.Height; y++)
            for (var x = 0; x < skull.Width; x++)
                if (pixels[y * skull.Width + x] != 0)
                    canvas.DrawRect(bounds.X + (Ultima1DosDeath.ViewX + x) * scale,
                        bounds.Y + (Ultima1DosDeath.ViewY + y) * scale, scale, scale, paint);
    }

    // The EGA program draws the flight obstacles in its own colours; index 0 stays transparent.
    private static SKColor[] EgaShapePalette(int[] colors) =>
        colors.Select((color, index) => index == 0 || color < 0 ? SKColors.Transparent : EgaPalette[color]).ToArray();

    private static void Plot(byte[] screen, int x, int y, int color) => screen[y * ScreenWidth + x] = (byte)color;
}
