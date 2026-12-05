using System.Diagnostics.CodeAnalysis;

namespace OpenSosaria.Core;

/// <summary>A rectangular map with row-major terrain and a northwest origin.</summary>
public sealed class OverworldMap<TTerrain>
{
    private readonly TTerrain[] tiles;

    public OverworldMap(int width, int height, ReadOnlySpan<TTerrain> tiles)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if ((long)width * height != tiles.Length)
            throw new ArgumentException("The terrain count must match the map dimensions.", nameof(tiles));

        Width = width;
        Height = height;
        this.tiles = tiles.ToArray();
    }

    public int Width { get; }
    public int Height { get; }
    internal ReadOnlySpan<TTerrain> Tiles => tiles;

    public bool TryGetTerrain((int X, int Y) position, [MaybeNullWhen(false)] out TTerrain terrain)
    {
        var (x, y) = position;
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            terrain = default;
            return false;
        }

        terrain = tiles[y * Width + x];
        return true;
    }
}
