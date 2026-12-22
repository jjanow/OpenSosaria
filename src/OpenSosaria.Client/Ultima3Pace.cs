using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// How long an edition's program is busy with what a player can see, in clocks of the 4.77 MHz PC, the unit of all of
/// the game's time.
/// </summary>
/// <param name="Pass">Looking for a key once, with the wind, the tiles and the view.</param>
/// <param name="IdleUnit">A turn passes when this many clocks have gone by <paramref name="IdleUnits"/> times.</param>
internal sealed record Ultima3Pace(int Pass, int PassWithoutWind, int View, int Frame, int Invert, int Flash, int Character,
    int IdleUnit, int IdleUnits)
{
    /// <summary>
    /// Measured on the PC. It compares seconds of the clock, so a turn passes after four to five.
    /// </summary>
    internal static readonly Ultima3Pace Dos = new(201_300, 188_000, 178_500, 187_100, 212_500, 0, 1_030, Ultima1DosAudio.ClockRate, 5);

    private const int AmigaFrame = Ultima1DosAudio.ClockRate / 60;
    /// <summary>
    /// Estimated from the memory accesses of the Amiga's routines and rounded up to frames of its screen, for which it
    /// waits. A turn passes after 75 passes. See docs/re/ultima3/amiga-screen.md. [~]
    /// </summary>
    internal static readonly Ultima3Pace Amiga = new(3 * AmigaFrame, 3 * AmigaFrame, 3 * AmigaFrame, 9 * AmigaFrame,
        3 * AmigaFrame, 2 * AmigaFrame, 1_400, 3 * AmigaFrame, 75);
}
