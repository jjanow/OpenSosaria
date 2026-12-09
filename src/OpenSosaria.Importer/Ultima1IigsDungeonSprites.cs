using OpenSosaria.Data;
using static System.Buffers.Binary.BinaryPrimitives;

namespace OpenSosaria.Importer;

/// <summary>
/// Reads the Vitesse dungeon creature pictures (type 1 resources <c>40</c>-<c>5a</c>) as a picture format. Each
/// picture is stored as a list of screen-store records. This reader recognises only the record forms these pictures
/// use and writes the pixels they describe to plain images; any other byte fails the import. The records are never
/// run. See docs/re/ultima1/iigs-presentation.md, "Dungeon creature pictures", and the decisions log (s154).
/// </summary>
internal static class Ultima1IigsDungeonSprites
{
    private const ushort ArtType = 1;
    private const uint FirstSprite = 0x40;
    private const uint DungeonPalette = 0x14;
    private const int PaletteLength = 32;
    private const int EntryTable = PaletteLength;
    private const int CodeStart = EntryTable + Ultima1IigsDungeon.SpriteDistances * 2;

    // The records address the 320x200 super hi-res screen: 160 bytes a row from 2000, two pixels a byte.
    private const int ScreenBase = 0x2000;
    private const int RowBytes = Ultima1IigsDungeon.ScreenWidth / 2;
    private const int ScreenEnd = ScreenBase + RowBytes * Ultima1IigsDungeon.ScreenHeight;

    // Record bytes. A fill word is set by SetFill and used by Store, ClearBits and SetBits.
    private const byte SetFill = 0xa9;
    private const byte Store = 0x8d;
    private const byte StoreZero = 0x9c;
    private const byte MaskedLoad = 0xad;
    private const byte MaskedAnd = 0x29;
    private const byte MaskedOr = 0x09;
    private const byte ClearBits = 0x1c;
    private const byte SetBits = 0x0c;
    private const byte EndOfPicture = 0x6b;
    private const int MaskedRecordLength = 12;

    private const byte Untouched = Ultima1IigsDungeon.Untouched;
    private const int FullNibble = 15;

    internal sealed record Frame(int X, int Y, int Width, int Height, byte[] Pixels);

    internal sealed record Sprite(uint[] Palette, Frame[] Frames);

    internal sealed record Art(uint[] Palette, Sprite[] Sprites);

    internal static Art Decode(Apple2GsResourceFork fork)
    {
        var sprites = new Sprite[Ultima1IigsDungeon.SpriteCount];
        for (var i = 0; i < sprites.Length; i++)
            sprites[i] = DecodeSprite(Ultima1IigsGraphics.Unpack(fork.Read(ArtType, FirstSprite + (uint)i).Span));
        return new(Ultima1IigsGraphics.ReadPalette(fork, DungeonPalette), sprites);
    }

    /// <summary>Decodes one unpacked picture: a palette, five entry offsets, then the store records.</summary>
    internal static Sprite DecodeSprite(ReadOnlySpan<byte> picture)
    {
        if (picture.Length < CodeStart)
            throw new InvalidDataException("Truncated Vitesse dungeon picture.");
        var entries = new int[Ultima1IigsDungeon.SpriteDistances + 1];
        for (var i = 0; i < Ultima1IigsDungeon.SpriteDistances; i++)
            entries[i] = ReadUInt16LittleEndian(picture[(EntryTable + i * 2)..]);
        entries[^1] = picture.Length;
        if (entries[0] != CodeStart)
            throw new InvalidDataException("Vitesse dungeon picture records must follow the entry table.");

        var frames = new Frame[Ultima1IigsDungeon.SpriteDistances];
        for (var i = 0; i < frames.Length; i++)
        {
            if (entries[i + 1] <= entries[i])
                throw new InvalidDataException("Vitesse dungeon picture entries must ascend.");
            frames[i] = DecodeEntry(picture, entries[i], entries[i + 1]);
        }
        return new(Ultima1IigsGraphics.DecodePalette(picture[..PaletteLength]), frames);
    }

