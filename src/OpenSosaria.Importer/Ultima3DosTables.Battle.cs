namespace OpenSosaria.Importer;

/// <summary>The rule tables of combat and the ending.</summary>
internal static partial class Ultima3DosTables
{
    internal static readonly (string Name, int Address, int Length)[] Battle =
    [
        // One byte for each creature, by the low four bits of its tile.
        ("foe-strength", 0x8605, 16), ("foe-experience", 0x8615, 16),
        ("figure-professions", 0x8625, 10), ("figure-tiles", 0x862F, 10),
        ("ending-patterns", 0x967D, 42)
    ];
}
