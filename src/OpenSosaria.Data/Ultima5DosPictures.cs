using System.Buffers.Binary;

namespace OpenSosaria.Data;

/// <summary>A picture in one of the display's colours a pixel.</summary>
/// <param name="Width">Rounded up to whole characters, as the driver copies them.</param>
/// <param name="Drawn">The width in pixels that the file gives.</param>
/// <param name="Mask">1 where the ground stays, or null for a picture without a mask.</param>
public sealed record Ultima5Picture(int Width, int Drawn, int Height, byte[] Pixels, byte[]? Mask = null);

/// <summary>Reads the packed picture and tile files of the Origin DOS edition. See docs/re/ultima5/dos-formats.md.</summary>
public static class Ultima5DosPictures
{
    /// <summary>Unpacks a file of codes of 9 to 12 bits, which starts with the length of what it holds (routines 125d, 135a).</summary>
    public static byte[] Unpack(ReadOnlySpan<byte> file)
    {
        const int lengthSize = 4, firstWidth = 9, lastWidth = 12, restart = 0x100, end = 0x101, firstFree = 0x102, largest = 0x40000;
        var length = BinaryPrimitives.ReadInt32LittleEndian(file);
        if (length is < 0 or > largest)
            throw new InvalidDataException("A picture file is damaged.");
        var output = new List<byte>(length);
        // A string is where the output has it.
        Span<(int Start, int Length)> strings = stackalloc (int, int)[1 << lastWidth];
        int place = lengthSize * 8, width = firstWidth, free = firstFree;
        (int Start, int Length) previous = default;
        while (true)
        {
            var code = 0;
            for (var bit = 0; bit < width; bit++, place++)
                if (place / 8 < file.Length)
                    code |= (file[place / 8] >> place % 8 & 1) << bit;
                else
                    throw new InvalidDataException("A picture file ends too early.");
            if (code == end)
                break;
            if (code == restart)
            {
                (width, free, previous) = (firstWidth, firstFree, default);
                continue;
            }
            if (code > free || code == free && previous.Length == 0 || output.Count > length)
                throw new InvalidDataException("A picture file is damaged.");
            var start = output.Count;
            if (code < restart)
                output.Add((byte)code);
            else
            {
                // The string that is only now complete is the one before with its own first byte.
                var known = code == free ? (previous.Start, Length: previous.Length + 1) : strings[code];
                for (var i = 0; i < known.Length; i++)
                    output.Add(output[known.Start + i]);
            }
            if (previous.Length != 0 && free < strings.Length)
            {
                strings[free++] = (previous.Start, previous.Length + 1);
                if (free == 1 << width && width < lastWidth)
                    width++;
            }
            previous = (start, output.Count - start);
        }
        return output.Count == length ? [.. output] : throw new InvalidDataException("A picture file is damaged.");
    }

    /// <summary>The pictures of an unpacked file. A picture that the file leaves out is null.</summary>
    public static Ultima5Picture?[] Read(ReadOnlySpan<byte> file, bool isCga)
    {
        const int entrySize = 4, headerSize = 4;
        var pictures = new Ultima5Picture?[Word(file, 0)];
        for (var i = 0; i < pictures.Length; i++)
        {
            int at = Word(file, 2 + i * entrySize), maskAt = Word(file, 4 + i * entrySize);
            if (at == 0)
                continue;
            int drawn = Word(file, at), height = Word(file, at + 2), width = isCga ? (drawn + 3) / 4 * 4 : (drawn + 7) / 8 * 8;
            pictures[i] = new(width, drawn, height, Colours(file.Slice(at + headerSize, width * height * Bits(isCga) / 8), isCga),
                maskAt == 0 ? null : Unfold(file.Slice(maskAt + headerSize, (width + 7) / 8 * height), 1));
        }
        return pictures;
    }

    /// <summary>The pictures of one colour in an unpacked file, such as the letters of PROPORT.PCS.</summary>
    public static Ultima5Picture[] ReadBits(ReadOnlySpan<byte> file)
    {
        const int headerSize = 4;
        var pictures = new Ultima5Picture[Word(file, 0)];
        for (var i = 0; i < pictures.Length; i++)
        {
            int at = Word(file, 2 + i * 2), drawn = Word(file, at), width = (drawn + 7) / 8 * 8, height = Word(file, at + 2);
            pictures[i] = new(width, drawn, height, Unfold(file.Slice(at + headerSize, width * height / 8), 1), null);
        }
        return pictures;
    }

    internal const int TileSize = 16;

    /// <summary>The 512 tiles of 16 by 16 pixels, one after another.</summary>
    public static byte[] ReadTiles(ReadOnlySpan<byte> file, bool isCga)
    {
        const int pixels = 512 * TileSize * TileSize;
        return Colours(file[..(pixels * Bits(isCga) / 8)], isCga);
    }

    private static int Bits(bool isCga) => isCga ? 2 : 4;
    private static byte[] Colours(ReadOnlySpan<byte> packed, bool isCga) => Unfold(packed, Bits(isCga));

    private static byte[] Unfold(ReadOnlySpan<byte> packed, int bits)
    {
        var perByte = 8 / bits;
        var pixels = new byte[packed.Length * perByte];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)(packed[i / perByte] >> 8 - bits - i % perByte * bits & (1 << bits) - 1);
        return pixels;
    }

    private static int Word(ReadOnlySpan<byte> file, int at) => BinaryPrimitives.ReadUInt16LittleEndian(file[at..]);
}
