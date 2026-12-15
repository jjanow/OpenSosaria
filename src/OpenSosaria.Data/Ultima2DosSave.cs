using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>An original Sierra IBM DOS PLAYER record, including any bytes beyond the game transfer.</summary>
public sealed class Ultima2DosSave
{
    internal const int PayloadLength = 256;
    internal const int TrailerLength = 128;
    private const int SexOffset = 0x10;
    private const int ProfessionOffset = 0x11;
    private const int RaceOffset = 0x12;
    private const int WorldOffset = 0x13;
    private const int AttributeOffset = 0x15;
    private const int HitPointsOffset = 0x1B;
    private const int FoodOffset = 0x1D;
    private const int GoldOffset = 0x22;
    private const int XOffset = 0x24;
    private const int YOffset = 0x25;
    private const int StartingEarthEra = 2;
    private const int StartingCoordinate = 20;
    private const int StartingHundreds = 4;
    private readonly byte[] bytes;

    public Ultima2DosSave(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is not (PayloadLength or PayloadLength + TrailerLength))
            throw new InvalidDataException("Ultima II DOS PLAYER must contain 256 or 384 bytes.");
        this.bytes = bytes.ToArray();
    }

    public static Ultima2DosSave Read(Stream input)
    {
        var payload = new byte[PayloadLength + TrailerLength];
        var length = input.ReadAtLeast(payload, payload.Length, false);
        if (length == payload.Length && input.ReadByte() != -1)
            throw new InvalidDataException("Ultima II DOS PLAYER must contain 256 or 384 bytes.");
        return new(payload.AsSpan(0, length));
    }

    public void Write(Stream output) => output.Write(bytes);

    internal ReadOnlySpan<byte> Payload => bytes.AsSpan(0, PayloadLength);

    internal Ultima2DosSave WithNewCharacter(Ultima2CharacterCreation character)
    {
        var result = new Ultima2DosSave(bytes);
        var record = result.bytes.AsSpan();
        var name = record[..SexOffset];
        name.Clear();
        character.NameBytes.CopyTo(name);
        record[SexOffset] = (byte)character.Sex;
        record[ProfessionOffset] = (byte)character.ProfessionIndex;
        record[RaceOffset] = (byte)character.RaceIndex;
        for (var index = 0; index < character.Attributes.Count; index++)
        {
            var score = character.Attributes[index];
            record[AttributeOffset + index] = (byte)((score / 10 << 4) | (score % 10));
        }
        record[WorldOffset] = StartingEarthEra;
        record[XOffset] = record[YOffset] = StartingCoordinate;
        record[HitPointsOffset] = record[FoodOffset] = record[GoldOffset] = StartingHundreds;
        return result;
    }

    public bool IsEmpty => bytes[0] == 0;
    public string Name
    {
        get
        {
            var name = bytes.AsSpan(0, SexOffset);
            var end = name.IndexOf((byte)0);
            return Ultima2CharacterCreation.NameEncoding.GetString(end < 0 ? name : name[..end]);
        }
    }
    public byte Sex => bytes[SexOffset];
    public byte Profession => bytes[ProfessionOffset];
    public byte Race => bytes[RaceOffset];
    public byte World => bytes[WorldOffset];
    public byte Area => bytes[0x14];
    public int Strength => Attribute(Ultima2Attribute.Strength);
    public int Agility => Attribute(Ultima2Attribute.Agility);
    public int Stamina => Attribute(Ultima2Attribute.Stamina);
    public int Charisma => Attribute(Ultima2Attribute.Charisma);
    public int Wisdom => Attribute(Ultima2Attribute.Wisdom);
    public int Intelligence => Attribute(Ultima2Attribute.Intelligence);
    public int HitPoints => Bcd(HitPointsOffset, 2);
    public int FoodHundredths => Bcd(FoodOffset, 3);
    public int Experience => Bcd(0x20, 2);
    public int Level => Bcd(0x20);
    public int Gold => Bcd(GoldOffset, 2);
    public byte X => bytes[XOffset];
    public byte Y => bytes[YOffset];
    public byte LastKey => bytes[0x27];
    public byte SpawnCounter => bytes[0x2A];
    public byte Weapon => bytes[0x2B];
    public byte Armour => bytes[0x2C];
    public byte Spell => bytes[0x2D];
    public int Torches => Bcd(0x2E);
    public int Keys => Bcd(0x2F);
    public int Tools => Bcd(0x30);
    public byte ParkedRocketFlag => bytes[0x33];
    public byte ParkedRocketX => bytes[0x34];
    public byte ParkedRocketY => bytes[0x35];
    public byte RingQuestFlag => bytes[0x36];
    public byte Planet => bytes[0x37];
    public byte TimeDoorLocation => bytes[0x38];
    public byte TimeDoorTicks => bytes[0x39];
    public byte TimeDoorGround => bytes[0x3A];

    public int WeaponAmount(int id) => Amount(id, 1, 9, 0x40);
    public int ArmourAmount(int id) => Amount(id, 1, 6, 0x60);
    public int SpellAmount(int id) => Amount(id, 1, 9, 0x80);
    public int ItemAmount(int id) => Amount(id, 0, 15, 0xA0);

    private int Attribute(Ultima2Attribute attribute) => Bcd(AttributeOffset + (int)attribute);

    private int Amount(int id, int first, int last, int bank) =>
        id >= first && id <= last ? Bcd(bank + id) : throw new ArgumentOutOfRangeException(nameof(id));

    private int Bcd(int offset, int length = 1)
    {
        var result = 0;
        foreach (var value in bytes.AsSpan(offset, length))
            result = result * 100 + (value >> 4) * 10 + (value & 0x0F);
        return result;
    }
}
