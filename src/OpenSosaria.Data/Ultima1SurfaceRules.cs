using System.Buffers.Binary;

namespace OpenSosaria.Data;

internal sealed record Ultima1SurfaceRules(
    ushort[] SpawnThresholds, ushort[] MonsterWeights, ushort[] MonsterDamage, ushort[] WeaponRanges,
    ushort[] PursuitThresholds, ushort[] FoodIntervals)
{
    // The importer retains this load image for byte-for-byte reconstruction in existing modules.
    internal const string LoadImagePath = "sources/rules/out-exe-load-image.bin";
    private const int DataSegment = 0xd480;
    private const int TransportCount = 8;

    internal static Ultima1SurfaceRules Read(Stream loadImage) => new(
        ReadTable(loadImage, 0x16cc, 10), ReadTable(loadImage, 0x3698, 15),
        ReadTable(loadImage, 0x368c, 15), ReadTable(loadImage, 0x26de, 16),
        ReadTable(loadImage, 0x36e8, TransportCount), ReadTable(loadImage, 0x36f8, TransportCount));

    private static ushort[] ReadTable(Stream loadImage, int offset, int count)
    {
        Span<byte> bytes = stackalloc byte[count * sizeof(ushort)];
        loadImage.Position = DataSegment + offset;
        loadImage.ReadExactly(bytes);
        var values = new ushort[count];
        for (var index = 0; index < count; index++)
            values[index] = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(index * sizeof(ushort))..]);
        return values;
    }
}

internal sealed class Ultima1SurfaceRandom(ushort seed)
{
    private ushort encounterState = seed;
    private int pursuitState = 1;

    internal int Roll(int minimum, int maximum)
    {
        var next = unchecked((ushort)(encounterState + 0x9248));
        encounterState = (ushort)((next >> 3) | (next << 13));
        var value = encounterState & 0x3ff;
        var span = Math.Min(maximum, 255) - minimum;
        if (span <= 0)
            return minimum;

        // DOS keeps the upper endpoint when the input is a nonzero multiple of the span.
        return minimum + (value == 0 ? 0 : 1 + (value - 1) % span);
    }

    internal bool TryVerticalFirst()
    {
        pursuitState = (pursuitState * 3677 + 3) & 0x7fff;
        return (pursuitState & 1) != 0;
    }
}
