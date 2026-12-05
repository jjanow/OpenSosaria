using System.Buffers.Binary;

namespace OpenSosaria.Core;

/// <summary>A surface object entry from an Ultima I DOS roster record.</summary>
public readonly record struct Ultima1DosSurfaceObject(
    ushort Frame, ushort GroundFrame, ushort X, ushort Y, ushort HitPoints);

/// <summary>A player-owned Ultima I DOS retail roster record.</summary>
public sealed class Ultima1DosSave
{
    public const int RecordLength = 0x334;
    private const int NameFieldLength = Ultima1CharacterCreation.MaximumNameBytes + 1;
    private const int SoundOffset = 0x38;
    private const int StrengthOffset = 0x18;
    private const int CastleQuestOffset = 0x3a;
    private const int GemQuantityOffset = 0x4c;
    private const int WeaponQuantityOffset = 0x60;
    private const int SpellQuantityOffset = 0x80;
    private const int TransportQuantityOffset = 0x96;
    internal const int WeaponCount = 16;
    internal const int ArmourCount = 6;
    internal const int SpellCount = 11;
    internal const int TransportCount = 8;
    internal const int GemCount = 4;
    private const int LastSignpostOffset = 0xa8;
    private const int SpaceFuelOffset = 0xb0;
    private const int SpaceShieldsOffset = 0xb2;
    private const int SurfaceObjectTableOffset = 0xb4;
    private readonly byte[] record;

    private Ultima1DosSave(byte[] record, int nameLength)
    {
        this.record = record;
        Name = Ultima1CharacterCreation.NameEncoding.GetString(record, 0, nameLength);
    }

