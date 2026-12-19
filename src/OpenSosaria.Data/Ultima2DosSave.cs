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
    private const int AreaOffset = 0x14;
    private const int AttributeOffset = 0x15;
    private const int HitPointsOffset = 0x1B;
    private const int FoodOffset = 0x1D;
    private const int ExperienceOffset = 0x20;
    private const int GoldOffset = 0x22;
    private const int XOffset = 0x24;
    private const int YOffset = 0x25;
    private const int LastKeyOffset = 0x27;
    private const int SpawnCounterOffset = 0x2A;
    private const int WeaponOffset = 0x2B;
    private const int ArmourOffset = 0x2C;
    private const int SpellOffset = 0x2D;
    private const int TorchesOffset = 0x2E;
    private const int KeysOffset = 0x2F;
    private const int ToolsOffset = 0x30;
    private const int ParkedRocketOffset = 0x33;
    private const int RingQuestFlagOffset = 0x36;
    private const int PlanetOffset = 0x37;
    private const int TimeDoorOffset = 0x38;
    private const int WeaponBankOffset = 0x40;
    private const int ArmourBankOffset = 0x60;
    private const int SpellBankOffset = 0x80;
    private const int ItemBankOffset = 0xA0;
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
    public byte Area => bytes[AreaOffset];
    public int Strength => Attribute(Ultima2Attribute.Strength);
    public int Agility => Attribute(Ultima2Attribute.Agility);
    public int Stamina => Attribute(Ultima2Attribute.Stamina);
    public int Charisma => Attribute(Ultima2Attribute.Charisma);
    public int Wisdom => Attribute(Ultima2Attribute.Wisdom);
    public int Intelligence => Attribute(Ultima2Attribute.Intelligence);
    public int HitPoints => Bcd(HitPointsOffset, 2);
    internal ushort PackedHealth => (ushort)(bytes[HitPointsOffset] << 8 | bytes[HitPointsOffset + 1]);
    public int FoodHundredths => Bcd(FoodOffset, 3);
    public int Experience => Bcd(ExperienceOffset, 2);
    public int Level => Bcd(ExperienceOffset);
    public int Gold => Bcd(GoldOffset, 2);
    public byte X => bytes[XOffset];
    public byte Y => bytes[YOffset];
    public byte LastKey => bytes[LastKeyOffset];
    public byte SpawnCounter => bytes[SpawnCounterOffset];
    public byte Weapon => bytes[WeaponOffset];
    public byte Armour => bytes[ArmourOffset];
    public byte Spell => bytes[SpellOffset];
    public int Torches => Bcd(TorchesOffset);
    public int Keys => Bcd(KeysOffset);
    public int Tools => Bcd(ToolsOffset);
    public byte ParkedRocketFlag => bytes[ParkedRocketOffset];
    public byte ParkedRocketX => bytes[ParkedRocketOffset + 1];
    public byte ParkedRocketY => bytes[ParkedRocketOffset + 2];
    public byte RingQuestFlag => bytes[RingQuestFlagOffset];
    public byte Planet => bytes[PlanetOffset];
    public byte TimeDoorLocation => bytes[TimeDoorOffset];
    internal int TimeDoorIndex => TimeDoorLocation / 2;
    public byte TimeDoorTicks => bytes[TimeDoorOffset + 1];
    public byte TimeDoorGround => bytes[TimeDoorOffset + 2];

    public int WeaponAmount(int id) => Amount(id, 1, 9, WeaponBankOffset);
    public int ArmourAmount(int id) => Amount(id, 1, 6, ArmourBankOffset);
    public int SpellAmount(int id) => Amount(id, 1, 9, SpellBankOffset);
    public int ItemAmount(int id) => Amount(id, 0, 15, ItemBankOffset);

    internal Ultima2TradeState TradeState()
    {
        var state = new Ultima2TradeState(Gold, Profession, bytes[AttributeOffset + (int)Ultima2Attribute.Charisma],
            bytes[AttributeOffset + (int)Ultima2Attribute.Intelligence]);
        LoadStock(state.Weapons, WeaponAmount);
        LoadStock(state.Armour, ArmourAmount);
        LoadStock(state.Spells, SpellAmount);
        return state;

        static void LoadStock(int[] stock, Func<int, int> amount)
        {
            for (var index = 0; index < stock.Length; index++)
                stock[index] = amount(index + 1);
        }
    }

    internal Ultima2CombatState CombatState() => new(bytes[AttributeOffset + (int)Ultima2Attribute.Strength],
        bytes[AttributeOffset + (int)Ultima2Attribute.Agility], Weapon, Experience, Torches, Tools);

    internal byte PackedAttribute(Ultima2Attribute attribute) => bytes[AttributeOffset + (int)attribute];

    internal Ultima2DosSave WithSurface(Ultima2Surface state)
    {
        var result = new Ultima2DosSave(bytes);
        var record = result.bytes.AsSpan();
        record[WorldOffset] = (byte)state.World;
        record[AreaOffset] = (byte)state.Area;
        record[XOffset] = (byte)state.X;
        record[YOffset] = (byte)state.Y;
        record[LastKeyOffset] = state.LastCommand switch
        {
            Ultima2SurfaceCommand.North => 0x0E,
            Ultima2SurfaceCommand.South => 0x19,
            Ultima2SurfaceCommand.East => 0x05,
            Ultima2SurfaceCommand.West => 0x17,
            Ultima2SurfaceCommand.Pass => 0x20,
            Ultima2SurfaceCommand.PassLetter => 0x50,
            Ultima2SurfaceCommand.Enter => 0x45,
            Ultima2SurfaceCommand.Transact => 0x54,
            Ultima2SurfaceCommand.Unlock => 0x55,
            Ultima2SurfaceCommand.Board => 0x42,
            Ultima2SurfaceCommand.Xit => 0x58,
            Ultima2SurfaceCommand.Attack => 0x41,
            Ultima2SurfaceCommand.Ready => 0x52,
            Ultima2SurfaceCommand.Wear => 0x57,
            Ultima2SurfaceCommand.Get => 0x47,
            Ultima2SurfaceCommand.Offer => 0x4F,
            Ultima2SurfaceCommand.Steal => 0x53,
            Ultima2SurfaceCommand.Fire => 0x46,
            Ultima2SurfaceCommand.LaunchLand => 0x4C,
            Ultima2SurfaceCommand.Hyperspace => 0x48,
            Ultima2SurfaceCommand.Climb => 0x4B,
            Ultima2SurfaceCommand.Descend => 0x44,
            Ultima2SurfaceCommand.Ignite => 0x49,
            Ultima2SurfaceCommand.Magic => 0x4D,
            Ultima2SurfaceCommand.Cast => 0x43,
            Ultima2SurfaceCommand.Jump => 0x4A,
            Ultima2SurfaceCommand.Negate => 0x4E,
            Ultima2SurfaceCommand.Quit => 0x51,
            Ultima2SurfaceCommand.View => 0x56,
            Ultima2SurfaceCommand.Yell => 0x59,
            Ultima2SurfaceCommand.Ztatus => 0x5A,
            _ => LastKey
        };
        record[SpawnCounterOffset] = state.SpawnCounter;
        record[RingQuestFlagOffset] = state.RingQuestFlag;
        record[PlanetOffset] = (byte)state.Planet;
        record[ParkedRocketOffset] = state.ParkedRocket ? (byte)1 : (byte)0;
        record[ParkedRocketOffset + 1] = (byte)state.RocketX;
        record[ParkedRocketOffset + 2] = (byte)state.RocketY;
        record[WeaponOffset] = (byte)state.Weapon;
        record[ArmourOffset] = (byte)state.Armour;
        record[SpellOffset] = (byte)state.Spell;
        for (var index = 0; index < state.PackedAttributes.Count; index++)
            record[AttributeOffset + index] = state.PackedAttributes[index];
        if (state.Torches != Torches)
            WriteBcd(record.Slice(TorchesOffset, 1), state.Torches);
        if (state.Keys != Keys)
            WriteBcd(record.Slice(KeysOffset, 1), state.Keys);
        if (state.Tools != Tools)
            WriteBcd(record.Slice(ToolsOffset, 1), state.Tools);
        if (Planet == Ultima2Surface.Earth || state.Planet == Ultima2Surface.Earth ||
            state.DoorIndex != TimeDoorIndex || state.DoorClock != TimeDoorTicks || state.DoorGround != TimeDoorGround)
        {
            record[TimeDoorOffset] = (byte)(state.DoorIndex * 2);
            record[TimeDoorOffset + 1] = state.DoorClock;
            record[TimeDoorOffset + 2] = state.DoorGround;
        }
        if (state.IsDead)
            record[HitPointsOffset..XOffset].Clear();
        else
        {
            record[HitPointsOffset] = (byte)(state.PackedHealth >> 8);
            record[HitPointsOffset + 1] = (byte)state.PackedHealth;
            if (state.Food != FoodHundredths)
                WriteBcd(record.Slice(FoodOffset, 3), state.Food);
            if (state.Trade.Gold != Gold)
                WriteBcd(record.Slice(GoldOffset, 2), state.Trade.Gold);
            if (state.Experience != Experience)
                WriteBcd(record.Slice(ExperienceOffset, 2), state.Experience);
        }
        WriteStock(record[(WeaponBankOffset + 1)..], state.Trade.Weapons);
        WriteStock(record[(ArmourBankOffset + 1)..], state.Trade.Armour);
        WriteStock(record[(SpellBankOffset + 1)..], state.Trade.Spells);
        for (var item = 0; item < state.Items.Count; item++)
        {
            if (state.Items[item] != ItemAmount(item))
                WriteBcd(record.Slice(ItemBankOffset + item, 1), state.Items[item]);
        }
        return result;
    }

    private static void WriteStock(Span<byte> record, int[] stock)
    {
        for (var index = 0; index < stock.Length; index++)
        {
            var previous = record[index];
            if ((previous >> 4) * 10 + (previous & 15) != stock[index])
                WriteBcd(record.Slice(index, 1), stock[index]);
        }
    }

    private static void WriteBcd(Span<byte> output, int value)
    {
        for (var index = output.Length - 1; index >= 0; index--)
        {
            output[index] = (byte)(((value / 10 % 10) << 4) | (value % 10));
            value /= 100;
        }
    }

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
