using OpenSosaria.Data;
using static System.Buffers.Binary.BinaryPrimitives;

namespace OpenSosaria.Importer;

/// <summary>Decodes the Vitesse Ultima I pictures, palettes and tile atlas from the GS/OS resource fork.</summary>
internal static class Ultima1IigsGraphics
{
    private const ushort ArtType = 1;
    private const int PlateWidth = 320;
    private const int PlateHeight = 200;
    private const int PaletteLength = 32;

    private const uint PublisherPlate = 1;
    private const uint PublisherPalette = 7;
    private const uint TitlePlate = 2;
    private const uint TitlePalette = 3;
    private const uint CreditsPlate = 10;
    private const uint CreditsPalette = 11;
    private const uint AssociationPlate = 0x32;
    private const uint AssociationPalette = 0x33;
    private const uint EndingPlate = 0x0e;
    private const uint EndingPalette = 0x0f;
    private const uint EndingFadePalette = 0x11;
    private const uint DeathPicture = 0x19;
    private const uint DeathPalette = 0x06;

    // Resource 8 holds 352 text and settlement cells of 8x8 pixels followed by 48 surface tiles of 16x16.
    private const uint TileAtlas = 8;
    private const int AtlasLength = 0x4400;
    private const int SurfaceTileOffset = 0x2c00;
    private const int CellSize = 8;
    private const int CellCount = SurfaceTileOffset / (CellSize * CellSize / 2);
    private const int SurfaceTileSize = 16;
    private const int SurfaceTileCount = (AtlasLength - SurfaceTileOffset) / (SurfaceTileSize * SurfaceTileSize / 2);
    private const uint SurfacePalette = 4;
    private const uint SettlementPalette = 0x0c;

    // Tile animation that the original applies to its in-memory atlas (see iigs-presentation.md).
    private const int WaterTile = 0;
    private const int CastleTile = 4;
    private const int TownTile = 6;
    private const int FrigateTile = 12;
    private static readonly (int Tile, int First, int Second)[] FlagSwaps =
        [(CastleTile, 0x05, 0x15), (TownTile, 0x12, 0x22), (FrigateTile, 0x0c, 0x1c)];
    private const int FlagSwapBytes = 2;

    // The flight sprite sheet: 48 records listed by a table of little-endian offsets.
    private const uint FlightSprites = 0x0d;
    private const uint FlightPalette = 9;
    private const int FlightSpriteCount = Ultima1IigsTiles.FlightSpriteCount;

    internal sealed record Image(int Width, int Height, int Frames, byte[] Pixels, uint[] Palette);

    internal sealed record Art(Image Publisher, Image Title, Image Credits)
    {
        internal required Image Association { get; init; }
        internal required Image Surface { get; init; }
        internal required Image Settlement { get; init; }
        internal required Image Ending { get; init; }
        internal required uint[] EndingFade { get; init; }
        internal required Image Death { get; init; }
        internal required Image Flight { get; init; }
        internal required (int Width, int Height)[] FlightSizes { get; init; }
    }

    internal static Art Decode(Apple2GsResourceFork fork)
    {
        var flight = ReadFlightSprites(fork, out var sizes);
        return new(ReadPlate(fork, PublisherPlate, PublisherPalette), ReadPlate(fork, TitlePlate, TitlePalette),
            ReadPlate(fork, CreditsPlate, CreditsPalette))
        {
            Association = ReadPlate(fork, AssociationPlate, AssociationPalette),
            Surface = ReadSurfaceTiles(fork),
            Settlement = ReadCells(fork),
            Ending = ReadPlate(fork, EndingPlate, EndingPalette),
            EndingFade = ReadPalette(fork, EndingFadePalette),
            Death = ReadPicture(fork, DeathPicture, DeathPalette),
            Flight = flight,
            FlightSizes = sizes
        };
    }

