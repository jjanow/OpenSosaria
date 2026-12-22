namespace OpenSosaria.Importer;

/// <summary>Names the strings and tables of TITLE.EXE that the module keeps. "name-0" and on are the entries of a list.</summary>
internal static class Ultima4DosTitleText
{
    /// <summary>Where the data segment starts in the expanded TITLE.EXE.</summary>
    internal const int DataStart = 0x3FD0;

    internal static readonly (string Name, int Address)[] Texts =
    [
        ("intro", 0x00EF), ("options", 0x0114), ("return-to-view", 0x011D), ("journey-onward", 0x0130), ("new-game", 0x013F),
        ("conversion", 0x0151), ("copyright", 0x0173), ("ask-name", 0x3169), ("in-this-world", 0x318A), ("ask-sex", 0x31A2),
        .. List("question", 0x0424, 0x0509, 0x05EC, 0x06C1, 0x07AB, 0x0891, 0x0975, 0x0A40, 0x0AF6, 0x0BE0, 0x0CC0, 0x0DA5, 0x0E89,
            0x0F6E, 0x104C, 0x10E6, 0x11C9, 0x1261, 0x1346, 0x1425, 0x150B, 0x15D4, 0x16AA, 0x1791, 0x187B, 0x195E, 0x1A39, 0x1B05),
        .. List("story", 0x1BBF, 0x1C60, 0x1D4B, 0x1DEE, 0x1ED2, 0x1F6E, 0x2038, 0x20F0, 0x21D1, 0x2292, 0x233B, 0x2422, 0x24EA,
            0x250F, 0x2539, 0x261C, 0x26DC, 0x2767, 0x2804, 0x289A, 0x2952, 0x2A32, 0x2B13, 0x2BDB),
        ("first-cards", 0x2C79), ("more-cards", 0x2C9F), ("last-cards", 0x2CC7), ("cards-of", 0x2CEC),
        .. List("virtue", 0x2D14, 0x2D1C, 0x2D27, 0x2D2D, 0x2D35, 0x2D3F, 0x2D45, 0x2D52),
        ("and", 0x308E), ("consider", 0x3094), ("final-choice", 0x2D5C), ("vertigo", 0x2E0F)
    ];

    internal static readonly (string Name, int Address, int Length)[] Tables =
    [
        ("view-pictures", 0x00C8, 16), ("bead-rows", 0x3012, 14), ("strength", 0x30B2, 8), ("dexterity", 0x30BA, 8),
        ("intelligence", 0x30C2, 8), ("question-base", 0x30CA, 7), ("start-x", 0x30DC, 8), ("start-y", 0x30E4, 8),
        ("dissolve-masks", 0x32D0, 128), ("left-frames", 0x3380, 128), ("right-frames", 0x33F8, 64), ("frame-rows", 0x3438, 18),
        ("left-columns", 0x344A, 18), ("right-columns", 0x345C, 18), ("signature", 0x346E, 0x215), ("view-ground", 0x3683, 95),
        ("view-script", 0x36E2, 0x224)
    ];

    private static IEnumerable<(string, int)> List(string name, params int[] addresses) =>
        addresses.Select((address, index) => ($"{name}-{index}", address));
}
