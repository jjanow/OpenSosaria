using System.Buffers.Binary;

namespace OpenSosaria.Importer;

/// <summary>
/// Expands the data Microsoft's EXEPACK packed into a DOS program, by reading it. Nothing of the program is run, and what
/// stands around the packed data is not looked at. See docs/re/ultima4/dos-formats.md, "Programs".
/// </summary>
internal static class Ultima4DosProgram
{
    private const int Paragraph = 16, HeaderLength = 18, LengthAt = 12, SkipAt = 14;
    // The mark at the end of the packer's header and the first bytes of its code.
    private static ReadOnlySpan<byte> Mark => [(byte)'R', (byte)'B', 0x8C, 0xC0, 0x05];

    internal static byte[] Expand(ReadOnlySpan<byte> file)
    {
        if (file.Length < 28 || file[0] != 'M' || file[1] != 'Z')
            throw new InvalidDataException("This is not a DOS program.");
        var image = file[Math.Min(Word(file, 8) * Paragraph, file.Length)..];
        for (var at = 0; at + HeaderLength + 3 <= image.Length; at += Paragraph)
            if (image[(at + HeaderLength - 2)..].StartsWith(Mark))
                return Expand(image, at);
        throw new InvalidDataException("The program is not packed as expected.");
    }

    // The packed data is read from its end to its start.
    private static byte[] Expand(ReadOnlySpan<byte> image, int header)
    {
        var skipped = (Word(image, header + SkipAt) - 1) * Paragraph;
        var (source, target) = (header - skipped, Word(image, header + LengthAt) * Paragraph - skipped);
        if (source <= 0 || source > target)
            throw Damaged();
        var result = new byte[target];
        image[..source].CopyTo(result);
        while (source > 0 && image[source - 1] == 0xFF)
            source--;
        byte command;
        do
        {
            if (source < 3)
                throw Damaged();
            command = image[source - 1];
            var count = Word(image, source - 3);
            source -= 3;
            target -= count;
            switch (command & 0xFE)
            {
                case 0xB0 when source >= 1 && target >= 0:
                    result.AsSpan(target, count).Fill(image[--source]);
                    break;
                case 0xB2 when source >= count && target >= 0:
                    source -= count;
                    image.Slice(source, count).CopyTo(result.AsSpan(target));
                    break;
                default:
                    throw Damaged();
            }
        } while ((command & 1) == 0);
        return result;
    }

    private static int Word(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]);
    private static InvalidDataException Damaged() => new("The program's packed data is damaged.");
}
