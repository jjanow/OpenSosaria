using System.Buffers.Binary;

namespace OpenSosaria.Data;

/// <summary>Reads the one-bit skull that the outdoor program draws when the character dies.</summary>
internal static class Ultima1DosDeathLayout
{
    private const int DataOffset = 0x0d48 << 4;
    private const int Skull = 0x1a14;
    private const int WordsPerRow = 4;

    internal static byte[] Decode(ReadOnlySpan<byte> loadImage)
    {
        var data = loadImage[DataOffset..];
        var pixels = new byte[Ultima1DosDeath.Width * Ultima1DosDeath.Height];
        for (var row = 0; row < Ultima1DosDeath.Height; row++)
            for (var word = 0; word < WordsPerRow; word++)
            {
                var bits = BinaryPrimitives.ReadUInt16LittleEndian(data[(Skull + (row * WordsPerRow + word) * 2)..]);
                for (var bit = 0; bit < 16; bit++)
                    pixels[row * Ultima1DosDeath.Width + word * 16 + bit] = (byte)((bits >> (15 - bit)) & 1);
            }
        return pixels;
    }
}

/// <summary>Placement of the DOS death skull: the outdoor view is cleared and the skull drawn in white.</summary>
public static class Ultima1DosDeath
{
    public const string SkullKey = "image/dos/death-skull";
    public const int Width = 64;
    public const int Height = 95;
    /// <summary>Top-left corner inside the 304 by 144 outdoor view (screen 128, 31).</summary>
    public const int ViewX = 120;
    public const int ViewY = 23;
    /// <summary>Colour word 3a70, which OUT's video setup (b2ae) sets to 15 on EGA and Tandy.</summary>
    public const int Color = Ultima1DosStatus.HighlightColor;
}
