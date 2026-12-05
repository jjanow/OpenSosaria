using System.Buffers.Binary;

namespace OpenSosaria.Data;

internal sealed record Ultima1SurfaceRules(
    ushort[] SpawnThresholds, ushort[] MonsterWeights, ushort[] MonsterDamage, ushort[] WeaponRanges,
    ushort[] PursuitThresholds, ushort[] FoodIntervals)
{
    // The importer retains this load image for byte-for-byte reconstruction in existing modules.
    internal const string LoadImagePath = "sources/rules/out-exe-load-image.bin";
    private const int DataOffset = Ultima1DungeonRules.DataSegment << 4;
    internal Ultima1OutdoorLocations? Locations { get; init; }
    internal Ultima1InventoryRules? Inventory { get; init; }
    internal Ultima1DosText? Text { get; init; }
    internal Ultima1DungeonRules? Dungeon { get; init; }

    internal static Ultima1SurfaceRules Read(Stream loadImage)
    {
        var image = new byte[DataOffset + 0x3a23];
        loadImage.ReadExactly(image);
        var data = image[DataOffset..];
        var text = new Ultima1DosText(data);
        return new(ReadTable(data, 0x16cc, 10), ReadTable(data, 0x3698, 15),
            ReadTable(data, 0x368c, 15), ReadTable(data, 0x26de, Ultima1DosSave.WeaponCount),
            ReadTable(data, 0x36e8, Ultima1DosSave.TransportCount), ReadTable(data, 0x36f8, Ultima1DosSave.TransportCount))
        {
            Locations = new(data),
            Inventory = new(text),
            Text = text,
            Dungeon = new(image)
        };
    }

    private static ushort[] ReadTable(ReadOnlySpan<byte> data, int offset, int count)
    {
        var values = new ushort[count];
        for (var index = 0; index < count; index++)
            values[index] = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + index * sizeof(ushort))..]);
        return values;
    }
}

internal sealed class Ultima1SurfaceRandom(ushort seed)
{
    internal ushort EncounterState { get; private set; } = seed;
    private int pursuitState = 1;

    internal void SetEncounterState(ushort state) => EncounterState = state;

    internal int Roll(int minimum, int maximum)
    {
        var value = NextValue();
        var span = Math.Min(maximum, 255) - minimum;
        if (span <= 0)
            return minimum;

        // DOS keeps the upper endpoint when the input is a nonzero multiple of the span.
        return minimum + (value == 0 ? 0 : 1 + (value - 1) % span);
    }

    internal double RollFraction() => NextValue() / 1024.0;

    private int NextValue()
    {
        var next = unchecked((ushort)(EncounterState + 0x9248));
        EncounterState = (ushort)((next >> 3) | (next << 13));
        return EncounterState & 0x3ff;
    }

    internal bool TryVerticalFirst()
    {
        pursuitState = (pursuitState * 3677 + 3) & 0x7fff;
        return (pursuitState & 1) != 0;
    }
}
