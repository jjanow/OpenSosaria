using System.Buffers.Binary;

namespace OpenSosaria.Importer;

internal sealed record DosMzHeader(ushort[] Words, DosMzHeader.Relocation[] Relocations,
    byte[] BeforeRelocations, byte[] AfterRelocations)
{
    private const int FixedLength = 28;

    internal sealed record Relocation(ushort Offset, ushort Segment);

    internal static DosMzHeader Decode(ReadOnlySpan<byte> original, int headerLength)
    {
        var words = new ushort[14];
        for (var i = 0; i < words.Length; i++)
            words[i] = BinaryPrimitives.ReadUInt16LittleEndian(original[(i * 2)..]);

        var relocationStart = words[12];
        var relocationEnd = Validate(words, headerLength, original.Length);
        var relocations = new Relocation[words[3]];
        for (var i = 0; i < relocations.Length; i++)
        {
            var record = original.Slice(relocationStart + i * 4, 4);
            relocations[i] = new(BinaryPrimitives.ReadUInt16LittleEndian(record),
                BinaryPrimitives.ReadUInt16LittleEndian(record[2..]));
        }
        return new(words, relocations, original[FixedLength..relocationStart].ToArray(),
            original[relocationEnd..headerLength].ToArray());
    }

    internal void Encode(Span<byte> header, int fileLength)
    {
        var relocationEnd = Validate(Words, header.Length, fileLength);
        var relocationStart = Words[12];
        if (Relocations.Length != Words[3] || BeforeRelocations.Length != relocationStart - FixedLength ||
            AfterRelocations.Length != header.Length - relocationEnd)
            throw new InvalidDataException("MZ relocation count or header padding does not match the header.");

        for (var i = 0; i < Words.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(header[(i * 2)..], Words[i]);
        BeforeRelocations.CopyTo(header[FixedLength..]);
        for (var i = 0; i < Relocations.Length; i++)
        {
            var record = header.Slice(relocationStart + i * 4, 4);
            BinaryPrimitives.WriteUInt16LittleEndian(record, Relocations[i].Offset);
            BinaryPrimitives.WriteUInt16LittleEndian(record[2..], Relocations[i].Segment);
        }
        AfterRelocations.CopyTo(header[relocationEnd..]);
    }

    private static int Validate(ushort[] words, int headerLength, int fileLength)
    {
        if (words.Length != 14 || words[0] != 0x5a4d || words[4] * 16 != headerLength ||
            words[1] != fileLength % 512 || words[2] != (fileLength + 511) / 512)
            throw new InvalidDataException("Invalid MZ signature, header size or declared file size.");

        var relocationEnd = words[12] + words[3] * 4;
        if (words[12] < FixedLength || relocationEnd > headerLength)
            throw new InvalidDataException("MZ relocation table extends outside the header.");

        return relocationEnd;
    }
}
