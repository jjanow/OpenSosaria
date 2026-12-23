using System.Buffers.Binary;

namespace OpenSosaria.Core;

/// <summary>The eight virtues in the order of the program's tables.</summary>
public enum Ultima4Virtue { Honesty, Compassion, Valor, Justice, Sacrifice, Honor, Spirituality, Humility }

/// <summary>The eight professions, by the number in a character's record.</summary>
public enum Ultima4Profession { Mage, Bard, Fighter, Druid, Tinker, Paladin, Ranger, Shepherd }

/// <summary>One 39-byte character record. All numbers are little-endian words.</summary>
public sealed class Ultima4Character
{
    public const int Length = 39, NameLength = 16;
    public const byte Good = (byte)'G', Poisoned = (byte)'P', Asleep = (byte)'S', Dead = (byte)'D';
    private readonly Memory<byte> record;

    internal Ultima4Character(Memory<byte> record) => this.record = record;

    public ushort HitPoints { get => Word(0); set => Word(0, value); }
    public ushort MaximumHitPoints { get => Word(2); set => Word(2, value); }
    public ushort Experience { get => Word(4); set => Word(4, value); }
    public ushort Strength { get => Word(6); set => Word(6, value); }
    public ushort Dexterity { get => Word(8); set => Word(8, value); }
    public ushort Intelligence { get => Word(10); set => Word(10, value); }
    public ushort MagicPoints { get => Word(12); set => Word(12, value); }
    /// <summary>Two bytes that no program of the game reads or changes. PARTY.NEW has numbers in two of the eight records.</summary>
    public ushort Unknown { get => Word(14); set => Word(14, value); }
    public ushort Weapon { get => Word(16); set => Word(16, value); }
    public ushort Armour { get => Word(18); set => Word(18, value); }

    public string Name
    {
        get
        {
            var bytes = record.Span.Slice(20, NameLength);
            var end = bytes.IndexOf((byte)0);
            return System.Text.Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
        }
        set
        {
            if (value.Length >= NameLength)
                throw new ArgumentException($"A name has at most {NameLength - 1} letters.", nameof(value));
            var bytes = record.Span.Slice(20, NameLength);
            bytes.Clear();
            System.Text.Encoding.Latin1.GetBytes(value, bytes);
        }
    }

    /// <summary>The font character for the sex.</summary>
    public byte Sex { get => record.Span[36]; set => record.Span[36] = value; }
    public Ultima4Profession Profession
    {
        get => (Ultima4Profession)record.Span[37];
        set => record.Span[37] = (byte)value;
    }
    public byte Status { get => record.Span[38]; set => record.Span[38] = value; }

    /// <summary>Good, poisoned or asleep (routine 0e4e).</summary>
    public bool IsAlive => Status is Good or Poisoned or Asleep;
    internal Span<byte> Record => record.Span;

