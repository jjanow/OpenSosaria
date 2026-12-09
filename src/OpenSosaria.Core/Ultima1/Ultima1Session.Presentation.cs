namespace OpenSosaria.Core;

public sealed partial class Ultima1Session
{
    /// <summary>
    /// Copies the ground frames under the outdoor viewport, in the same northwest-origin grid as
    /// <see cref="CaptureViewport"/>, so a presentation can draw objects over the terrain beneath them.
    /// </summary>
    public OverworldMap<ushort> CaptureGroundViewport()
    {
        Span<ushort> frames = stackalloc ushort[ViewportWidth * ViewportHeight];
        var (x, y) = Position;
        for (var row = 0; row < ViewportHeight; row++)
        {
            for (var column = 0; column < ViewportWidth; column++)
            {
                var cell = Wrap((x + column - ViewportWidth / 2, y + row - ViewportHeight / 2));
                frames[row * ViewportWidth + column] = TryGetGroundFrame(cell, out var ground) ? ground : (ushort)0;
            }
        }
        return new(ViewportWidth, ViewportHeight, frames);
    }
}
