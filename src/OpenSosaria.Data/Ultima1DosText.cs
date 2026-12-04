using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

internal sealed class Ultima1DosText(byte[] data)
{
    internal string ReadName(int table, int index) =>
        Read(BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(table + index * sizeof(ushort))));

    internal string Read(int offset)
    {
        if (offset >= data.Length)
            throw new InvalidDataException("The DOS outdoor text pointer is outside the data segment.");

        var text = data.AsSpan(offset);
        var length = text.IndexOf((byte)0);
        if (length < 0)
            throw new InvalidDataException("The DOS outdoor text has no terminator.");
        return Ultima1CharacterCreation.NameEncoding.GetString(text[..length]);
    }
}
