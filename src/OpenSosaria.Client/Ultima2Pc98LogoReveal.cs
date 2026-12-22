using System.Collections;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The order in which the PC-9801 startup program dissolves the Origin logo in. A 14-bit shift register visits every
/// nonzero value once; each value names one dot of an 89 by 110 block, and that dot is copied in all eight blocks of
/// the picture at once. Position zero is never visited, so the first dot of each block stays dark.
/// </summary>
internal static class Ultima2Pc98LogoReveal
{
    internal const int BlockWidth = 110;
    internal const int BlockHeight = 89;
    internal const int Steps = (1 << 14) - 1;
    private const int Feedback = 0x3500;

    /// <summary>The register values in the order they are drawn, starting at one.</summary>
    internal static IEnumerable<int> Order()
    {
        var value = 1;
        do
        {
            yield return value;
            value = (value & 1) != 0 ? value >> 1 ^ Feedback : value >> 1;
        } while (value != 1);
    }

    /// <summary>Whether each dot of one block has been drawn after the given number of register steps.</summary>
    internal static BitArray Drawn(int steps)
    {
        var drawn = new BitArray(BlockWidth * BlockHeight);
        foreach (var value in Order().Take(steps))
            if (value < drawn.Length)
                drawn[value] = true;
        return drawn;
    }

    /// <summary>The logo's one-bit pixels after the given number of steps. The last row lies outside the blocks.</summary>
    internal static byte[] Pixels(byte[] logo, int steps)
    {
        var drawn = Drawn(steps);
        var pixels = new byte[logo.Length];
        for (var row = 0; row < BlockHeight * 2; row++)
        for (var column = 0; column < Ultima2Pc98Art.OriginWidth; column++)
            if (drawn[row % BlockHeight * BlockWidth + column % BlockWidth])
                pixels[row * Ultima2Pc98Art.OriginWidth + column] = logo[row * Ultima2Pc98Art.OriginWidth + column];
        return pixels;
    }
}