    public string Name { get; }
    public ushort RaceIndex => ReadWord(0x10);
    public ushort ClassIndex => ReadWord(0x12);
    public ushort SexIndex => ReadWord(0x14);
    public ushort HitPoints => ReadWord(0x16);
    public ushort Strength => ReadWord(StrengthOffset);
    public ushort Agility => ReadWord(0x1a);
    public ushort Stamina => ReadWord(0x1c);
    public ushort Charisma => ReadWord(0x1e);
    public ushort Wisdom => ReadWord(0x20);
    public ushort Intelligence => ReadWord(0x22);
    public ushort Coin => ReadWord(0x24);
    public ushort Experience => ReadWord(0x26);
    public ushort Food => ReadWord(0x28);
    public ushort WeaponIndex => ReadWord(0x2a);
    public ushort SpellIndex => ReadWord(0x2c);
    public ushort ArmourIndex => ReadWord(0x2e);
    public ushort TransportIndex => ReadWord(0x30);
    public ushort Seed => ReadWord(0x32);
    public ushort SurfaceX => ReadWord(0x34);
    public ushort SurfaceY => ReadWord(0x36);
    public bool SoundEnabled => ReadWord(SoundOffset) != 0;
    public ushort EnemyVesselsDestroyed => ReadWord(0xa6);
    public uint SurfaceTurns => BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(0xac));
    public ushort ShuttleFuel => ReadWord(SpaceFuelOffset);
    public ushort ShuttleShields => ReadWord(SpaceShieldsOffset);

    /// <summary>Reads the saved quantity of a weapon by its DOS inventory index.</summary>
    public ushort GetWeaponQuantity(int index) => ReadQuantity(index, WeaponCount, WeaponQuantityOffset);

    public ushort GetArmourQuantity(int index) => ReadQuantity(index, ArmourCount, 0x54);
    public ushort GetSpellQuantity(int index) => ReadQuantity(index, SpellCount, SpellQuantityOffset);
    public ushort GetTransportQuantity(int index) => ReadQuantity(index, TransportCount, TransportQuantityOffset);
    public ushort GetGemQuantity(int index) => ReadQuantity(index, GemCount, GemQuantityOffset);

    internal short CastleQuest(int castleNumber) => (short)ReadWord(CastleQuestOffset + castleNumber * sizeof(ushort));

    internal Ultima1DosSave WithCastleQuest(int castleNumber, short status) =>
        WithWord(CastleQuestOffset + castleNumber * sizeof(ushort), unchecked((ushort)status));

    internal Ultima1DosSave WithStrength(ushort strength) => WithWord(StrengthOffset, strength);

    internal Ultima1DosSave WithAttributeGain(Ultima1Attribute attribute, int amount)
    {
        const int cap = 99;
        var offset = StrengthOffset + (int)attribute * sizeof(ushort);
        var updated = unchecked((short)(ReadWord(offset) + amount));
        return WithWord(offset, unchecked((ushort)Math.Min((int)updated, cap)));
    }

    internal Ultima1DosSave WithGemQuantity(int index, ushort quantity) =>
        WithWord(GemQuantityOffset + index * sizeof(ushort), quantity);

    private ushort ReadQuantity(int index, int count, int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        return ReadWord(offset + index * sizeof(ushort));
    }

    internal bool HasTimeMachineGems =>
        GetGemQuantity(0) != 0 && GetGemQuantity(1) != 0 && GetGemQuantity(2) != 0 && GetGemQuantity(3) != 0;

    internal Ultima1DosSave WithEquipment(Ultima1EquipmentKind kind, int index)
    {
        var offset = kind switch
        {
            Ultima1EquipmentKind.Weapon => 0x2a,
            Ultima1EquipmentKind.Armour => 0x2e,
            Ultima1EquipmentKind.Spell => 0x2c,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        if (ReadWord(offset) == index)
            return this;

        return WithWord(offset, checked((ushort)index));
    }

    internal Ultima1DosSave WithHitPoints(ushort hitPoints) => WithWord(0x16, hitPoints);

    internal Ultima1DosSave WithWisdom(ushort wisdom) => WithWord(0x20, wisdom);

    internal Ultima1DosSave WithIntelligence(ushort intelligence) => WithWord(0x22, intelligence);

    internal Ultima1DosSave WithSoundEnabled(bool enabled) => WithWord(SoundOffset, (ushort)(enabled ? 1 : 0));

    internal Ultima1DosSave WithArmourQuantity(int index, ushort quantity) => WithWord(0x54 + index * 2, quantity);

    internal Ultima1DosSave WithSpellQuantity(int index, ushort quantity) =>
        WithWord(SpellQuantityOffset + index * sizeof(ushort), quantity);

    internal Ultima1DosSave WithWeaponQuantity(int index, ushort quantity) =>
        WithWord(WeaponQuantityOffset + index * sizeof(ushort), quantity);

    internal Ultima1DosSave WithTransportQuantity(int index, ushort quantity) =>
        WithWord(TransportQuantityOffset + index * sizeof(ushort), quantity);

    internal Ultima1DosSave WithShuttleSupplies() => WithShuttleSupplies(1000, 1000);

    internal Ultima1DosSave WithShuttleSupplies(ushort fuel, ushort shields) =>
        WithWord(SpaceFuelOffset, fuel).WithWord(SpaceShieldsOffset, shields);

    internal Ultima1DosSave WithOverlayDefeat() => WithHitPoints(0).WithWord(0x28, 0);

    internal Ultima1DosSave WithMondainStatus() => WithHitPoints((ushort)Math.Clamp((int)(short)HitPoints, 0, 9999))
        .WithWord(0x28, (ushort)Math.Clamp((int)(short)Food, 0, 9999))
        .WithCoin(unchecked((ushort)Math.Min((short)Coin, (short)9999)))
        .WithWord(0x26, unchecked((ushort)Math.Min((short)Experience, (short)9999)));

    internal Ultima1DosSave WithMindBlast()
    {
        var updated = (byte[])record.Clone();
        for (var offset = StrengthOffset; offset <= 0x22; offset += sizeof(ushort))
        {
            var value = (short)ReadWord(offset);
            var loss = value > 16 ? value / 8 : value >= 2 ? 2 : 0;
            BinaryPrimitives.WriteInt16LittleEndian(updated.AsSpan(offset), (short)(value - loss));
        }
        return new(updated, Name.Length);
    }

    internal Ultima1DosSave WithSpaceKill()
    {
        var experience = unchecked((short)(Experience + 100));
        return WithWord(0xa6, unchecked((ushort)(EnemyVesselsDestroyed + 1)))
            .WithWord(0x26, unchecked((ushort)Math.Min(experience, (short)9999)));
    }

    internal Ultima1DosSave WithCoin(ushort coin) => WithWord(0x24, coin);

    internal Ultima1DosSave WithOutdoorDeathPenalties(ushort transportIndex)
    {
        var updated = (byte[])record.Clone();
        updated.AsSpan(0x2a, 3 * sizeof(ushort)).Clear();
        updated.AsSpan(WeaponQuantityOffset + sizeof(ushort), (WeaponCount - 1) * sizeof(ushort)).Clear();
        if (transportIndex != 0)
        {
            var offset = TransportQuantityOffset + transportIndex * sizeof(ushort);
            BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(offset), unchecked((ushort)(ReadWord(offset) - 1)));
        }
        return new Ultima1DosSave(updated, Name.Length);
    }

    private Ultima1DosSave WithWord(int offset, ushort value)
    {
        var updated = (byte[])record.Clone();
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(offset), value);
        return new Ultima1DosSave(updated, Name.Length);
    }

    /// <summary>Reads the active surface objects in slot order, starting with the player marker.</summary>
    public IReadOnlyList<Ultima1DosSurfaceObject> ReadSurfaceObjects()
    {
        var table = LoadSurfaceObjects();
        var objects = new Ultima1DosSurfaceObject[table.Count];
        for (var index = 0; index < objects.Length; index++)
            objects[index] = table[index];

        return Array.AsReadOnly(objects);
    }

    internal Ultima1SurfaceObjects LoadSurfaceObjects() =>
        new(record.AsSpan(SurfaceObjectTableOffset), ReadWord(0xaa) + 1);

    internal (Ultima1DosSave Save, bool QuestCompleted, Ultima1SignpostEffect Effect, int RewardIndex, int Amount)
        VisitSignpost(int signpost, int attribute)
    {
        var castleNumber = 8 - signpost;
        var questCompleted = (signpost & 1) != 0 && CastleQuest(castleNumber) == -1;
        var repeat = ReadWord(LastSignpostOffset) == signpost;
        var effect = signpost == 6 ? Ultima1SignpostEffect.Silent : Ultima1SignpostEffect.NoEffect;
        if (repeat && !questCompleted)
            return (this, false, effect, 0, 0);

        var updated = (byte[])record.Clone();
        var rewardIndex = 0;
        var amount = 0;
        if (questCompleted)
            WriteWord(CastleQuestOffset + castleNumber * sizeof(ushort), 1);
        if (!repeat)
        {
            WriteWord(LastSignpostOffset, signpost);
            if (signpost == 2)
            {
                for (var weapon = 1; weapon < WeaponCount; weapon++)
                {
                    if (GetWeaponQuantity(weapon) != 0)
                        continue;

                    WriteWord(WeaponQuantityOffset + weapon * 2, 1);
                    (effect, rewardIndex, amount) = (Ultima1SignpostEffect.Weapon, weapon, 1);
                    break;
                }
            }
            else if (signpost != 6)
            {
                var offset = 0x16 + 2 * attribute;
                var current = (short)ReadWord(offset);
                if (current != 99)
                {
                    var gain = unchecked((short)(current + 8)) / 10;
                    if (unchecked((short)(current + gain)) > 99)
                        gain = 99 - current;
                    WriteWord(offset, current + gain);
                    (effect, rewardIndex, amount) = (Ultima1SignpostEffect.Attribute, attribute, gain);
                }
            }
        }
        return (new Ultima1DosSave(updated, Name.Length), questCompleted, effect, rewardIndex, amount);

        void WriteWord(int offset, int value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(offset), unchecked((ushort)value));
    }

    internal Ultima1DosSave WithSurfaceProgress((int X, int Y) position, uint turns, ushort food,
        ushort coin, ushort experience, ushort transportIndex, Ultima1SurfaceObjects objects)
    {
        var updated = (byte[])record.Clone();
        var x = checked((ushort)position.X);
        var y = checked((ushort)position.Y);
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(0x24), coin);
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(0x26), experience);
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(0x28), food);
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(0x30), transportIndex);
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(0x34), x);
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(0x36), y);
        BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(0xaa), (ushort)(objects.Count - 1));
        BinaryPrimitives.WriteUInt32LittleEndian(updated.AsSpan(0xac), turns);
        objects.WriteTo(updated.AsSpan(SurfaceObjectTableOffset));
        return new Ultima1DosSave(updated, Name.Length);
    }

    internal static Ultima1DosSave Create(Ultima1CharacterCreation character, DateTimeOffset localTime)
    {
        var record = new byte[RecordLength];
        character.NameBytes.CopyTo(record);
        WriteWord(0x10, character.RaceIndex);
        WriteWord(0x12, character.ClassIndex);
        WriteWord(0x14, character.SexIndex);
        WriteWord(0x16, 150);
        for (var i = 0; i < character.Attributes.Count; i++)
            WriteWord(0x18 + i * sizeof(ushort), character.Attributes[i]);
        WriteWord(0x24, 100);
        WriteWord(0x28, 200);
        WriteWord(0x32, InitialSeed(character, localTime));

        const int startX = 49;
        const int startY = 40;
        WriteWord(0x34, startX);
        WriteWord(0x36, startY);
        WriteWord(0xb8, startX);
        WriteWord(0xba, startY);

        // Initial world and inventory fields in the two DOS record blocks.
        foreach (var offset in new[] { 0x2a, 0x2e, SoundOffset, 0x56, 0xb6 })
            WriteWord(offset, 1);
        foreach (var offset in new[] { 0x54, 0x60, 0x80, 0x96, 0xa8 })
            WriteWord(offset, ushort.MaxValue);
        WriteWord(0x62, 2);
        WriteWord(0xb4, 10);

        return new Ultima1DosSave(record, character.NameBytes.Length);

        void WriteWord(int offset, int value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(offset), (ushort)value);
    }

    private static int InitialSeed(Ultima1CharacterCreation character, DateTimeOffset time) =>
        ClockSeed(time) + character.Attributes[(int)Ultima1Attribute.Wisdom] + character.ClassIndex;

    internal static int ClockSeed(DateTimeOffset time)
    {
        var hoursAndMinutes = ((time.Hour * 2) << 8) | (time.Minute * 4);
        var secondsAndHundredths = (((time.Second * 8) & 0xff) << 8) | (time.Millisecond / 10);
        return ((hoursAndMinutes + secondsAndHundredths) ^ 0x91eb) & 0xfff;
    }

    internal static string? ReadRosterName(Stream source)
    {
        Span<byte> name = stackalloc byte[NameFieldLength];
        if (source.ReadAtLeast(name, NameFieldLength, throwOnEndOfStream: false) != NameFieldLength)
            return null;
        var length = name.IndexOf((byte)0);
        return length > 0 ? Ultima1CharacterCreation.NameEncoding.GetString(name[..length]) : null;
    }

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
