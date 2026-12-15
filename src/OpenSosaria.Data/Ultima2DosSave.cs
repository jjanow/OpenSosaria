using System.Text;

namespace OpenSosaria.Data;

/// <summary>An original Sierra IBM DOS PLAYER record, including any bytes beyond the game transfer.</summary>
public sealed class Ultima2DosSave
{
    internal const int PayloadLength = 256;
    internal const int TrailerLength = 128;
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

    public bool IsEmpty => bytes[0] == 0;
    public string Name
    {
        get
        {
            var name = bytes.AsSpan(0, SexOffset);
            var end = name.IndexOf((byte)0);
            return Encoding.ASCII.GetString(end < 0 ? name : name[..end]);
        }
    }
    public byte Sex => bytes[SexOffset];
    public byte Profession => bytes[0x11];
    public byte Race => bytes[0x12];
    public byte World => bytes[0x13];
    public byte Area => bytes[0x14];
    public int Strength => Bcd(0x15);
    public int Agility => Bcd(0x16);
    public int Stamina => Bcd(0x17);
    public int Charisma => Bcd(0x18);
    public int Wisdom => Bcd(0x19);
    public int Intelligence => Bcd(0x1A);
    public int HitPoints => Bcd(0x1B, 2);
    public int FoodHundredths => Bcd(0x1D, 3);
    public int Experience => Bcd(0x20, 2);
    public int Level => Bcd(0x20);
    public int Gold => Bcd(0x22, 2);
    public byte X => bytes[0x24];
    public byte Y => bytes[0x25];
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

    private const int SexOffset = 0x10;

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
