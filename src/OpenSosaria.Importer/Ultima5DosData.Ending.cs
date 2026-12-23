namespace OpenSosaria.Importer;

/// <summary>The shrines, the Codex, saving and the ending.</summary>
internal static partial class Ultima5DosData
{
    private static readonly (string Name, int Address, int Length)[] EndingTables =
    [
        // The patterns' starts, for up to 15 urns: the list is only meant for eight, and the rest is what follows it.
        ("urn-patterns", 0x4B95, 16),
        ("urn-x", 0x4B9E, 36),
        ("urn-y", 0x4BC2, 36),
        ("shrine-strength", 0x4B7E, 8),
        ("shrine-dexterity", 0x4B86, 8),
        ("shrine-intelligence", 0x4B8E, 8),
        ("shrine-tones", 0x4BE6, 56),
        ("ending-lefts", 0x3DA6, 12),
        ("ending-rights", 0x3DB2, 24),
        ("ending-offsets", 0x3DCA, 12),
        ("ending-tops", 0x3DD6, 6),
        ("ending-bottoms", 0x3DDC, 6),
        ("ending-pen-x", 0x3DE2, 6),
        ("ending-pen-y", 0x3DE8, 6),
        ("ending-parts", 0x3DEE, 6),
        ("ending-files", 0x3DF4, 6),
        ("ending-x", 0x3DFA, 6),
        ("ending-y", 0x3E00, 6),
        ("ending-kinds", 0x3E06, 6),
        ("ending-columns", 0x3E5A, 6),
        ("ending-rows", 0x3E60, 6),
    ];

    private static readonly (string Name, int Address, int Count)[] EndingTextLists =
    [
        ("shrine-word-*", 0x4B3E, 8),
        ("number-*", 0x3E0C, 19),
        ("ten-*", 0x3E32, 8),
        ("ordinal-*", 0x3E42, 12),
    ];

    private static readonly (string Name, int Address)[] EndingTexts =
    [
        ("shrine-ask-mantra", 0x958E), ("shrine-task-end", 0x9598), ("shrine-no-gold", 0x959C), ("shrine-gold", 0x95A2),
        ("shrine-word-of-thanks", 0x95AA), ("shrine-thanks-end", 0x95B4), ("shrine-stronger", 0x95B8), ("shrine-quicker", 0x95C6),
        ("shrine-wiser", 0x95D4), ("codex-passage-end", 0x95E6), ("codex-read", 0x95EA), ("codex-see", 0x9624), ("codex-urn", 0x9636),
        ("codex-urns", 0x9648), ("save-ask", 0x9658), ("save-no", 0x9666), ("save-yes", 0x966A), ("save-done", 0x96AC),
        ("number-hyphen", 0x82C6), ("ordinal-end", 0x831E), ("ordinal-twenty", 0x8322), ("ordinal-twentieth", 0x8328),
        ("ordinal-twenty-and", 0x832E), ("certificate-known", 0x8332), ("certificate-day-the", 0x8348), ("certificate-day", 0x834E),
        ("certificate-month-the", 0x8358), ("certificate-month", 0x835E), ("certificate-year", 0x8366), ("certificate-hundred", 0x8374),
        ("certificate-year-end", 0x837E), ("certificate-avatar", 0x8382), ("certificate-deed-0", 0x8390), ("certificate-deed-1", 0x83A0),
        ("certificate-deed-2", 0x83B2), ("certificate-deed-3", 0x83CA), ("certificate-deed-4", 0x83DE), ("certificate-runes-1", 0x83EE),
        ("certificate-runes-2", 0x8404), ("certificate-report", 0x8414), ("certificate-years", 0x8438), ("certificate-years-plural", 0x843E),
        ("certificate-years-and", 0x8440), ("certificate-months", 0x8444), ("certificate-months-plural", 0x844C),
        ("certificate-months-and", 0x844E), ("certificate-days", 0x8452), ("certificate-days-plural", 0x8458), ("certificate-time-end", 0x845A),
        ("certificate-origin", 0x845C), ("ending-lives", 0x849A), ("ending-name-end", 0x84AE), ("ending-yes", 0x84B4), ("ending-no", 0x84BA),
        ("ending-he-says", 0x84CC), ("ending-i-see", 0x84DA),
    ];
}
