namespace OpenSosaria.Core;

/// <summary>The 48 spells, six to a circle, as the program numbers them. The names say what a spell does; its syllables are in the player's files.</summary>
internal enum Ultima5Spell
{
    Light, MagicMissile, Awaken, Cure, Heal, Vanish,
    Open, RepelUndead, ChangeWind, Locate, SummonAnimal, CreateFood,
    GreatLight, Fireball, FireField, PoisonField, SleepField, Blink,
    DispelField, Protection, EnergyField, Up, Down, Reveal,
    Swarm, MagicLock, MagicUnlock, GreatHeal, Sleep, Quickness,
    Tremor, Confusion, NegateMagic, XRay, Charm, Polymorph,
    Invisibility, Kill, Clone, View, PoisonWind, Fear,
    Resurrect, SummonDaemon, DeathWind, FlameWind, GateTravel, NegateTime
}

/// <summary>Where a spell works (1c90).</summary>
[Flags]
internal enum Ultima5SpellPlaces : byte { None = 0, Fight = 1, Dungeon = 2, Place = 4, Outdoors = 8 }

/// <summary>Tables of spells and of the things that are used.</summary>
public sealed partial class Ultima5Rules
{
    internal Ultima5SpellPlaces SpellPlaces(int spell) => (Ultima5SpellPlaces)Table("spell-places")[spell];
    /// <summary>The two sweeps that sound with a spell of a circle: how the tone widens, where it starts and where it falls back from (4b2c, 4b08, 4b1a, 4af6).</summary>
    internal (short Step, int Start, int Fall, int Added) SpellSound(int circle) => ((short)Word("spell-sound-steps", circle), Word("spell-sound-starts", circle),
        Word("spell-sound-falls", circle), Word("spell-sound-added", circle));
    /// <summary>How many tenths of points forward each ray of a cloud goes for one to the side (1cf0).</summary>
    internal int CloudSlope(int ray) => Word("cloud-slopes", ray);
    internal const int CloudRays = 21;
    /// <summary>Where one stands before the flame that destroys each shard (4882 to 488e).</summary>
    internal (byte X, byte Y, byte Location, byte Floor) Flame(int shard) => (Table("flame-columns")[shard], Table("flame-rows")[shard], Table("flame-places")[shard],
        Table("flame-floors")[shard]);
    /// <summary>The person that each Shadowlord is in Stonegate, as a bit of those who are gone (4892).</summary>
    internal byte ShadowlordBit(int shadowlord) => Table("shadowlord-bits")[shadowlord];
}
