namespace OpenSosaria.Importer;

/// <summary>Tables and texts of spells, scrolls, potions and the things that are used (CAST and CAST2).</summary>
internal static partial class Ultima5DosData
{
    private static readonly (string Name, int Address, int Length)[] MagicTables =
    [
        ("spell-places", 0x1C90, 48),
        ("spell-sound-added", 0x4AF6, 18),
        ("spell-sound-starts", 0x4B08, 18),
        ("spell-sound-falls", 0x4B1A, 18),
        ("spell-sound-steps", 0x4B2C, 18),
        ("cloud-slopes", 0x1CF0, 42),
        ("flame-columns", 0x4882, 3),
        ("flame-rows", 0x4886, 3),
        ("flame-places", 0x488A, 3),
        ("flame-floors", 0x488E, 3),
        ("shadowlord-bits", 0x4892, 3),
    ];

    private static readonly (string Name, int Address, int Count)[] MagicTextLists =
    [
        ("syllable-*", 0x1BFC, 26),
        ("spell-letters-*", 0x1C30, 48),
    ];

    private static readonly (string Name, int Address)[] MagicTexts =
    [
        // Cast.
        ("cast-name", 0x4603), ("cast-none", 0x4611), ("cast-unknown", 0x4618), ("cast-absorbed", 0x4624), ("cast-not-here", 0x462F), ("cast-none-mixed", 0x463A),
        ("cast-too-weak", 0x4647), ("cast-success", 0x4656), ("cast-failed", 0x4660), ("cast-who", 0x94F4), ("cast-nobody", 0x94FE),
        ("cast-direction", 0x9504), ("cast-north", 0x9510), ("cast-east", 0x9518), ("cast-south", 0x951E), ("cast-west", 0x9526), ("cast-pass", 0x952C),
        // Spells.
        ("spell-poof", 0x459A), ("spell-disarmed", 0x45A1), ("spell-chest-opened", 0x45AC), ("spell-charm", 0x45BB), ("spell-charmed", 0x45C6), ("spell-change", 0x45D1),
        ("spell-clone", 0x45DC), ("spell-phase", 0x45E7), ("spell-absorbed", 0x45F2), ("spell-oops", 0x9532), ("spell-not-dead", 0x953C), ("position-between", 0x9548),
        ("spell-field-gone", 0x954C),
        // Scrolls.
        ("scroll", 0x466A), ("scroll-light", 0x4673), ("scroll-wind", 0x467B), ("scroll-protection", 0x4689), ("scroll-negate-magic", 0x4696), ("scroll-view", 0x46A5),
        ("scroll-view-not-here", 0x46AC), ("scroll-daemon", 0x46B7), ("scroll-daemon-not-here", 0x46C7), ("scroll-resurrection", 0x46D2),
        ("scroll-resurrection-not-here", 0x46E1), ("scroll-no-effect", 0x46EC), ("scroll-negate-time", 0x46F8),
        // Potions.
        ("potion", 0x4706), ("potion-healed", 0x470E), ("potion-cured", 0x4717), ("potion-poisoned", 0x4726), ("potion-slept", 0x4731), ("potion-poof", 0x4739),
        ("potion-invisible", 0x4740), ("potion-nothing", 0x474C),
        // Moonstones and shards.
        ("bury-moonstone", 0x4768), ("bury-done", 0x4773), ("bury-not-here", 0x477C),
        ("shard", 0x4794), ("shard-0", 0x47CC), ("shard-1", 0x47D9), ("shard-2", 0x47E3), ("shard-no-effect", 0x47F0), ("shard-cast", 0x47FE),
        ("shard-flame-0", 0x4822), ("shard-flame-1", 0x482A), ("shard-flame-2", 0x4831), ("shard-doom", 0x483B),
        ("shard-lord-0", 0x4858), ("shard-lord-1", 0x4861), ("shard-lord-2", 0x486A), ("shard-doom-end", 0x4874),
        // Use.
        ("use-removed", 0x4895), ("use-nothing", 0x489F), ("use-item", 0x48B1), ("use-title", 0x48B8), ("use-carpet", 0x48BF), ("use-carpet-boarded", 0x48C8),
        ("use-carpet-ship", 0x48D2), ("use-carpet-on-foot", 0x48E4), ("use-carpet-not-here", 0x48F3), ("use-key", 0x48FE), ("use-key-not-here", 0x4909),
        ("use-amulet", 0x4914), ("use-amulet-worn", 0x491D), ("use-crown", 0x4930), ("use-crown-worn", 0x4938), ("use-sceptre", 0x4950), ("use-sceptre-held", 0x495A),
        ("use-sceptre-field", 0x496F), ("use-sceptre-nothing", 0x4981), ("use-spyglass", 0x498D), ("use-spyglass-looks", 0x4998), ("use-spyglass-day", 0x49A4),
        ("use-spyglass-not-here", 0x49AF), ("use-plans", 0x49BA), ("use-plans-rigged", 0x49C2), ("use-plans-not-here", 0x49E1), ("use-sextant", 0x49FC),
        ("use-sextant-not-here", 0x4A06), ("use-sextant-day", 0x4A16), ("use-sextant-position", 0x4A26), ("use-watch", 0x4A30), ("use-watch-late", 0x4A4F),
        ("use-watch-early", 0x4A55), ("use-badge", 0x4A5B), ("use-badge-worn", 0x4A63), ("use-box", 0x4A70), ("use-failed", 0x4A7B), ("use-of-british", 0x4A84),
    ];
}
