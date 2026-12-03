using System.IO.Compression;

namespace OpenSosaria.Data;

/// <summary>Imported Apple II high-resolution masks indexed by component and viewing distance.</summary>
public sealed class Apple2DungeonArt
{
    internal const string Encoding = "apple2-hgr-dungeon-masks-v1";
    public const int Rows = 160;
    public const int LayerBytes = Rows * Apple2TitlePack.BytesPerRow;
    public const int Distances = 10;

    public enum Layer
    {
        EndWall, EndDoor, LeftWall, RightWall, LeftGap, RightGap, LeftDoor, RightDoor,
        Hole, UpLadder, DownLadder, Chest,
        Creature1, Creature2, Creature3, Creature4, Creature5, Creature6, Creature7,
        Creature8, Creature9, Creature10
    }

    internal const int LayerCount = (int)Layer.Creature10 + 1;
    private readonly byte[] masks = new byte[Distances * LayerCount * LayerBytes];

    internal Apple2DungeonArt(Stream data)
    {
        using var decoder = new BrotliStream(data, CompressionMode.Decompress, leaveOpen: true);
        decoder.ReadExactly(masks);
        if (decoder.ReadByte() != -1 || masks.Any(value => value > 0x7f))
            throw new InvalidDataException("Invalid Apple II dungeon masks.");
    }

    public ReadOnlySpan<byte> GetLayer(int distance, Layer layer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(distance);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(distance, Distances);
        ArgumentOutOfRangeException.ThrowIfNegative((int)layer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)layer, LayerCount);
        return masks.AsSpan((distance * LayerCount + (int)layer) * LayerBytes, LayerBytes);
    }
}