    /// <summary>Unpacks the LZSS-style stream used by Vitesse's type 1 pictures, tiles and music.</summary>
    internal static byte[] Unpack(ReadOnlySpan<byte> source)
    {
        if (source.Length < 2)
            throw new InvalidDataException("Truncated Vitesse packed resource.");
        var packed = new byte[ReadUInt16LittleEndian(source)];
        int input = 2, output = 0;
        while (output < packed.Length)
        {
            if (input == source.Length)
                throw new InvalidDataException("Truncated Vitesse packed flags.");
            var flags = source[input++];
            for (var bit = 0; bit < 8 && output < packed.Length; bit++)
            {
                if ((flags & (1 << bit)) != 0)
                {
                    if (input == source.Length)
                        throw new InvalidDataException("Truncated Vitesse packed literal.");
                    packed[output++] = source[input++];
                    continue;
                }

                if (source.Length - input < 2)
                    throw new InvalidDataException("Truncated Vitesse packed match.");
                var token = ReadUInt16LittleEndian(source[input..]);
                input += 2;
                var distance = 4096 - (token & 4095);
                var length = (token >> 12) + 3;
                if (distance > output || length > packed.Length - output)
                    throw new InvalidDataException("Invalid Vitesse packed match.");
                for (var i = 0; i < length; i++, output++)
                    packed[output] = packed[output - distance];
            }
        }
        if (input != source.Length)
            throw new InvalidDataException("Unexpected data after Vitesse packed resource.");
        return packed;
    }

    private static Image ReadPlate(Apple2GsResourceFork fork, uint imageId, uint paletteId)
    {
        var packed = Unpack(fork.Read(ArtType, imageId).Span);
        if (packed.Length != PlateWidth * PlateHeight / 2)
            throw new InvalidDataException("Invalid Vitesse full-screen picture.");
        return new(PlateWidth, PlateHeight, 1, Expand(packed), ReadPalette(fork, paletteId));
    }

    // A small picture starts with its width in bytes and its height, then two placement bytes.
    private static Image ReadPicture(Apple2GsResourceFork fork, uint imageId, uint paletteId)
    {
        var packed = Unpack(fork.Read(ArtType, imageId).Span);
        if (packed.Length < 4 || packed.Length != 4 + packed[0] * packed[1])
            throw new InvalidDataException("Invalid Vitesse picture.");
        return new(packed[0] * 2, packed[1], 1, Expand(packed.AsSpan(4)), ReadPalette(fork, paletteId));
    }

    private static Image ReadSurfaceTiles(Apple2GsResourceFork fork)
    {
        var atlas = ReadAtlas(fork);
        var tileBytes = SurfaceTileSize * SurfaceTileSize / 2;
        var rowBytes = SurfaceTileSize / 2;
        var frames = new List<byte[]>();
        for (var tile = 0; tile < SurfaceTileCount; tile++)
            frames.Add(atlas.AsSpan(SurfaceTileOffset + tile * tileBytes, tileBytes).ToArray());

        // Water scrolls down one row at a time, so its later phases follow the 48 tiles.
        var water = frames[WaterTile];
        for (var phase = 1; phase < SurfaceTileSize; phase++)
        {
            var shifted = new byte[tileBytes];
            for (var row = 0; row < SurfaceTileSize; row++)
                water.AsSpan(row * rowBytes, rowBytes)
                    .CopyTo(shifted.AsSpan((row + phase) % SurfaceTileSize * rowBytes));
            frames.Add(shifted);
        }

        // Flags wave by exchanging two short spans of the same tile.
        foreach (var (tile, first, second) in FlagSwaps)
        {
            var waved = (byte[])frames[tile].Clone();
            waved.AsSpan(second, FlagSwapBytes).CopyTo(waved.AsSpan(first));
            frames[tile].AsSpan(first, FlagSwapBytes).CopyTo(waved.AsSpan(second));
            frames.Add(waved);
        }

        return new(SurfaceTileSize, SurfaceTileSize, frames.Count, Expand(frames.SelectMany(frame => frame).ToArray()),
            ReadPalette(fork, SurfacePalette));
    }

