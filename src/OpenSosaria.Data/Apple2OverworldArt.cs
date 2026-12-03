using System.IO.Compression;

namespace OpenSosaria.Data;

/// <summary>Apple II mixed-mode masks for the player and each terrain symbol at each map position.</summary>
public sealed class Apple2OverworldArt
{
    internal const string Slot = "overworld-geometry";
    internal const string Encoding = "apple2-hgr-overworld-masks-v1";
    internal const int Positions = 9;
    internal const int TerrainCount = 5;
    public const int Rows = 160;
    public const int LayerBytes = Rows * Apple2TitlePack.BytesPerRow;

    private readonly byte[] masks = new byte[(1 + Positions * TerrainCount) * LayerBytes];

    internal Apple2OverworldArt(Stream data)
    {
        using var decoder = new BrotliStream(data, CompressionMode.Decompress, leaveOpen: true);
        decoder.ReadExactly(masks);
        if (decoder.ReadByte() != -1 || masks.Any(value => value > 0x7f))
            throw new InvalidDataException("Invalid Apple II overworld masks.");
    }

    public ReadOnlySpan<byte> Player => masks.AsSpan(0, LayerBytes);

    public ReadOnlySpan<byte> Terrain(int position, int tile)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, Positions);
        ArgumentOutOfRangeException.ThrowIfLessThan(tile, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tile, TerrainCount);
        return masks.AsSpan((1 + position * TerrainCount + tile - 1) * LayerBytes, LayerBytes);
    }

    internal bool Matches(ReadOnlySpan<byte> expected) => expected.SequenceEqual(masks);
}
