namespace OpenSosaria.Core;

/// <summary>What the party owns, by its place in the saved game, and what talk and shops remember.</summary>
public sealed partial class Ultima5State
{
    public const int MostOfAThing = 99, MostGoldOrFood = 9999, ArmsKinds = 48, SpellKinds = 48, ReagentKinds = 8, ScrollKinds = 8, ItemKinds = 38;

    /// <summary>Skull keys (57b1) and the day on which they were last found under their tree (57b2).</summary>
    public ref byte SkullKeys => ref At(0x57B1);
    public ref byte SkullKeyDay => ref At(0x57B2);
    public ref byte Crown => ref At(0x57B4);
    public ref byte Spyglasses => ref At(0x57BA);
    public ref byte Sextants => ref At(0x57BC);
    public ref byte PocketWatches => ref At(0x57BD);
    public ref byte BlackBadge => ref At(0x57BE);
    public ref byte SandalwoodBox => ref At(0x57BF);
    /// <summary>Weapons, armour and jewels that nobody wears (57c0), scrolls (5820) and potions (5828).</summary>
    public ref byte Arms(int kind) => ref At(0x57C0 + kind);
    public ref byte Scrolls(int kind) => ref At(0x5820 + kind);
    public ref byte Potions(int kind) => ref At(0x5828 + kind);
    /// <summary>The day on which each of the three herbs was last picked (5858).</summary>
    public ref byte HerbDay(int place) => ref At(0x5858 + place);

    /// <summary>
    /// How many of each item the party has, for the list of items (b9ee): scrolls, potions, then what there is one of. It is filled before
    /// a list is shown.
    /// </summary>
    internal byte[] ItemCounts { get; } = new byte[ItemKinds];
    /// <summary>A list of numbers of things, from its place in memory.</summary>
    internal Span<byte> Counts(Ultima5ThingList list) => list switch
    {
        Ultima5ThingList.Items => ItemCounts,
        Ultima5ThingList.Spells => Save.AsSpan(0x57F0 - SaveStart, SpellKinds),
        Ultima5ThingList.Reagents => Save.AsSpan(0x5850 - SaveStart, ReagentKinds),
        _ => Save.AsSpan(0x57C0 - SaveStart, ArmsKinds)
    };

    /// <summary>A sum of gold or food, up to the most that the party can have (routine 3f14).</summary>
    internal static short More(short value, int amount) => (short)Math.Min((int)(short)(value + amount), MostGoldOrFood);
    /// <summary>What is left of gold or food, at least nothing (routine 3f54).</summary>
    internal static short Less(short value, int amount) => (short)((short)amount < value ? value - (short)amount : 0);
}

/// <summary>The lists of things that the party owns.</summary>
internal enum Ultima5ThingList { Arms, Items, Spells, Reagents }
