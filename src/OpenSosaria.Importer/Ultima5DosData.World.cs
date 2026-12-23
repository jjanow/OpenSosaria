namespace OpenSosaria.Importer;

/// <summary>Tables and texts of Britannia, the Underworld, places and their people, and the commands of travel.</summary>
internal static partial class Ultima5DosData
{
    private static readonly (string Name, int Address, int Length)[] WorldTables =
    [
        ("place-maps", 0x1E19, 34),
        ("place-columns", 0x1E8A, 40),
        ("place-rows", 0x1EB2, 40),
        ("shrine-columns", 0x1F6E, 8),
        ("shrine-rows", 0x1F76, 8),
        ("dungeon-parts", 0x3866, 8),
        ("shrine-parts", 0x386E, 8),
        ("britannia-parts", 0x3876, 256),
        ("shard-columns", 0x3A06, 3),
        ("shard-rows", 0x3A0A, 3),
        ("shard-kinds", 0x3A0E, 3),
        ("land-creatures", 0x2BC0, 12),
        ("lower-land-creatures", 0x2BCC, 8),
        ("sea-creatures", 0x2BD4, 6),
        ("lower-sea-creatures", 0x2BDA, 2),
        ("land-chances", 0x2BDC, 12),
        ("lower-land-chances", 0x2BE8, 8),
        ("sea-chances", 0x2BF0, 6),
        ("lower-sea-chances", 0x2BF6, 2),
        ("pirate-delays", 0x2BF8, 32),
        ("shadowlord-ring", 0x2C18, 61),
        ("shadowlord-rows", 0x13A5, 9),
        ("harpsichord-pitches", 0x2746, 20),
        ("secret-tune", 0x275A, 13),
        ("marked-people", 0x28C2, 132),
        ("peoples-barriers", 0x367E, 32),
        ("recipes", 0x1CC0, 48),
        ("dungeon-entrances", 0x4512, 8),
    ];

