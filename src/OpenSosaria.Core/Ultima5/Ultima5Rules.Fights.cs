namespace OpenSosaria.Core;

/// <summary>What a kind of foe can do and what is special about it (153c).</summary>
[Flags]
public enum Ultima5FoeTraits : ushort
{
    None = 0,
    /// <summary>Its body disappears, and it has no treasure.</summary>
    LeavesNothing = 0x0001,
    StealsFood = 0x0002,
    /// <summary>Three hits in four poison, for either flag.</summary>
    Venomous = 0x0004,
    Invulnerable = 0x0008,
    /// <summary>A wound that does not kill makes two of it.</summary>
    Divides = 0x0010,
    /// <summary>One of the dead: weapons do half the damage, and a spell repels it.</summary>
    Undead = 0x0020,
    /// <summary>Takes control of members.</summary>
    Possesses = 0x0040,
    /// <summary>Hits by strength and not by dexterity.</summary>
    Bludgeons = 0x0080,
    /// <summary>Set for rats, worms and Shadowlords. No routine asks for it [?].</summary>
    Unknown = 0x0100,
    Diseased = 0x0200,
    GatesDaemon = 0x0400,
    /// <summary>Disappears and reappears.</summary>
    Fades = 0x0800,
    /// <summary>Goes away instead of dying.</summary>
    Vanishes = 0x1000,
    Teleports = 0x2000,
    /// <summary>Set for those who shoot without magic. No routine asks for it.</summary>
    Shoots = 0x4000,
    /// <summary>Its shots are magic: no use where magic is negated, and an amulet of turning may lead them astray.</summary>
    ShootsMagic = 0x8000
}

/// <summary>A kind of foe (13bc, 153c, 159c, 15cc, 16d4). Its tile is 40 and four for each number.</summary>
/// <param name="Group">How many come at most. 1, 8 and 16 are exact numbers.</param>
/// <param name="Treasure">The chance and the worth of a chest that it leaves.</param>
/// <param name="Missile">What it shoots, as for <see cref="Ultima5Session.FireAt"/>.</param>
/// <param name="Companion">The kind that some of its group are of.</param>
public readonly record struct Ultima5Foe(byte Strength, byte Dexterity, byte Intelligence, byte Armour, byte Damage, byte HitPoints, byte Group,
    byte Treasure, Ultima5FoeTraits Traits, byte Range, byte Missile, byte Companion)
{
    public const int Count = 48, FirstTile = 0x40, TilesEach = 4;
    /// <summary>Kinds that rules name.</summary>
    internal const byte Pirate = 1, NoBody = 8, NoBodyEither = 9, Guard = 0x0C, Blackthorn = 0x0E, LordBritish = 0x0F, Mimic = 0x1A, Reaper = 0x1B,
        Spider = 0x16, Snake = 0x22, Gazer = 0x1C, Gargoyle = 0x1E, InsectSwarm = 0x1F, Daemon = 0x26, Corpser = 0x2D, Shadowlord = 0x2F;

    public bool Is(Ultima5FoeTraits traits) => (Traits & traits) != 0;
    internal static byte TileOf(int number) => (byte)(number * TilesEach + FirstTile);
}

/// <summary>What a member attacks with: a weapon, or a spell from <see cref="Ultima5Attack.MagicMissile"/> on.</summary>
/// <param name="Damage">The most it does. <see cref="Ultima5Attack.Kills"/> always kills. 0 is for things that are not weapons.</param>
/// <param name="Range">0 for the neighbouring cells only, without a flight.</param>
/// <param name="Missile">What flies. <see cref="Ultima5Attack.Blunt"/> is a weapon that hits by strength.</param>
public readonly record struct Ultima5Attack(byte Damage, byte Range, byte Missile)
{
    public const byte Kills = 99, Blunt = 8;
    /// <summary>Weapons that rules name.</summary>
    internal const byte Dagger = 0x10, Sling = 0x11, FlamingOil = 0x13, Spear = 0x15, ThrowingAxe = 0x16, MorningStar = 0x19, Bow = 0x1A, Arrows = 0x1B,
        Crossbow = 0x1C, Quarrels = 0x1D, Halberd = 0x22, SwordOfChaos = 0x23, MagicBow = 0x24, MagicAxe = 0x26, GlassSword = 0x27, JewelledSword = 0x28,
        AmuletOfTurning = 0x2D, BareHands = 0xFF;
    /// <summary>Spells' numbers go on after the things'.</summary>
    internal const byte MagicMissile = 0x30, Fireball = 0x31, Death = 0x32, PoisonField = 0x33, SleepField = 0x34, FireField = 0x35, EnergyField = 0x36;
}

/// <summary>Tables of fights.</summary>
public sealed partial class Ultima5Rules
{
    public Ultima5Foe Foe(int number)
    {
        var record = Table("foes").Slice(number * 8, 8);
        // Giant spiders spit venom, as the manual says, in the way of the snakes. In the program they only bite.
        var shooter = number == Ultima5Foe.Spider && !PlaysAsProgram ? Ultima5Foe.Snake : number;
        return new(record[0], record[1], record[2], record[3], record[4], record[5], record[6], record[7], (Ultima5FoeTraits)Word("foe-traits", number),
            Table("foe-ranges")[shooter], Table("foe-missiles")[shooter], Table("foe-companions")[number]);
    }

    /// <summary>The columns of 15fc, 1664 and 169c. Not for bare hands.</summary>
    public Ultima5Attack Attack(int number) => new(Table("attack-damage")[number], Table("attack-ranges")[number], Table("attack-missiles")[number]);

    /// <summary>Whether a weapon hits by strength. The morning star does by the manual, but not in the program, which keeps this where the missile is.</summary>
    internal bool IsBlunt(byte weapon) => Attack(weapon).Missile == Ultima5Attack.Blunt || weapon == Ultima5Attack.MorningStar && !PlaysAsProgram;

    /// <summary>What a worn thing takes off a hit at most (1634).</summary>
    internal byte Defence(byte thing) => Table("arms-defences")[thing];

    /// <summary>Who comes to a camp (1734).</summary>
    internal ReadOnlySpan<byte> NightFoes => Table("night-foes");
    /// <summary>The outlines of what turns in flight (2188) and of what does not (2198), and the spread of a cloud (21ba).</summary>
    internal sbyte MissileShape(int index) => (sbyte)Table("missile-shapes")[index];
    internal ReadOnlySpan<byte> CloudSpread => Table("cloud-spread");
    /// <summary>The apparition's pitches (3a26).</summary>
    internal ushort ApparitionPitch(int note) => Word("apparition-pitches", note);
    internal const int ApparitionNotes = 6;
}
