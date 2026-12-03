using Microsoft.Xna.Framework;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal static class Apple2HighResolution
{
    internal const int Width = Apple2TitlePack.BytesPerRow * 14;
    internal const int Height = Apple2TitlePack.Rows;
    private static readonly Color[] Palette =
    [
        Color.Black, new(167, 11, 64), new(64, 28, 247), new(230, 40, 255),
        new(0, 116, 64), new(128, 128, 128), new(25, 144, 255), new(191, 156, 255),
        new(64, 99, 0), new(230, 111, 0), new(128, 128, 128), new(255, 139, 191),
        new(25, 215, 0), new(191, 227, 8), new(88, 244, 191), Color.White
    ];

    private static readonly int[] PhaseMasks = Enumerable.Range(0, 128).Select(PhaseMask).ToArray();

    internal static void Decode(ReadOnlySpan<byte> scanlines, Span<Color> pixels)
    {
        Span<byte> signal = stackalloc byte[Width + 6];
        signal.Clear();
        var rows = scanlines.Length / Apple2TitlePack.BytesPerRow;
        for (var y = 0; y < rows; y++)
        {
            var output = signal.Slice(3, Width);
            var last = (byte)0;
            for (var column = 0; column < Apple2TitlePack.BytesPerRow; column++)
            {
                var packed = scanlines[y * Apple2TitlePack.BytesPerRow + column];
                var group = output.Slice(column * 14, 14);
                var phase = packed >> 7;
                group[0] = last;
                for (var sample = phase; sample < group.Length; sample++)
                    group[sample] = (byte)(packed >> ((sample - phase) / 2) & 1);
                last = group[^1];
            }

            var window = 0;
            for (var i = 0; i < 6; i++)
                window |= signal[i] << i;
            for (var x = 0; x < Width; x++)
            {
                window |= signal[x + 6] << 6;
                var mask = PhaseMasks[window];
                var phase = x % 4;
                var index = ((mask << phase) | (mask >> (4 - phase))) & 15;
                pixels[y * Width + x] = Palette[index];
                window >>= 1;
            }
        }
    }

    // Composite pixel-run colorization, with the center sample at bit 3.
    // https://github.com/mamedev/mame/blob/mame0285/src/mame/apple/apple2video.cpp
    private static int PhaseMask(int window)
    {
        if ((window & 8) != 0)
            return 15 ^ PhaseMask(window ^ 127);

        var left = 2;
        while (left >= 0 && (window & (1 << left)) == 0)
            left--;
        var right = 4;
        while (right < 7 && (window & (1 << right)) == 0)
            right++;

        var zeroRun = right - left - 1;
        if (zeroRun is 2 or 3)
            return (1 << ((left + 1) % 4)) | (1 << ((right + 1) % 4));

        if (zeroRun == 1)
        {
            const int adjacent = 0b1010;
            var leftExtension = (window & 2) != 0;
            var rightExtension = (window & 32) != 0;
            var extend = (leftExtension && (window & 64) == 0) ||
                         (rightExtension && (window & 1) == 0) ||
                         (leftExtension && rightExtension);
            return extend ? adjacent | 4 : adjacent;
        }

        return window switch
        {
            4 => 8,
            16 => 2,
            _ => 0
        };
    }
}
