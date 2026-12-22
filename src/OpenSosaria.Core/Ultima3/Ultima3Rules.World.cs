namespace OpenSosaria.Core;

/// <summary>The tables of the world, towne, shop and shrine commands.</summary>
public sealed partial class Ultima3Rules
{
    internal const int MagicWordLength = 10;
    private const int ShrineCount = 4;

    /// <summary>Where each place stands in Sosaria, as column and row in one word.</summary>
    internal int FindPlace(byte x, byte y)
    {
        var places = Table("place-locations");
        for (var i = 0; i < places.Length; i += 2)
            if (places[i] == x && places[i + 1] == y)
                return i / 2;
        return -1;
    }

    internal byte PlaceX(int place) => Table("place-locations")[place * 2];
    internal (byte X, byte Y) MoonGate(byte phase) => (Table("moon-gate-x")[phase], Table("moon-gate-y")[phase]);
    internal byte SpawnKinds => (byte)Table("spawn-tiles").Length;
    internal (byte Tile, byte Ground) Spawn(int kind) => (Table("spawn-tiles")[kind], Table("spawn-grounds")[kind]);
    internal byte DriftDirections => (byte)Table("drift-x").Length;
    internal (byte X, byte Y) Drift(int direction) => (Table("drift-x")[direction], Table("drift-y")[direction]);
    internal ReadOnlySpan<byte> MagicWord(int index) => Table("magic-words").Slice(index * MagicWordLength, MagicWordLength);
    internal byte PanelCard(int panel) => Table("panel-cards")[panel];
    internal byte ShrineLimit(byte race, int shrine) =>
        Table("shrine-limits")[LetterIndex("race-letters", race) * ShrineCount + shrine];
    internal byte WeaponLimit(byte profession) => Table("weapon-limits")[LetterIndex("profession-letters", profession)];
    internal byte ArmourLimit(byte profession) => Table("armour-limits")[LetterIndex("profession-letters", profession)];
    /// <summary>The packed decimal price of a weapon (1 is the dagger).</summary>
    internal ushort WeaponPrice(int weapon) => Word("weapon-prices", weapon - 1);
    /// <summary>The packed decimal price of an armour (1 is cloth).</summary>
    internal ushort ArmourPrice(int armour) => Word("armour-prices", armour - 1);

    private ushort Word(string name, int index)
    {
        var table = Table(name);
        return (ushort)(table[index * 2] | table[index * 2 + 1] << 8);
    }

    /// <summary>The original's scan ends on the last entry when no letter matches.</summary>
    private int LetterIndex(string name, byte letter)
    {
        var letters = Table(name);
        var index = letters.IndexOf(letter);
        return index < 0 ? letters.Length - 1 : index;
    }
}
