using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>
/// The DOS pack's picture of the jump to light speed (docs/re/ultima1/space-flight.md, "The jump's picture"): the
/// view keeps its pixels while the jump runs, and each frame plots and erases the pixels the Core's film records.
/// </summary>
internal sealed partial class Ultima1SurfaceClient
{
    private readonly HashSet<(int X, int Y)> jumpPixels = [];
    private Ultima1JumpFilm? jumpFilm;
    private Ultima1JumpFrame? jumpFrame;

    /// <summary>The jump being drawn in the DOS pack, or null.</summary>
    internal Ultima1JumpFilm? JumpFilm => jumpFilm;
    /// <summary>The jump's lit pixels in view coordinates (stars, streaks and what is left of the reticle).</summary>
    internal IReadOnlyCollection<(int X, int Y)> JumpPixels => jumpPixels;
    /// <summary>The jump frame on screen: its stage, speed and the alien ship.</summary>
    internal Ultima1JumpFrame? JumpFrame => jumpFrame;

    private void StartJumpPicture(Ultima1JumpFilm film)
    {
        jumpFilm = film;
        jumpFrame = null;
        jumpPixels.Clear();
        jumpPixels.UnionWith(film.StartStars);
        jumpPixels.UnionWith(film.ReticleCross());
    }

    private void DrawJumpFrame(Ultima1JumpFilm film, Ultima1JumpFrame frame)
    {
        if (!ReferenceEquals(jumpFilm, film))
            return;
        // The streak and warp frames erase the reticle's cross first (1c2a with mode 1 or 3).
        if (frame.Stage is Ultima1JumpStage.Streaks or Ultima1JumpStage.Warp)
            jumpPixels.ExceptWith(film.ReticleCross());
        foreach (var pixel in frame.Pixels)
        {
            if (pixel.Lit)
                jumpPixels.Add((pixel.X, pixel.Y));
            else
                jumpPixels.Remove((pixel.X, pixel.Y));
        }
        jumpFrame = frame;
    }

    // The end of the jump (21ae onwards): the reticle is drawn again and the view returns to the flight's own stars;
    // SPACE empties the keyboard buffer (6b27, on an XT), so keys typed during the jump are lost.
    private void EndJumpPicture(Ultima1JumpFilm film)
    {
        if (!ReferenceEquals(jumpFilm, film))
            return;
        jumpFilm = null;
        jumpFrame = null;
        jumpPixels.Clear();
        flightKeys.Clear();
    }
}