    private static Image ReadCells(Apple2GsResourceFork fork)
    {
        var atlas = ReadAtlas(fork);
        return new(CellSize, CellSize, CellCount, Expand(atlas.AsSpan(0, SurfaceTileOffset)),
            ReadPalette(fork, SettlementPalette));
    }

    private static byte[] ReadAtlas(Apple2GsResourceFork fork)
    {
        var atlas = Unpack(fork.Read(ArtType, TileAtlas).Span);
        if (atlas.Length != AtlasLength)
            throw new InvalidDataException("Invalid Vitesse tile atlas.");
        return atlas;
    }

    // Sprites are stored as frames of a common cell so the pack keeps one rectangular sheet.
    private const int FlightCellWidth = Ultima1IigsTiles.FlightCellWidth;
    private const int FlightCellHeight = Ultima1IigsTiles.FlightCellHeight;

    private static Image ReadFlightSprites(Apple2GsResourceFork fork, out (int Width, int Height)[] sizes)
    {
        var sheet = Unpack(fork.Read(ArtType, FlightSprites).Span);
        if (sheet.Length < FlightSpriteCount * 2)
            throw new InvalidDataException("Invalid Vitesse flight sprite table.");
        sizes = new (int, int)[FlightSpriteCount];
        var pixels = new byte[FlightCellWidth * FlightCellHeight * FlightSpriteCount];
        for (var sprite = 0; sprite < FlightSpriteCount; sprite++)
        {
            int offset = ReadUInt16LittleEndian(sheet.AsSpan(sprite * 2));
            if (offset > sheet.Length - 2)
                throw new InvalidDataException("Invalid Vitesse flight sprite offset.");
            int widthBytes = sheet[offset], height = sheet[offset + 1];
            if (widthBytes * 2 > FlightCellWidth || height > FlightCellHeight ||
                widthBytes * height > sheet.Length - offset - 2)
                throw new InvalidDataException("Invalid Vitesse flight sprite size.");
            sizes[sprite] = (widthBytes * 2, height);
            var expanded = Expand(sheet.AsSpan(offset + 2, widthBytes * height));
            for (var y = 0; y < height; y++)
                expanded.AsSpan(y * widthBytes * 2, widthBytes * 2).CopyTo(
                    pixels.AsSpan((sprite * FlightCellHeight + y) * FlightCellWidth));
        }
        return new(FlightCellWidth, FlightCellHeight, FlightSpriteCount, pixels, ReadPalette(fork, FlightPalette));
    }

    private static byte[] Expand(ReadOnlySpan<byte> packed)
    {
        var pixels = new byte[packed.Length * 2];
        for (var i = 0; i < packed.Length; i++)
        {
            pixels[2 * i] = (byte)(packed[i] >> 4);
            pixels[2 * i + 1] = (byte)(packed[i] & 15);
        }
        return pixels;
    }

    internal static uint[] ReadPalette(Apple2GsResourceFork fork, uint paletteId) =>
        DecodePalette(fork.Read(ArtType, paletteId).Span);

    /// <summary>Sixteen little-endian words of four-bit red, green and blue, as 24-bit RGB.</summary>
    internal static uint[] DecodePalette(ReadOnlySpan<byte> palette)
    {
        if (palette.Length != PaletteLength)
            throw new InvalidDataException("Invalid Vitesse palette.");
        var colors = new uint[16];
        for (var i = 0; i < colors.Length; i++)
        {
            var color = ReadUInt16LittleEndian(palette[(i * 2)..]);
            colors[i] = (uint)(((color >> 8 & 15) * 17 << 16) | ((color >> 4 & 15) * 17 << 8) | ((color & 15) * 17));
        }
        return colors;
    }
}
