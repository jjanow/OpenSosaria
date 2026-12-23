using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// How long an edition's program is busy with what a player can see, in clocks of the 4.77 MHz PC, the unit of all of
/// the game's time.
/// </summary>
/// <param name="Pass">Looking for a key once, with the wind, the tiles and the view.</param>
/// <param name="Look">Looking for a key once where nothing but the pointer moves. Zero for an edition without such places.</param>
/// <param name="Line">Starting a new line of the text window, beyond the time of a character.</param>
/// <param name="Turn">The end of a turn where the view is not drawn before the next look for a key. Zero where it is.</param>
/// <param name="IdleUnit">A turn passes when this many clocks have gone by <paramref name="IdleUnits"/> times.</param>
internal sealed record Ultima3Pace(int Pass, int PassWithoutWind, int View, int Frame, int Invert, int Flash, int Character,
    int Line, int Look, int Turn, int IdleUnit, int IdleUnits)
{
    /// <summary>
    /// Measured on the PC. It compares seconds of the clock, so a turn passes after four to five.
    /// </summary>
    internal static readonly Ultima3Pace Dos = new(201_300, 188_000, 178_500, 187_100, 212_500, 0, 1_030, 0, 0, 0, Ultima1DosAudio.ClockRate, 5);

    /// <summary>A frame of an NTSC Amiga's screen: 1/59.94 second.</summary>
    internal const int AmigaFrame = (int)(Ultima1DosAudio.ClockRate / 59.94);
    /// <summary>
    /// Measured in an emulated A500. A turn passes after 75 passes. See docs/re/ultima3/amiga-screen.md, "Pace".
    /// </summary>
    internal static readonly Ultima3Pace Amiga = new(6 * AmigaFrame, 5 * AmigaFrame, 6 * AmigaFrame, 11 * AmigaFrame,
        5 * AmigaFrame, 7 * AmigaFrame, AmigaFrame * 3 / 100, AmigaFrame * 6 / 10, AmigaFrame * 16 / 10,
        AmigaFrame * 22 / 10, 6 * AmigaFrame, 75);
}