    private static Frame DecodeEntry(ReadOnlySpan<byte> picture, int start, int end)
    {
        var screen = new byte[Ultima1IigsDungeon.ScreenWidth * Ultima1IigsDungeon.ScreenHeight];
        Array.Fill(screen, Untouched);
        int? fill = null;
        var at = start;
        while (true)
        {
            if (at >= end)
                throw new InvalidDataException("Vitesse dungeon picture entry has no end record.");
            var record = picture[at];
            if (record == EndOfPicture)
            {
                if (at + 1 != end)
                    throw new InvalidDataException("Unexpected data after a Vitesse dungeon picture entry.");
                return Crop(screen);
            }

            if (record == MaskedLoad)
            {
                if (end - at < MaskedRecordLength || picture[at + 3] != MaskedAnd || picture[at + 6] != MaskedOr ||
                    picture[at + 9] != Store || Word(picture, at + 1) != Word(picture, at + 10))
                    throw Unsupported(at);
                int mask = Word(picture, at + 4), value = Word(picture, at + 7), address = Word(picture, at + 1);
                ForEachPixel(address, at, (pixel, shift) =>
                {
                    var keep = mask >> shift & FullNibble;
                    var paint = value >> shift & FullNibble;
                    if (keep == FullNibble && paint == 0)
                        return;
                    if (keep != 0)
                        throw Unsupported(at);
                    screen[pixel] = (byte)paint;
                });
                fill = null;
                at += MaskedRecordLength;
                continue;
            }

            if (end - at < 3)
                throw Unsupported(at);
            var operand = Word(picture, at + 1);
            switch (record)
            {
                case SetFill:
                    fill = operand;
                    break;
                case StoreZero:
                    ForEachPixel(operand, at, (pixel, _) => screen[pixel] = 0);
                    break;
                case Store when fill is { } word:
                    ForEachPixel(operand, at, (pixel, shift) => screen[pixel] = (byte)(word >> shift & FullNibble));
                    break;
                case ClearBits or SetBits when fill is { } bits:
                    var set = record == SetBits;
                    ForEachPixel(operand, at, (pixel, shift) =>
                    {
                        var nibble = bits >> shift & FullNibble;
                        if (nibble == FullNibble)
                            screen[pixel] = set ? (byte)FullNibble : (byte)0;
                        else if (nibble != 0)
                            throw Unsupported(at);
                    });
                    break;
                default:
                    throw Unsupported(at);
            }
            at += 3;
        }

    }

    private static int Word(ReadOnlySpan<byte> picture, int offset) => ReadUInt16LittleEndian(picture[offset..]);

    // A record's word covers two screen bytes, low byte first; each byte holds its left pixel in the high nibble.
    // The callback receives the pixel index and the shift that selects that pixel's nibble from the word.
    private static void ForEachPixel(int address, int at, Action<int, int> pixel)
    {
        if (address < ScreenBase || address + 1 >= ScreenEnd)
            throw new InvalidDataException($"Vitesse dungeon picture writes outside the screen at offset {at}.");
        for (var b = 0; b < 2; b++)
        {
            var offset = address + b - ScreenBase;
            var (row, column) = (offset / RowBytes, offset % RowBytes * 2);
            var first = row * Ultima1IigsDungeon.ScreenWidth + column;
            pixel(first, b * 8 + 4);
            pixel(first + 1, b * 8);
        }
    }

    private static Frame Crop(byte[] screen)
    {
        int width = Ultima1IigsDungeon.ScreenWidth, height = Ultima1IigsDungeon.ScreenHeight;
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (screen[y * width + x] == Untouched)
                continue;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y);
        }
        if (right < 0)
            return new(0, 0, 0, 0, []);

        var pixels = new byte[(right - left + 1) * (bottom - top + 1)];
        for (var y = top; y <= bottom; y++)
            screen.AsSpan(y * width + left, right - left + 1).CopyTo(pixels.AsSpan((y - top) * (right - left + 1)));
        return new(left, top, right - left + 1, bottom - top + 1, pixels);
    }

    private static InvalidDataException Unsupported(int at) =>
        new($"Unsupported record in a Vitesse dungeon picture at offset {at}.");
}
