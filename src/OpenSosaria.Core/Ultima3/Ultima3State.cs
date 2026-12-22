namespace OpenSosaria.Core;

/// <summary>Where the party is. The values are those of the DOS edition's place byte.</summary>
public enum Ultima3Place : byte { Sosaria = 0, Dungeon = 1, Towne = 2, Castle = 3, Shrine = 4, Combat = 0x80, Ambrosia = 0xFF }

/// <summary>A 64-byte roster or party record. Named fields are added here once their use in the program is known.</summary>
public sealed class Ultima3Character
{
    public const int Length = 64;
    private readonly byte[] data;

    public Ultima3Character(ReadOnlySpan<byte> record)
    {
        if (record.Length != Length)
            throw new ArgumentException($"A character record has {Length} bytes.", nameof(record));
        data = record.ToArray();
    }

    /// <summary>The raw record, in the layout of ROSTER.ULT and PARTY.ULT.</summary>
    internal Span<byte> Record => data;

    internal const byte Good = (byte)'G', Poisoned = (byte)'P', Dead = (byte)'D', Ashes = (byte)'A';
    internal byte MarksAndCards { get => data[0x0E]; set => data[0x0E] = value; }
    internal byte Torches { get => data[0x0F]; set => data[0x0F] = value; }
    internal byte InParty { get => data[0x10]; set => data[0x10] = value; }
    internal byte Status { get => data[0x11]; set => data[0x11] = value; }
    internal byte Strength { get => data[0x12]; set => data[0x12] = value; }
    internal byte Dexterity { get => data[0x13]; set => data[0x13] = value; }
    internal byte Intelligence { get => data[0x14]; set => data[0x14] = value; }
    internal byte Wisdom { get => data[0x15]; set => data[0x15] = value; }
    internal byte Race { get => data[0x16]; set => data[0x16] = value; }
    internal byte Profession { get => data[0x17]; set => data[0x17] = value; }
    internal byte Sex { get => data[0x18]; set => data[0x18] = value; }
    internal byte MagicPoints { get => data[0x19]; set => data[0x19] = value; }
    internal ushort HitPoints { get => Word(0x1A); set => SetWord(0x1A, value); }
    internal ushort MaximumHitPoints { get => Word(0x1C); set => SetWord(0x1C, value); }
    internal ushort Experience { get => Word(0x1E); set => SetWord(0x1E, value); }
    /// <summary>The hundredths below the food total.</summary>
    internal byte FoodFraction { get => data[0x20]; set => data[0x20] = value; }
    internal ushort Food { get => Word(0x21); set => SetWord(0x21, value); }
    internal ushort Gold { get => Word(0x23); set => SetWord(0x23, value); }
    internal byte Gems { get => data[0x25]; set => data[0x25] = value; }
    internal byte Keys { get => data[0x26]; set => data[0x26] = value; }
    internal byte Powders { get => data[0x27]; set => data[0x27] = value; }
    /// <summary>The armour worn, then the count of each kind owned from index 1.</summary>
    internal Span<byte> Armour => data.AsSpan(0x28, 8);
    /// <summary>The weapon readied, then the count of each kind owned from index 1.</summary>
    internal Span<byte> Weapons => data.AsSpan(0x30, 16);
    internal const int TorchesOffset = 0x0F, AttributesOffset = 0x12, GemsOffset = 0x25, KeysOffset = 0x26, PowdersOffset = 0x27, ArmourOffset = 0x28, WeaponsOffset = 0x30;
    internal bool IsActive => Status is Good or Poisoned;
    public string Name => System.Text.Encoding.ASCII.GetString(data.AsSpan(0, 14)).Split('\0')[0];

    private ushort Word(int offset) => (ushort)(data[offset] | data[offset + 1] << 8);
    private void SetWord(int offset, ushort value)
    {
        data[offset] = (byte)value;
        data[offset + 1] = (byte)(value >> 8);
    }
    public byte[] ToRecord() => [.. data];
}

/// <summary>The 18-byte party header and the four active characters of PARTY.ULT.</summary>
public sealed partial class Ultima3Party
{
    public const int HeaderLength = 18;
    public const int MaximumMembers = 4;
    public const int Length = HeaderLength + MaximumMembers * Ultima3Character.Length;
    private readonly byte[] header;

    public Ultima3Party(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new ArgumentException($"A party file has {Length} bytes.", nameof(file));
        header = file[..HeaderLength].ToArray();
        var members = new Ultima3Character[MaximumMembers];
        for (var i = 0; i < members.Length; i++)
            members[i] = new(file.Slice(HeaderLength + i * Ultima3Character.Length, Ultima3Character.Length));
        Members = members;
    }

    internal Span<byte> Header => header;
    public IReadOnlyList<Ultima3Character> Members { get; }
    public byte[] ToFile() => [.. header, .. Members.SelectMany(member => member.ToRecord())];
}

/// <summary>A surface, towne or castle file: the cells, the talk block and 32 creature slots.</summary>
public sealed partial class Ultima3Map
{
    public const int Width = 64;
    public const int CellCount = Width * Width;
    public const int Length = 4648;
    internal const int CreatureOffset = 0x1180;
    internal const int CreatureCount = 32;
    private readonly byte[] data;

    public Ultima3Map(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new ArgumentException($"A map file has {Length} bytes.", nameof(file));
        data = file.ToArray();
    }

    /// <summary>The raw cell: the tile number times four, with animation or flag bits below.</summary>
    public byte this[int x, int y]
    {
        get => data[(y & 63) * Width + (x & 63)];
        set => data[(y & 63) * Width + (x & 63)] = value;
    }

    internal Span<byte> Raw => data;
    public byte[] ToFile() => [.. data];
}

/// <summary>A dungeon file: eight 16 by 16 levels followed by its messages.</summary>
public sealed class Ultima3Dungeon
{
    public const int Size = 16;
    public const int Levels = 8;
    public const int Length = 2192;
    private readonly byte[] data;

    public Ultima3Dungeon(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new ArgumentException($"A dungeon file has {Length} bytes.", nameof(file));
        data = file.ToArray();
    }

    public byte this[int level, int x, int y]
    {
        get => data[(level * Size + (y & 15)) * Size + (x & 15)];
        set => data[(level * Size + (y & 15)) * Size + (x & 15)] = value;
    }

    /// <summary>The mystic writing of a level.</summary>
    internal string Message(int level)
    {
        var messages = data.AsSpan(Levels * Size * Size);
        var text = messages[(messages[level * 2] | messages[level * 2 + 1] << 8)..];
        var end = text.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(end < 0 ? text : text[..end]);
    }

    internal Span<byte> Raw => data;
}