    private ushort Word(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(record.Span[offset..]);
    private void Word(int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(record.Span[offset..], value);
}

/// <summary>PARTY.SAV: the 502 bytes the program keeps at 9144.</summary>
public sealed class Ultima4Party
{
    public const int Length = 502, MaximumMembers = 8, Virtues = 8;
    public const uint MaximumFood = 999900;
    private readonly byte[] bytes;

    public Ultima4Party(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new InvalidDataException($"PARTY.SAV must contain {Length} bytes; found {file.Length}.");
        bytes = file.ToArray();
        Members = [.. Enumerable.Range(0, MaximumMembers).Select(index =>
            new Ultima4Character(bytes.AsMemory(8 + index * Ultima4Character.Length, Ultima4Character.Length)))];
        Karma = new(bytes, 326, Virtues);
        Armours = new(bytes, 350, 8);
        Weapons = new(bytes, 366, 16);
        Reagents = new(bytes, 398, 8);
        Mixtures = new(bytes, 414, 26);
    }

    /// <summary>Counts looks at the keyboard, and so passing time (9144).</summary>
    public uint Polls { get => Long(0); set => Long(0, value); }
    /// <summary>Turns taken (9148).</summary>
    public uint Moves { get => Long(4); set => Long(4, value); }
    /// <summary>All eight records. Only the first <see cref="Size"/> are in the party.</summary>
    public IReadOnlyList<Ultima4Character> Members { get; }
    /// <summary>Food in hundredths (9284).</summary>
    public uint Food { get => Long(320); set => Long(320, value); }
    public ushort Gold { get => Word(324); set => Word(324, value); }
    /// <summary>One word a virtue (928a). Zero means that the eighth is won.</summary>
    public Ultima4Words Karma { get; }
    public ushort Torches { get => Word(342); set => Word(342, value); }
    public ushort Gems { get => Word(344); set => Word(344, value); }
    public ushort Keys { get => Word(346); set => Word(346, value); }
    public ushort Sextants { get => Word(348); set => Word(348, value); }
    public Ultima4Words Armours { get; }
    public Ultima4Words Weapons { get; }
    public Ultima4Words Reagents { get; }
    public Ultima4Words Mixtures { get; }
    /// <summary>A bit for each special item (9316).</summary>
    public ushort Items { get => Word(466); set => Word(466, value); }
    public byte X { get => bytes[468]; set => bytes[468] = value; }
    public byte Y { get => bytes[469]; set => bytes[469] = value; }
    /// <summary>A bit for each stone, by virtue (931a).</summary>
    public byte Stones { get => bytes[470]; set => bytes[470] = value; }
    /// <summary>A bit for each rune, by virtue (931b).</summary>
    public byte Runes { get => bytes[471]; set => bytes[471] = value; }
    public ushort Size { get => Word(472); set => Word(472, value); }
    /// <summary>The tile the party moves as (931e): 0x1f on foot.</summary>
    public ushort Transport { get => Word(474); set => Word(474, value); }
    /// <summary>In the air for the balloon, turns left for a torch (9320).</summary>
    public ushort Lit { get => Word(476); set => Word(476, value); }
    public ushort Trammel { get => Word(478); set => Word(478, value); }
    public ushort Felucca { get => Word(480); set => Word(480, value); }
    public ushort Hull { get => Word(482); set => Word(482, value); }
    /// <summary>Whether Lord British has given his introduction (9328).</summary>
    public ushort MetLordBritish { get => Word(484); set => Word(484, value); }
    public ushort LastCamp { get => Word(486); set => Word(486, value); }
    public ushort LastReagent { get => Word(488); set => Word(488, value); }
    public ushort LastMeditation { get => Word(490); set => Word(490, value); }
    public ushort LastVirtue { get => Word(492); set => Word(492, value); }
    /// <summary>The place in Britannia while inside a town, the place in the dungeon while in one (9332).</summary>
    public byte OtherX { get => bytes[494]; set => bytes[494] = value; }
    public byte OtherY { get => bytes[495]; set => bytes[495] = value; }
    /// <summary>0 west, 1 north, 2 east, 3 south (9334).</summary>
    public ushort Facing { get => Word(496); set => Word(496, value); }
    public ushort Level { get => Word(498); set => Word(498, value); }
    /// <summary>0 for Britannia, 1 to 16 for castles and townes, 17 to 24 for dungeons, then shrines (9338).</summary>
    public ushort Location { get => Word(500); set => Word(500, value); }

    public byte[] ToFile() => [.. bytes];

    private ushort Word(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset));
    private void Word(int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), value);
    private uint Long(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
    private void Long(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
}

/// <summary>A run of little-endian words inside a record.</summary>
public readonly struct Ultima4Words
{
    private readonly byte[] bytes;
    private readonly int offset;

    internal Ultima4Words(byte[] bytes, int offset, int count) => (this.bytes, this.offset, Count) = (bytes, offset, count);

    public int Count { get; }

    public ushort this[int index]
    {
        get => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(Place(index)));
        set => BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(Place(index)), value);
    }

    private int Place(int index) => index >= 0 && index < Count ? offset + index * 2 :
        throw new ArgumentOutOfRangeException(nameof(index));
}
