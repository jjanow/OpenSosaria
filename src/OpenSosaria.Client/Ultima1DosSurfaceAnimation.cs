namespace OpenSosaria.Client;

/// <summary>The outdoor view animation of the DOS program (docs/re/ultima1/client-surface.md#dos-outdoor-animation).</summary>
/// <remarks>The program redraws the view after every keyboard poll. The poll count restarts with each command.</remarks>
internal static class Ultima1DosSurfaceAnimation
{
    internal const int WaterFrame = 0;
    internal const int TileRows = 16;
    private const int Castle = 4;
    private const int Town = 7;
    private const int Frigate = 14;
    private const int PirateShip = 25;
    private const int FirstHostile = 19;
    private const int LastHostile = 47;

    /// <summary>The frame drawn for a composed view frame after the given number of polls since the last command.</summary>
    /// <param name="flicker">Whether a creature shows its second frame on this poll.</param>
    internal static ushort Frame(ushort frame, int polls, bool flicker) => frame switch
    {
        // Redrawn only on every third poll, alternating, so each frame stays for three polls.
        Castle => (ushort)(Castle + polls / 3 % 2),
        Town => (ushort)(polls % 4 == 0 ? Town : Town + 1),
        Frigate or PirateShip => (ushort)(frame + (polls & 1)),
        >= FirstHostile and <= LastHostile => (ushort)(frame + (flicker ? 1 : 0)),
        _ => frame
    };

    /// <summary>Whether the frame is a creature's, which rolls the generator for its flicker on each redraw.</summary>
    internal static bool Flickers(ushort frame) => frame is >= FirstHostile and <= LastHostile;

    /// <summary>How many pixel rows the water tile has scrolled down, after every poll and every command.</summary>
    internal static int WaterShift(long scrolls) => (int)(scrolls % TileRows);
}
