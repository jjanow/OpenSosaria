using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>The DOS front view during the jump to light speed: the pixels the jump's frames left lit, and the alien
/// ship of the speed-up frames (docs/re/ultima1/space-flight.md, "The jump's picture").</summary>
internal sealed partial class Ultima1Game
{
    private void DrawDosJump(Rectangle plot)
    {
        foreach (var (x, y) in surface!.JumpPixels)
            view.Fill(new(plot.X + x * FlightScale, plot.Y + y * FlightScale, FlightScale, FlightScale), SKColors.White);
        if (surface.JumpFrame?.Target is { } target)
        {
            var (x, y) = (target.Position.X - target.Position.X % Ultima1DosFlightArt.Alignment, target.Position.Y);
            view.FlightTarget(target, new(plot.X + x * FlightScale, plot.Y + y * FlightScale), FlightScale);
        }
    }
}
