namespace OpenSosaria.Importer;

/// <summary>
/// Where the texts and tables of the 1.16 edition's data segment lie, by the names Core uses. The entries of each topic are
/// in Ultima5DosData.*.cs. tools/scripts/ultima5_data.py reads the same lists, so an entry stays on one line.
/// </summary>
internal static partial class Ultima5DosData
{
    internal static (string Name, int Address, int Length)[] Tables => [.. SharedTables, .. TitleTables, .. WorldTables, .. PeopleTables, .. FightTables, .. EndingTables, .. MagicTables, .. DungeonTables];
    internal static (string Name, int Address)[] Texts => [.. SharedTexts, .. TitleTexts, .. WorldTexts, .. PeopleTexts, .. FightTexts, .. EndingTexts, .. MagicTexts, .. DungeonTexts];

    internal static (string Name, int Address, int Count)[] TextLists => [.. PeopleTextLists, .. EndingTextLists, .. MagicTextLists, .. DungeonTextLists];

    /// <summary>Tables of the shared layer.</summary>
    private static readonly (string Name, int Address, int Length)[] SharedTables =
    [
        ("solid-tiles", 0x54D4, 32),
        ("movement-kinds", 0x54F4, 64),
        ("coast-sides", 0x5544, 4),
        ("shore-sides", 0x5534, 16),
        ("animation-steps", 0x1B18, 176),
        ("animation-kinds", 0x1BC8, 52),
        ("moon-phases", 0x1ED8, 58),
        ("distances", 0x6AA8, 36),
        ("opaque-tiles", 0x6A86, 19),
        ("light-tiles", 0x6A9A, 10),
        ("twilight-ranges", 0x6A80, 6),
        ("beam-cells", 0x1F7E, 512),
        ("tune-notes", 0x6A48, 53),
        ("tune-pitches", 0x6A34, 20),
        ("fly-over-tiles", 0x6A14, 32),
        ("trap-kinds", 0x559E, 8),
    ];

    private static readonly (string Name, int Address)[] SharedTexts =
    [
        ("gold", 0x54B6), ("food", 0x54BA), ("hull", 0x54BD), ("date", 0x54C3), ("starving", 0x54C8), ("select", 0x5554),
        ("wind-0", 0x555C), ("wind-1", 0x5562), ("wind-2", 0x5568), ("wind-3", 0x556E), ("wind-4", 0x5574), ("winds", 0x557A),
        ("trap-acid", 0x5581), ("trap-poison", 0x5588), ("trap-bomb", 0x5591), ("trap-gas", 0x5598),
        ("pass", 0xA2A0), ("north", 0xA2A6), ("south", 0xA2AE), ("west", 0xA2B6), ("east", 0xA2BC),
        ("set-active", 0xA396), ("active-none", 0xA3A8), ("active-invalid", 0xA3B0),
        ("player", 0xA3C4), ("player-disabled", 0xA3CE), ("player-none", 0xA3DA), ("sky-blank", 0xA3E2),
        // The commands (routine 3178).
        ("buffer", 0xA110), ("buffer-off", 0xA11A), ("buffer-on", 0xA11E), ("sheets-in-irons", 0xA122), ("space-pass", 0xA134), ("board", 0xA13A),
        ("cast", 0xA142), ("d-what", 0xA14C), ("enter-what", 0xA156), ("fire", 0xA164), ("get", 0xA16A), ("hole-up", 0xA170),
        ("only-in-bed", 0xA17A), ("ignite", 0xA188), ("jimmy", 0xA198), ("klimb", 0xA1A0), ("look", 0xA1A8), ("dots", 0xA1AE),
        ("mix", 0xA1B4), ("new-order", 0xA1C4), ("open", 0xA1CE), ("push-not-here", 0xA1D4), ("push", 0xA1E4), ("quit", 0xA1EA),
        ("ready", 0xA1F0), ("search-where", 0xA1FC), ("search", 0xA204), ("talk-outdoors", 0xA210), ("no-response", 0xA216), ("talk-no-response", 0xA22C),
        ("talk", 0xA246), ("use", 0xA24C), ("view", 0xA258), ("no-gems", 0xA266), ("w-what", 0xA276), ("x-it", 0xA280),
        ("yell", 0xA286), ("z-stats", 0xA28C), ("what", 0xA298),
    ];
}
