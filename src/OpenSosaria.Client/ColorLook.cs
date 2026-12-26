using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace OpenSosaria.Client;

/// <summary>The colours a finished picture is shown in: as the game draws it, or all of them changed in one way.</summary>
internal sealed class ColorLook
{
    internal const string Plain = "plain";
    private const int Levels = 256, FractionBits = 16;

    /// <summary>How much of a pixel's red, green and blue goes into each of the three that are shown.</summary>
    private static readonly Dictionary<string, double[,]> Mixes = new(StringComparer.Ordinal)
    {
        // The weights are those of ITU-R BT.601 for the brightness of a colour.
        ["greyscale"] = Tinted(1, 1, 1),
        ["sepia"] = new[,] { { 0.393, 0.769, 0.189 }, { 0.349, 0.686, 0.168 }, { 0.272, 0.534, 0.131 } },
        ["warm"] = new[,] { { 1.0, 0.06, 0 }, { 0, 0.93, 0 }, { 0, 0, 0.74 } },
        ["cool"] = new[,] { { 0.76, 0, 0 }, { 0, 0.94, 0 }, { 0, 0.06, 1.0 } },
        // A monitor with a green tube, as many of the first computers had.
        ["green-screen"] = Tinted(0.2, 1, 0.3)
    };

    /// <summary>The names in the settings, the usual one first.</summary>
    internal static IReadOnlyList<string> Names { get; } = [Plain, .. Mixes.Keys];

    // For each level of red, green and blue what it adds to the three that are shown.
    private readonly int[] table = new int[3 * Levels * 3];

    private ColorLook(double[,] mix)
    {
        for (var from = 0; from < 3; from++)
            for (var level = 0; level < Levels; level++)
                for (var to = 0; to < 3; to++)
                    table[(from * Levels + level) * 3 + to] = (int)Math.Round(mix[to, from] * level * (1 << FractionBits));
    }

    /// <summary>The look of a name, or null for the picture as it is.</summary>
    internal static ColorLook? Find(string name) => Mixes.TryGetValue(name, out var mix) ? new(mix) : null;

    private static double[,] Tinted(double red, double green, double blue)
    {
        double[] weights = [0.299, 0.587, 0.114], tint = [red, green, blue];
        var mix = new double[3, 3];
        for (var to = 0; to < 3; to++)
            for (var from = 0; from < 3; from++)
                mix[to, from] = tint[to] * weights[from];
        return mix;
    }

    /// <summary>Changes the pixels in place. Neighbours are often alike, so the last one's result is kept.</summary>
    internal void Apply(Span<Color> pixels)
    {
        var values = MemoryMarshal.Cast<Color, uint>(pixels);
        ReadOnlySpan<int> table = this.table;
        var last = 0xFF000000u;
        var result = Change(table, last);
        foreach (ref var value in values)
        {
            if (value != last)
                result = Change(table, last = value);
            value = result;
        }
    }

    private static uint Change(ReadOnlySpan<int> table, uint value)
    {
        var red = table.Slice((int)(value & 0xFF) * 3, 3);
        var green = table.Slice((Levels + (int)(value >> 8 & 0xFF)) * 3, 3);
        var blue = table.Slice((2 * Levels + (int)(value >> 16 & 0xFF)) * 3, 3);
        return Level(red, green, blue, 0) | Level(red, green, blue, 1) << 8 | Level(red, green, blue, 2) << 16 | value & 0xFF000000;

        static uint Level(ReadOnlySpan<int> r, ReadOnlySpan<int> g, ReadOnlySpan<int> b, int to) =>
            (uint)Math.Min(r[to] + g[to] + b[to] + (1 << FractionBits - 1) >> FractionBits, Levels - 1);
    }
}
