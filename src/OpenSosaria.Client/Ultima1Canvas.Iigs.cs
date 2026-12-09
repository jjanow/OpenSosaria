using Microsoft.Xna.Framework;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>The Vitesse association plate, ending fade and top-view animations.</summary>
internal sealed partial class Ultima1Canvas
{
    private SKImage? iigsAssociation;
    private SKImage[]? iigsEndingFade;
    private SKImage? iigsStarPulse;
    private SKImage? iigsStationLights;

    private void LoadIigsAnimations(Ultima1IigsArt iigs)
    {
        if (iigs.Association is { } association)
            iigsAssociation = LoadArt(association);
        if (iigs is { Ending: { Palette: { } from } picture, EndingText.Palette: { } to })
            iigsEndingFade = Enumerable.Range(0, Ultima1IigsEnding.FadeSteps + 1)
                .Select(step => LoadArt(picture with { Palette = Ultima1IigsEnding.Blend(from, to, step) }))
                .ToArray();
        if (iigs.Flight is { } flight)
        {
            iigsStarPulse = LoadArt(Ultima1IigsFlightAnimation.Accumulate(flight, Ultima1IigsFlight.Star,
                    Ultima1IigsFlightAnimation.FirstStarPulse, Ultima1IigsFlightAnimation.StarPulseFrames - 1),
                transparent: Ultima1IigsFlight.TransparentIndex);
            iigsStationLights = LoadArt(Ultima1IigsFlightAnimation.Accumulate(flight, Ultima1IigsFlight.Station,
                Ultima1IigsFlightAnimation.StationLights, 1), transparent: Ultima1IigsFlight.TransparentIndex);
        }
    }

    internal bool HasIigsEnding => iigsEndingFade is not null;

    internal bool HasIigsAssociation => iigsAssociation is not null;

    /// <summary>Draws the Vitesse ending picture at the given fade step (0 = ankh, 16 = text).</summary>
    internal void IigsEnding(Rectangle bounds, int step) =>
        canvas.DrawImage(iigsEndingFade![Math.Clamp(step, 0, Ultima1IigsEnding.FadeSteps)], Bounds(bounds),
            new SKSamplingOptions(SKFilterMode.Nearest));

    internal void IigsPlate(Ultima1IigsPlate plate, Rectangle bounds)
    {
        var image = plate switch
        {
            Ultima1IigsPlate.Publisher => iigsPublisher,
            Ultima1IigsPlate.Association => iigsAssociation,
            Ultima1IigsPlate.Title => iigsTitle,
            _ => iigsCredits
        };
        if (image is not null)
            canvas.DrawImage(image, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    // Draws one frame of an accumulated top-view animation, centred like the sprite it animates.
    private bool DrawIigsAnimated(SKImage? frames, int frame, int sprite, int dosWidth, int dosHeight, Point origin,
        int scale)
    {
        if (frames is null)
            return false;
        var (width, height) = iigsFlightSizes![sprite];
        var cell = Ultima1IigsTiles.FlightCellHeight;
        var x = origin.X + (dosWidth - width) * scale / 2;
        var y = origin.Y + (dosHeight - height) * scale / 2;
        canvas.DrawImage(frames, new SKRect(0, frame * cell, width, frame * cell + height),
            Bounds(new Rectangle(x, y, width * scale, height * scale)), new SKSamplingOptions(SKFilterMode.Nearest));
        return true;
    }

    private void DisposeIigsAnimations()
    {
        iigsStationLights?.Dispose();
        iigsStarPulse?.Dispose();
        if (iigsEndingFade is not null)
            foreach (var image in iigsEndingFade)
                image.Dispose();
        iigsAssociation?.Dispose();
    }
}
