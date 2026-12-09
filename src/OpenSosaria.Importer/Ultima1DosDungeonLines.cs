using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

/// <summary>Reads the DOS dungeon view tables and stroke pictures from the load image of <c>OUT.EXE</c>.</summary>
internal static class Ultima1DosDungeonLines
{
    private const int DataSegment = 0x0d48;
    private const int DataOffset = DataSegment << 4;
    private const int ColumnInsets = 0x3808;
    private const int RowInsets = 0x3814;
    private const int Baselines = 0x24bc;
    private const int PictureOffsets = 0x2480;
    private const int FirstPicture = 0x1d10;
    private const byte MoveMarker = 0x7e;
    private const byte EndMarker = 0x7f;

    internal static Ultima1DosDungeonArt Decode(ReadOnlySpan<byte> loadImage)
    {
        if (loadImage.Length < DataOffset + RowInsets + 2 * Ultima1DosDungeonArt.Depths)
            throw new InvalidDataException("OUT.EXE is too short for the dungeon view tables.");
        var data = loadImage[DataOffset..];
        var pictures = new Ultima1DosDungeonStroke[Ultima1DosDungeonArt.PictureCount][];
        for (var i = 0; i < pictures.Length; i++)
            pictures[i] = ReadPicture(data, BinaryPrimitives.ReadUInt16LittleEndian(data[(PictureOffsets + 2 * i)..]));
        return new Ultima1DosDungeonArt(Words(data, ColumnInsets, Ultima1DosDungeonArt.Depths),
            Words(data, RowInsets, Ultima1DosDungeonArt.Depths), Words(data, Baselines, Ultima1DosDungeonArt.ScaleRows),
            pictures).Validate();
    }

    private static Ultima1DosDungeonStroke[] ReadPicture(ReadOnlySpan<byte> data, int offset)
    {
        // Pictures sit between their first entry and the offset table that follows them.
        if (offset < FirstPicture || offset >= PictureOffsets)
            throw new InvalidDataException("A DOS dungeon picture lies outside its table.");
        var strokes = new List<Ultima1DosDungeonStroke>();
        while (true)
        {
            if (offset >= PictureOffsets)
                throw new InvalidDataException("A DOS dungeon picture has no end marker.");
            var marker = data[offset];
            if (marker == EndMarker)
                return strokes.ToArray();
            var move = marker == MoveMarker;
            if (move)
                offset++;
            if (offset + 2 > PictureOffsets)
                throw new InvalidDataException("A DOS dungeon picture has no end marker.");
            strokes.Add(new(move, (sbyte)data[offset], (sbyte)data[offset + 1]));
            offset += 2;
        }
    }

    private static int[] Words(ReadOnlySpan<byte> data, int offset, int count)
    {
        var words = new int[count];
        for (var i = 0; i < count; i++)
            words[i] = BinaryPrimitives.ReadInt16LittleEndian(data[(offset + 2 * i)..]);
        return words;
    }
}
