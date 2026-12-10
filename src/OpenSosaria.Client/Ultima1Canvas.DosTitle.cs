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

        var scale = bounds.Width / ScreenWidth;
        foreach (var line in lines)
            DosCells(bounds.Location, scale, line.Column, line.Row, line.Text, line.Color);
    }

    /// <summary>
    /// Prints text in the DOS 40 by 25 text cells of a screen whose top-left pixel is at <paramref name="screen"/>.
    /// The original prints through the adapter's ROM font, which is not in the player's files: the player's own font
    /// dump draws the glyphs when supplied, otherwise each character keeps its cell in a stretched monospace face.
    /// </summary>
    internal void DosCells(Point screen, int scale, int column, int row, string text, int color)
    {
        if (AdapterFont is { } font)
        {
            DosFontCells(font, screen, scale, column, row, text, color);
            return;
        }
        DosFaceCells(screen, scale, column, row, text, color);
    }

    /// <summary>The player's adapter font, when supplied; null prints the text cells in the stand-in face.</summary>
    internal DosAdapterFont? AdapterFont { get; set; }

    // Each set bit of the glyph becomes one DOS pixel at the screen's scale. Characters outside the font's printable
    // range (text the Client supplies in other scripts) fall back to the stand-in face in their cell.
    private void DosFontCells(DosAdapterFont font, Point screen, int scale, int column, int row, string text, int color)
    {
        var cell = CellSize * scale;
        for (var i = 0; i < text.Length; i++)
        {
            if (DosAdapterFont.Code(text[i]) is not { } code)
            {
                DosFaceCells(screen, scale, column + i, row, text[i].ToString(), color);
                continue;
            }
            DosGlyph(font, code, screen.X + (column + i) * cell, screen.Y + row * cell, scale, color);
        }
    }

    private void DosGlyph(DosAdapterFont font, int code, int left, int top, int scale, int color)
    {
        paint.Color = EgaPalette[color];
        var antialias = paint.IsAntialias;
        paint.IsAntialias = false;
        for (var y = 0; y < DosAdapterFont.GlyphSize; y++)
            for (var x = 0; x < DosAdapterFont.GlyphSize; x++)
                if (font.Pixel(code, y, x))
                    canvas.DrawRect(left + x * scale, top + y * scale, scale, scale, paint);
        paint.IsAntialias = antialias;
    }

    private void DosFaceCells(Point screen, int scale, int column, int row, string text, int color)
    {
        if (dosCellFont is null)
        {
            // Stretch a monospace face so each glyph fills its cell, as the adapter's 8 by 8 font does.
            dosCellFont = new(SKTypeface.FromFamilyName("monospace", SKFontStyle.Bold), CellSize * scale + 3);
            dosCellFont.ScaleX = (CellSize - 1) * scale / dosCellFont.MeasureText("M");
        }
        paint.Color = EgaPalette[color];
        var cell = CellSize * scale;
        for (var i = 0; i < text.Length; i++)
        {
            var left = screen.X + (column + i) * cell;
            var top = screen.Y + row * cell;
            // The adapter's glyphs never leave their cell; clip the stand-in face's ascenders and descenders.
            canvas.Save();
            canvas.ClipRect(new SKRect(left, top, left + cell, top + cell));
            canvas.DrawText(text[i].ToString(), left + cell / 2, top + cell - 3, SKTextAlign.Center, dosCellFont, paint);
            canvas.Restore();
        }
    }

    // The gem marks are the adapter's character 4.
    private const int DiamondCode = 4;

    /// <summary>
    /// Draws the adapter's character 4 in one DOS text cell, or a filled diamond standing in for it when no adapter
    /// font is supplied.
    /// </summary>
    internal void DosDiamond(Point screen, int scale, int column, int row, int color)
    {
        var cell = CellSize * scale;
        var (left, top) = (screen.X + column * cell, screen.Y + row * cell);
        if (AdapterFont is { } font)
        {
            DosGlyph(font, DiamondCode, left, top, scale, color);
            return;
        }
        using var path = new SKPath();
        path.MoveTo(left + cell / 2f, top);
        path.LineTo(left + cell - scale, top + cell / 2f - scale / 2f);
        path.LineTo(left + cell / 2f, top + cell - scale);
        path.LineTo(left, top + cell / 2f - scale / 2f);
        path.Close();
        paint.Color = EgaPalette[color];
        canvas.Save();
        canvas.ClipRect(new SKRect(left, top, left + cell, top + cell));
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }

    /// <summary>Clears a DOS text box to black and draws its one-pixel outline, at the screen's scale.</summary>
    internal void DosTextBox(Point screen, int scale, Ultima1DosTextBox box, int outlineColor)
    {
        Fill(DosScreenRect(screen, scale, box.Cleared), SKColors.Black);
        var outline = DosScreenRect(screen, scale, box.Outline);
        paint.Color = EgaPalette[outlineColor];
        canvas.DrawRect(outline.X, outline.Y, outline.Width, scale, paint);
        canvas.DrawRect(outline.X, outline.Bottom - scale, outline.Width, scale, paint);
        canvas.DrawRect(outline.X, outline.Y, scale, outline.Height, paint);
        canvas.DrawRect(outline.Right - scale, outline.Y, scale, outline.Height, paint);
    }

    /// <summary>The Client rectangle covering an inclusive DOS screen rectangle.</summary>
    internal static Rectangle DosScreenRect(Point screen, int scale, Ultima1DosScreenRect rect) =>
        new(screen.X + rect.Left * scale, screen.Y + rect.Top * scale, rect.Width * scale, rect.Height * scale);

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
