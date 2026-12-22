using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed partial class Ultima2Pc98Canvas
{
    private const int LogoY = 4;
    private const int RevealedLogoX = 99;
    // The complete logo is copied by whole bytes, so its asked-for X of 100 falls back to 96.
    private const int CompleteLogoX = 96;

    /// <summary>Draws the Origin logo part-way through its dissolve.</summary>
    internal void Reveal(SKCanvas canvas, int steps)
    {
        if (steps == 0)
            return;
        using var image = Image(Ultima2Pc98LogoReveal.Pixels(art.Origin, steps), Ultima2Pc98Art.OriginWidth,
            Ultima2Pc98Art.OriginHeight);
        canvas.DrawImage(image, RevealedLogoX, LogoY);
    }

    internal void SelectionArrows(SKCanvas canvas, int left, int right, int row)
    {
        Arrow(canvas, left, row);
        Arrow(canvas, right, row, right: true);
    }
}
