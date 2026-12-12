using Microsoft.Xna.Framework;
using OpenSosaria.Data;
using SkiaSharp;
using static OpenSosaria.Data.Ultima1DosScreenFrame;

namespace OpenSosaria.Client;

/// <summary>The DOS screen frame around the views and the dungeon's level and facing tabs.</summary>
internal sealed partial class Ultima1Canvas
{
    private byte[]? dosFrame;

    /// <summary>Draws the frame's rows 0–159, black inside, with the screen's top-left pixel at <paramref name="screen"/>.</summary>
    internal void DosScreenFrame(Point screen, int scale)
    {
        dosFrame ??= Compose();
        EgaPixels(dosFrame, Ultima1DosScreenFrame.ScreenWidth, Ultima1DosScreenFrame.Height,
            new(screen.X, screen.Y, Ultima1DosScreenFrame.ScreenWidth * scale, Ultima1DosScreenFrame.Height * scale));
    }

    /// <summary>
    /// Cuts a tab into the frame at text <paramref name="row"/>: an opening tab at <paramref name="column"/>, the text,
    /// and a closing tab after it, every cell cleared to black first as the adapter's text output does.
    /// </summary>
    internal void DosFrameTab(Point screen, int scale, int column, int row, string text)
    {
        var cell = CellSize * scale;
        var closing = column + 1 + text.Length;
        Fill(new(screen.X + column * cell, screen.Y + row * cell, (closing - column + 1) * cell, cell), SKColors.Black);
        DosTabEnd(screen, scale, column, row, opening: true);
        DosCells(screen, scale, column + 1, row, text, TabTextColor);
        DosTabEnd(screen, scale, closing, row, opening: false);
    }

    private void DosTabEnd(Point screen, int scale, int column, int row, bool opening)
    {
        var cell = CellSize * scale;
        var (left, top) = (screen.X + column * cell, screen.Y + row * cell);
        if (AdapterFont is { } font)
            DosGlyph(font, opening ? OpeningTabCharacter : ClosingTabCharacter, left, top, scale, FrameColor);
        else
        {
            // Without the player's font, a filled triangle stands in for the adapter's characters 16 and 17.
            var (back, tip) = opening ? (left, left + cell - scale) : (left + cell, left + scale);
            using var path = new SKPath();
            path.MoveTo(back, top);
            path.LineTo(tip, top + cell / 2f - scale / 2f);
            path.LineTo(back, top + cell - scale);
            path.Close();
            paint.Color = EgaPalette[FrameColor];
            canvas.DrawPath(path, paint);
        }

        var antialias = paint.IsAntialias;
        paint.IsAntialias = false;
        foreach (var (color, pixels) in TabStrokes(column, row, opening))
        {
            paint.Color = EgaPalette[color];
            foreach (var (x, y) in pixels)
                canvas.DrawRect(screen.X + x * scale, screen.Y + y * scale, scale, scale, paint);
        }
        paint.IsAntialias = antialias;
    }
}