    private static readonly (string Name, int Address)[] WorldTexts =
    [
        // Britannia and the Underworld.
        ("ride", 0x2946), ("fly", 0x294C), ("row", 0x2951), ("head", 0x2956), ("hull-weak", 0x2976), ("rowing", 0x2982), ("breaking-up", 0x298B),
        ("collision", 0x2999), ("docked", 0x29A5), ("blocked", 0x29AE), ("ouch", 0x29B8), ("slow", 0x29BF), ("very-slow", 0x29CF), ("attack", 0x29FE),
        ("on-foot", 0x2A06), ("attack-nothing", 0x2A10), ("earthquake", 0x2B1D), ("asleep", 0x2B2A), ("exit", 0x2B3E), ("exit-no", 0x2B4C), ("version", 0x2B4F),
        ("sound", 0x2B54), ("sound-off", 0x2B5B), ("sound-on", 0x2B60), ("burning", 0x3A11), ("poisoned", 0x3A1B), ("codex-guard", 0x2B6B),
        ("codex-no-quest", 0x2B7E), ("codex-denied", 0x2BA1), ("codex-pass", 0x2B6E), ("rough-seas", 0x2BB3), ("falls", 0x39B5), ("falls-below", 0x39C3),
        // Entrances.
        ("enter", 0x2A6F), ("enter-shrine", 0x2A76), ("enter-hut", 0x2A85), ("enter-codex", 0x2A89), ("enter-keep", 0x2AA3), ("enter-village", 0x2AA8),
        ("enter-towne", 0x2AB0), ("enter-castle", 0x2AB6), ("enter-cave", 0x2ABD), ("enter-mine", 0x2AC2), ("enter-dungeon", 0x2AC7), ("enter-ruins", 0x2ACF),
        ("enter-lighthouse", 0x2AD5), ("enter-blackthorn", 0x2AE0), ("enter-british", 0x2AFA), ("enter-on-foot", 0x2A24), ("enter-guarded", 0x2A2F),
        ("enter-name", 0x2A47), ("enter-no-dungeon", 0x2A5F), ("enter-no-town", 0x39A8),
        // Creatures.
        ("ship-sunk", 0x6ADA), ("abandon-ship", 0x6AE6), ("drowning", 0x6AF6), ("whirlpool", 0x6B04), ("attacked", 0x6B12), ("broadside", 0x6B1E),
        ("trolls-toll", 0x6B2C), ("trolls-pay", 0x6B4A), ("trolls", 0x6B64), ("trolls-sneak", 0x6B8C), ("trolls-line", 0x6B9C), ("trolls-evaded", 0x6BA0),
        // Places and their people.
        ("stairs-up", 0x265A), ("stairs-down", 0x265F), ("leave", 0x2690), ("leave-yes", 0x26AB), ("leave-underworld", 0x26B9), ("leave-britannia", 0x26C6),
        ("leave-no", 0x26D2), ("attack-broken", 0x26F2), ("missed", 0x270F), ("attack-murdered", 0x2718), ("klimb-on-foot", 0x272A), ("hiccup", 0x273C),
        ("trapdoor", 0x2768), ("poisoned-place", 0x2775), ("burning-place", 0x2780), ("begone", 0x278A), ("air", 0x27B8), ("air-surrounds", 0x27C4),
        ("air-0", 0x279D), ("air-1", 0x27A7), ("air-2", 0x27AE), ("arrest", 0x27E2), ("arrest-question", 0x27FE), ("arrest-yes", 0x281B),
        ("arrest-awake", 0x2845), ("arrest-no", 0x285E),
        // Commands.
        ("bed-hours", 0x4209), ("bed-sleep", 0x421E), ("bed-thrown-out", 0x422A), ("board-on-foot", 0x423E), ("board-not-here", 0x4252), ("board-nay", 0x425E),
        ("board-horse", 0x4266), ("board-carpet", 0x426D), ("board-skiff", 0x4275), ("board-ship", 0x427C), ("board-damaged", 0x4282),
        ("board-no-skiffs", 0x42A0), ("fire-broadside", 0x42CD), ("fire-boom", 0x42F2), ("fire-door", 0x42FA), ("ignite-none", 0x430B), ("order-swap", 0x4318),
        ("order-nobody", 0x4320), ("order-line", 0x4329), ("order-must-lead", 0x432C), ("order-with", 0x4339), ("order-end", 0x4359), ("exit-what", 0x4368),
        ("exit-under-sail", 0x436F), ("exit-carpet", 0x437D), ("exit-no-land", 0x4386), ("exit-horse", 0x43A4), ("exit-skiff", 0x43CA), ("exit-ship", 0x43D2),
        ("exit-no-skiffs", 0x43D9), ("push-pushed", 0x4547), ("push-pulled", 0x4550), ("push-fixed", 0x4559), ("push-stuck", 0x4567),
        ("klimb-no-grapple", 0x9016), ("klimb-outdoors-on-foot", 0x9022), ("klimb-impassable", 0x902C), ("klimb-not-climbable", 0x903A), ("klimb-fell", 0x904A),
        // Yell.
        ("no-effect", 0x440B), ("yell-shadowlord", 0x4425), ("shrine-virtue", 0x4450), ("shrine-mantra", 0x4479), ("shrine-restored", 0x4482),
        ("yell-power", 0x44D7), ("yell-furl", 0x451A), ("yell-hoist", 0x4521), ("yell-what", 0x4529), ("yell-nothing", 0x4531), ("shadowlord-0", 0x43EF),
        ("shadowlord-1", 0x43F8), ("shadowlord-2", 0x4401), ("word-of-power-0", 0x449D), ("word-of-power-1", 0x44A4), ("word-of-power-2", 0x44AA),
        ("word-of-power-3", 0x44B1), ("word-of-power-4", 0x44B7), ("word-of-power-5", 0x44BE), ("word-of-power-6", 0x44C5), ("word-of-power-7", 0x44CD),
        // Mix.
        ("mix-title", 0x8F64), ("mix-chosen", 0x8F6E), ("mix-how-many", 0x8F72), ("mix-too-few", 0x8F7E), ("mix-no-reagents", 0x8F98), ("mix-spell", 0x8FAC),
        ("mix-none", 0x8FBE), ("mix-help", 0x8FC6), ("mix-mixing", 0x8FF0), ("mix-done", 0x8FFC), ("mix-nothing", 0x9004), ("reagent-0", 0x06AC),
        ("reagent-1", 0x06B7), ("reagent-2", 0x06BF), ("reagent-3", 0x06C6), ("reagent-4", 0x06CF), ("reagent-5", 0x06DA), ("reagent-6", 0x06E5),
        ("reagent-7", 0x06F0),
        // The places by number.
        ("place-0", 0x0A3D), ("place-1", 0x0A46), ("place-2", 0x0A4E),
        ("place-3", 0x0A55), ("place-4", 0x0A59), ("place-5", 0x0A5F), ("place-6", 0x0A67), ("place-7", 0x0A72), ("place-8", 0x0A7F), ("place-9", 0x0A88),
        ("place-10", 0x0A92), ("place-11", 0x0A9C), ("place-12", 0x0AA6), ("place-18", 0x0AB1), ("place-19", 0x0ABF), ("place-20", 0x0ACE),
        ("place-21", 0x0ADC), ("place-22", 0x0AE1), ("place-23", 0x0AE6), ("place-24", 0x0AF6), ("place-25", 0x0AFD), ("place-26", 0x0B09),
        ("place-27", 0x0B12), ("place-28", 0x0B1C), ("place-29", 0x0B26), ("place-30", 0x0B32), ("place-31", 0x0B3F), ("place-32", 0x0B4E),
        ("place-33", 0x0B55), ("place-34", 0x0B5D), ("place-35", 0x0B65), ("place-36", 0x0B6B), ("place-37", 0x0B74), ("place-38", 0x0B7A),
        ("place-39", 0x0B83),
    ];
}
