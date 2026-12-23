using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

/// <summary>Turns the CGA art of the Origin DOS edition into colours from 0 to 3. See docs/re/ultima4/dos-formats.md, "Pictures".</summary>
internal static class Ultima4CgaPictures
{
    private const int PixelsPerByte = 4, RowBytes = Ultima4DosFiles.ScreenWidth / PixelsPerByte, Rows = Ultima4DosFiles.ScreenHeight;

    internal static byte[] Decode(Ultima4DosFile file, ReadOnlySpan<byte> content) => file.Kind switch
    {
        Ultima4DosFileKind.Tiles => Blocks(content, Ultima4DosFiles.TileSize),
        Ultima4DosFileKind.Font => Blocks(content, Ultima4DosFiles.CharacterSize),
        Ultima4DosFileKind.Picture => file.IsPacked ? SavedMemory(Ultima4DosPictures.Unpack(content)) : ColourRuns(content),
        _ => throw new ArgumentException($"{file.Name} holds no art.", nameof(file))
    };

    /// <summary>Four pixels a byte, the left one in the highest bits.</summary>
    private static byte[] Pixels(ReadOnlySpan<byte> bytes)
    {
        var pixels = new byte[bytes.Length * PixelsPerByte];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)(bytes[i / PixelsPerByte] >> 6 - i % PixelsPerByte * 2 & 3);
        return pixels;
    }

    /// <summary>Squares whose even rows come before their odd ones.</summary>
    internal static byte[] Blocks(ReadOnlySpan<byte> bytes, int size)
    {
        var rowBytes = size / PixelsPerByte;
        var ordered = new byte[bytes.Length];
        for (var row = 0; row < bytes.Length / rowBytes; row++)
        {
            var (block, inBlock) = (row / size, row % size);
            bytes.Slice((block * size + inBlock / 2 + inBlock % 2 * size / 2) * rowBytes, rowBytes).CopyTo(ordered.AsSpan(row * rowBytes));
        }
        return Pixels(ordered);
    }

    /// <summary>The CGA's memory as BASIC saves it: seven bytes of header, then the even rows and from 2000 the odd ones.</summary>
    internal static byte[] SavedMemory(ReadOnlySpan<byte> saved)
    {
        const int memory = 0x4000, oddRows = 0x2000;
        ReadOnlySpan<byte> header = [0xFD, 0x00, 0xB8, 0x00, 0x00, 0x00, 0x40];
        if (saved.Length != header.Length + memory || !saved.StartsWith(header))
            throw new InvalidDataException("A CGA picture is not a saved screen.");
        saved = saved[header.Length..];
        var ordered = new byte[RowBytes * Rows];
        for (var row = 0; row < Rows; row++)
            saved.Slice(row / 2 * RowBytes + row % 2 * oddRows, RowBytes).CopyTo(ordered.AsSpan(row * RowBytes));
        return Pixels(ordered);
    }

    /// <summary>A PCPaint picture of 320 by 200 in four colours: runs in blocks, from the bottom row up.</summary>
    internal static byte[] ColourRuns(ReadOnlySpan<byte> content)
    {
        const int mark = 0x1234, planes = 10, extraLength = 15, headerLength = 17, blockHeader = 5;
        // Two bits a pixel in one plane, FF, the CGA's mode as the letter A, and a palette.
        ReadOnlySpan<byte> kind = [2, 0xFF, (byte)'A', 1, 0];
        if (content.Length < headerLength || Word(content, 0) != mark || Word(content, 2) != Ultima4DosFiles.ScreenWidth ||
            Word(content, 4) != Rows || !content[planes..].StartsWith(kind))
            throw new InvalidDataException("A CGA picture is not one of PCPaint in four colours.");
        var at = headerLength + Word(content, extraLength);
        var blocks = Word(content, at);
        at += 2;
        var ordered = new byte[RowBytes * Rows];
        var count = 0;
        for (; blocks > 0; blocks--)
        {
            var end = at + Word(content, at);
            var runMark = Byte(content, at + 4);
            at += blockHeader;
            while (at < end)
            {
                var (length, value) = (1, Byte(content, at++));
                if (value == runMark)
                {
                    length = Byte(content, at++);
                    if (length == 0)
                    {
                        length = Word(content, at);
                        at += 2;
                    }
                    value = Byte(content, at++);
                }
                if (count + length > ordered.Length)
                    throw new InvalidDataException("A CGA picture is too long.");
                for (; length > 0; length--, count++)
                    ordered[(Rows - 1 - count / RowBytes) * RowBytes + count % RowBytes] = (byte)value;
            }
            if (at != end)
                throw new InvalidDataException("A run in a CGA picture is not complete.");
        }
        return count == ordered.Length ? Pixels(ordered) : throw new InvalidDataException("A CGA picture is too short.");

        static int Byte(ReadOnlySpan<byte> bytes, int at) => at < bytes.Length ? bytes[at] :
            throw new InvalidDataException("A CGA picture is cut off.");
        static int Word(ReadOnlySpan<byte> bytes, int at) => at + 1 < bytes.Length ? BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]) :
            throw new InvalidDataException("A CGA picture is cut off.");
    }
}
