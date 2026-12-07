using static System.Buffers.Binary.BinaryPrimitives;

namespace OpenSosaria.Importer;

/// <summary>Reads typed data from an extracted GS/OS resource fork.</summary>
internal sealed class Apple2GsResourceFork
{
    private const int FileHeaderLength = 140;
    private const int MapHeaderLength = 32;
    private const int ReferenceLength = 20;

    private readonly Dictionary<(ushort Type, uint Id), ReadOnlyMemory<byte>> resources = [];

    internal Apple2GsResourceFork(ReadOnlyMemory<byte> fork)
    {
        var header = fork.Span;
        if (header.Length < FileHeaderLength || ReadUInt32LittleEndian(header) != 0)
            throw new InvalidDataException("Expected a version zero Apple IIGS resource fork.");

        var mapOffset = ReadUInt32LittleEndian(header[4..]);
        var mapLength = ReadUInt32LittleEndian(header[8..]);
        if (mapOffset < FileHeaderLength || mapLength < MapHeaderLength)
            throw new InvalidDataException("Invalid Apple IIGS resource map header.");

        var map = ReadRegion(fork, mapOffset, mapLength).Span;
        var indexOffset = ReadUInt16LittleEndian(map[14..]);
        var allocated = ReadUInt32LittleEndian(map[20..]);
        var used = ReadUInt32LittleEndian(map[24..]);
        if (indexOffset < MapHeaderLength || indexOffset > map.Length || used > allocated ||
            allocated > (map.Length - indexOffset) / ReferenceLength)
            throw new InvalidDataException("Invalid Apple IIGS resource index.");

        for (var i = 0; i < used; i++)
        {
            var reference = map[(indexOffset + i * ReferenceLength)..];
            var type = ReadUInt16LittleEndian(reference);
            var id = ReadUInt32LittleEndian(reference[2..]);
            var offset = ReadUInt32LittleEndian(reference[6..]);
            var length = ReadUInt32LittleEndian(reference[12..]);
            if (type == 0 || offset < FileHeaderLength ||
                (offset < (ulong)mapOffset + mapLength && (ulong)offset + length > mapOffset))
                throw new InvalidDataException("Invalid Apple IIGS resource reference.");

            if (!resources.TryAdd((type, id), ReadRegion(fork, offset, length)))
                throw new InvalidDataException($"Duplicate Apple IIGS resource {type:X4}/{id}.");
        }
    }

    internal ReadOnlyMemory<byte> Read(ushort type, uint id) => resources.TryGetValue((type, id), out var data)
        ? data : throw new InvalidDataException($"Apple IIGS resource {type:X4}/{id} is missing.");

    private static ReadOnlyMemory<byte> ReadRegion(ReadOnlyMemory<byte> fork, uint offset, uint length)
    {
        if (offset > fork.Length || length > fork.Length - offset)
            throw new InvalidDataException("Apple IIGS resource extends beyond the resource fork.");

        return fork.Slice((int)offset, (int)length);
    }
}
