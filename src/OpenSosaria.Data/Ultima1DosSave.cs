using System.Buffers.Binary;
using System.Text;

namespace OpenSosaria.Data;

/// <summary>A player-owned Ultima I DOS retail roster record.</summary>
public sealed class Ultima1DosSave
{
    public const int RecordLength = 0x334;
    private const int NameFieldLength = 15;
    private static readonly Encoding NameEncoding = CodePagesEncodingProvider.Instance.GetEncoding(437)!;
    private readonly byte[] record;

    private Ultima1DosSave(byte[] record, int nameLength)
    {
        this.record = record;
        Name = NameEncoding.GetString(record, 0, nameLength);
    }

    public string Name { get; }
    public ushort RaceIndex => ReadWord(0x10);
    public ushort ClassIndex => ReadWord(0x12);
    public ushort SexIndex => ReadWord(0x14);
    public ushort HitPoints => ReadWord(0x16);
    public ushort Strength => ReadWord(0x18);
    public ushort Agility => ReadWord(0x1a);
    public ushort Stamina => ReadWord(0x1c);
    public ushort Charisma => ReadWord(0x1e);
    public ushort Wisdom => ReadWord(0x20);
    public ushort Intelligence => ReadWord(0x22);
    public ushort Coin => ReadWord(0x24);
    public ushort Experience => ReadWord(0x26);
    public ushort Food => ReadWord(0x28);
    public ushort Seed => ReadWord(0x32);
    public ushort SurfaceX => ReadWord(0x34);
    public ushort SurfaceY => ReadWord(0x36);

    /// <summary>Reads one complete slot file from the current stream position. Leaves the stream open.</summary>
    public static Ultima1DosSave Read(Stream source)
    {
        var record = new byte[RecordLength];
        if (source.ReadAtLeast(record, RecordLength, throwOnEndOfStream: false) != RecordLength || source.ReadByte() != -1)
            throw new InvalidDataException($"An Ultima I DOS roster file must contain exactly {RecordLength} bytes.");

        var nameLength = record.AsSpan(0, NameFieldLength).IndexOf((byte)0);
        if (nameLength <= 0)
            throw new InvalidDataException("An Ultima I DOS roster name must contain 1 to 14 bytes followed by a zero.");

        return new Ultima1DosSave(record, nameLength);
    }

    /// <summary>Writes the original record at the current stream position. Leaves the stream open.</summary>
    public void WriteTo(Stream destination) => destination.Write(record);

    private ushort ReadWord(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(offset));
}
