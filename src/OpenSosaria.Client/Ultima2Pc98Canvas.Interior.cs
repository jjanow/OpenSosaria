using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed partial class Ultima2Pc98Canvas
{
    // Text cells of the captions set into the frame: the left marker, the text and the right marker.
    private const int FloorCaptionColumn = 15;
    private const int FloorCaptionCells = 10;
    private const int FloorNumberOffset = 7;
    private const int FacingCaptionColumn = 16;
    private const int FacingCaptionCells = 7;
    private const int FacingCaptionRow = 19;

    /// <summary>
    /// Draws the frame, captions and view. A flash complements the three graphics planes of the whole screen,
    /// and a trap also clears the view first. The letters are on the text layer, which stays white.
    /// </summary>
    internal void Interior(SKCanvas canvas, Ultima2DosStart snapshot, Ultima2InteriorState state,
        Ultima2Pc98Flash flash = Ultima2Pc98Flash.None)
    {
        Frame(canvas, commands: true);
        CaptionFrames(canvas);
        if (flash != Ultima2Pc98Flash.Trap)
        {
            using var image = Image(Ultima2Pc98InteriorPixels.Draw(art, snapshot.Map, snapshot.Position, state),
                Ultima2Pc98InteriorPixels.Width, Ultima2Pc98InteriorPixels.Height);
            canvas.DrawImage(image, Margin, Margin);
        }
        if (flash != Ultima2Pc98Flash.None)
            InvertGraphics(canvas);
        CaptionLetters(canvas, state);
    }

    /// <summary>
    /// Complements the three graphics planes of the whole screen (colour 0-7 becomes 7-0), as the original's
    /// inverted palette does. Call it after drawing the graphics and before the text layer, which keeps its colours.
    /// </summary>
    internal static void InvertGraphics(SKCanvas canvas)
    {
        using var invert = new SKPaint();
        invert.Color = SKColors.White;
        invert.BlendMode = SKBlendMode.Difference;
        canvas.DrawRect(0, 0, Ultima2Pc98Art.ScreenWidth, Ultima2Pc98Art.ScreenHeight, invert);
    }

    internal TimeSpan InteriorRedrawInterval(Ultima2DosStart snapshot, Ultima2InteriorState state)
    {
        Ultima2Pc98InteriorPixels.Draw(art, snapshot.Map, snapshot.Position, state, out var interval);
        return interval;
    }

    private void CaptionFrames(SKCanvas canvas)
    {
        Caption(canvas, FloorCaptionColumn, 0, FloorCaptionCells);
        Caption(canvas, FacingCaptionColumn, FacingCaptionRow, FacingCaptionCells);
    }

    // The floor number in the upper frame and the compass direction in the lower one.
    private void CaptionLetters(SKCanvas canvas, Ultima2InteriorState state)
    {
        CaptionText(canvas, "Level", FloorCaptionColumn + 2, 0);
        CaptionText(canvas, $"{state.Floor + 1,2}", FloorCaptionColumn + 1 + FloorNumberOffset, 0);
        CaptionText(canvas, state.Facing.ToString(), FacingCaptionColumn + 2, FacingCaptionRow);
    }

    private void Caption(SKCanvas canvas, int column, int row, int cells)
    {
        Rect(canvas, column * Cell, row * Cell, (cells + 2) * Cell, Cell, Palette[0]);
        Marker(canvas, column * Cell, row * Cell, pointsRight: true);
        Marker(canvas, (column + cells + 1) * Cell, row * Cell, pointsRight: false);
    }

    // A blue triangle with a white edge that closes the frame beside the caption.
    private void Marker(SKCanvas canvas, int left, int top, bool pointsRight)
    {
        for (var line = 0; line < Cell; line++)
        {
            var step = Math.Min(line, Cell - 1 - line);
            var edge = Math.Max(0, 2 * step - 2);
            var end = Math.Min(2 * step + 2, Cell - 1);
            Span(0, edge, Palette[1]);
            Span(edge, end, Palette[7]);

            void Span(int from, int to, SKColor color) =>
                Rect(canvas, left + (pointsRight ? from : Cell - to), top + line, to - from, 1, color);
        }
    }

    private void CaptionText(SKCanvas canvas, string text, int column, int row)
    {
        for (var index = 0; index < text.Length; index++)
            DrawGlyph(canvas, text[index], (column + index) * Cell, row * Cell, Palette[7]);
    }
}
