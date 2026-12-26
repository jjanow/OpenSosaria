using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>The tiles that a game's map is drawn with, as the art the player has chosen draws them.</summary>
internal abstract class AutomapArt
{
    private readonly Dictionary<(int Look, int Picture), uint[]> tiles = [];

    /// <summary>The side of every tile in pixels.</summary>
    internal abstract int TileSize { get; }

    /// <summary>The pixels of a cell that was seen, row by row, with red in the lowest byte.</summary>
    internal uint[] Tile(Automap map, AutomapPlace place, int x, int y)
    {
        var key = (place.Look, Picture(map, place, x, y));
        if (!tiles.TryGetValue(key, out var pixels))
            tiles.Add(key, pixels = Draw(key.Item1, key.Item2));
        return pixels;
    }

    /// <summary>The number of the picture for a cell. An edition can choose it by the cells around.</summary>
    private protected virtual int Picture(Automap map, AutomapPlace place, int x, int y) => map[place, x, y]!.Value;
    private protected abstract uint[] Draw(int look, int picture);

    private protected static uint Pack(SKColor color) => color.Red | (uint)color.Green << 8 | (uint)color.Blue << 16 | 0xFF000000;
}

/// <summary>Takes the tiles from a screen that a game's own display has drawn them on, as many at a time as its view holds.</summary>
/// <param name="count">How many tiles the game's land has.</param>
/// <param name="show">Draws a view of eleven by eleven tiles and gives the screen, how wide it is, and where the view begins.</param>
internal sealed class AutomapViewArt(int size, int count, Func<int[], (uint[] Pixels, int Width, int Left, int Top)> show) : AutomapArt
{
    private const int Side = 11;
    private uint[][]? all;

    internal override int TileSize => size;

    private protected override uint[] Draw(int look, int picture) => (all ??= [.. Enumerable.Range(0, count).Chunk(Side * Side).SelectMany(Cut)])[picture % count];

    private uint[][] Cut(int[] numbers)
    {
        var (pixels, width, left, top) = show([.. numbers, .. new int[Side * Side - numbers.Length]]);
        return [.. numbers.Select((_, cell) =>
        {
            var tile = new uint[size * size];
            for (var row = 0; row < size; row++)
                pixels.AsSpan((top + cell / Side * size + row) * width + left + cell % Side * size, size).CopyTo(tile.AsSpan(row * size));
            return tile;
        })];
    }
}
