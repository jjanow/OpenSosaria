namespace OpenSosaria.Importer;

/// <summary>The rule tables of the world, towne, shop and shrine commands. Words are little-endian.</summary>
internal static partial class Ultima3DosTables
{
    internal static readonly (string Name, int Address, int Length)[] World =
    [
        // One word a place, column then row, in the order of the place-file strings.
        ("place-locations", 0x16E1, 38),
        ("moon-gate-x", 0x194D, 8), ("moon-gate-y", 0x1955, 8),
        ("spawn-tiles", 0x1965, 13), ("spawn-grounds", 0x1972, 13),
        ("drift-x", 0x7337, 8), ("drift-y", 0x733F, 8),
        // Six words of ten letters: the one to yell, then the five for Other command.
        ("magic-words", 0x64FA, 60), ("panel-cards", 0x6B14, 4),
        ("race-letters", 0x58CD, 5), ("shrine-limits", 0x58D2, 20),
        ("profession-letters", 0x7A05, 11), ("weapon-limits", 0x79EF, 11), ("armour-limits", 0x79FA, 11),
        // Packed decimal words, from the dagger and from cloth.
        ("weapon-prices", 0x9E1F, 28), ("armour-prices", 0x9ED3, 12)
    ];
}
