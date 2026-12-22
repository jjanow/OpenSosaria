namespace OpenSosaria.Importer;

/// <summary>The strings of combat, spells, dungeons and the ending.</summary>
internal static partial class Ultima3DosText
{
    internal static readonly (string Name, int Address)[] Battle =
    [
        ("combat-member-killed", 0x8796), ("combat-poisoned", 0x87A1), ("combat-player", 0x87AD), ("combat-pilfered", 0x87B2),
        ("combat-creature-missed", 0x87BE), ("combat-creature-hit", 0x87C8), ("combat-thieves", 0x87CF),
        ("combat-plural-es", 0x87D7), ("combat-plural", 0x87D8), ("combat-start", 0x87DC), ("combat-turn-start", 0x87F1),
        ("combat-turn-end", 0x87FD), ("combat-attack", 0x8803), ("combat-attack-missed", 0x8810), ("combat-hit", 0x8819),
        ("combat-killed", 0x8820), ("combat-ready", 0x882E), ("combat-cast", 0x883F), ("combat-negate", 0x884C),
        ("combat-unusable", 0x885A), ("combat-status", 0x886B), ("combat-victory", 0x8872), ("combat-pass", 0x8885),
        ("spell-no-mage", 0x599B), ("spell-type", 0x59A8), ("spell-cleric", 0x59B8), ("spell-wizard", 0x59C6),
        ("spell-too-weak", 0x59D4), ("spell-failed", 0x59E3), ("spell-heal", 0x59EC), ("spell-cure", 0x59F8),
        ("spell-resurrect", 0x5A04), ("spell-recall", 0x5A14), ("spell-direction", 0x5A43),
        ("dungeon-dark", 0x77DE), ("dungeon-not-here", 0x77F0), ("dungeon-descend", 0x7800), ("dungeon-climb", 0x7809),
        ("dungeon-advance", 0x7810), ("dungeon-retreat", 0x7819), ("dungeon-turn-right", 0x7822),
        ("dungeon-turn-left", 0x782E), ("dungeon-writing", 0x8639), ("dungeon-time-lord", 0x8649), ("dungeon-trap", 0x86B8),
        ("dungeon-evaded", 0x86C9), ("dungeon-fountain", 0x86D3), ("fountain-refused", 0x86F2), ("dungeon-cure", 0x86FA),
        ("dungeon-poison", 0x870C), ("dungeon-heal", 0x871D), ("dungeon-acid", 0x872D), ("dungeon-wind", 0x873F),
        ("dungeon-gremlins", 0x874E), ("dungeon-hot-rod", 0x8759), ("dungeon-marked", 0x8785),
        // The frame's line above the view, whose last digit is the level, and the line below it.
        ("dungeon-level", 0x5A4C), ("dungeon-heading", 0x5A52), ("dungeon-north", 0x5A58), ("dungeon-east", 0x5A66),
        ("dungeon-south", 0x5A5F), ("dungeon-west", 0x5A6D),
        ("ending-moves", 0xA24A), ("ending-won", 0xA252), ("ending-report", 0xA29B),
        ("ending-line-1", 0xA2AC), ("ending-line-2", 0xA2BE), ("ending-line-3", 0xA2D3), ("ending-line-4", 0xA2E8),
        ("ending-line-5", 0xA2FD), ("ending-line-6", 0xA312), ("ending-line-7", 0xA327), ("ending-line-8", 0xA33C),
        ("ending-line-9", 0xA351), ("ending-line-10", 0xA366)
    ];
}
