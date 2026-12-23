namespace OpenSosaria.Importer;

/// <summary>The strings of the combat, magic, dungeons and the ending. "name-0" and on are the entries of a list.</summary>
internal static partial class Ultima4DosText
{
    internal static readonly (string Name, int Address)[] Battle =
    [
        // Fights
        ("battle", 0x25A4), ("battle-lost", 0x25E3), ("battle-won", 0x260F), ("battle-with", 0x1FE6),
        ("battle-bad-command", 0x1FED), ("battle-killed", 0x1FFA), ("battle-experience", 0x2003), ("battle-fleeing", 0x2009),
        ("battle-critical", 0x2013), ("battle-heavily", 0x201E), ("battle-lightly", 0x2027), ("battle-barely", 0x2030),
        ("battle-wounded", 0x2038), ("battle-missed", 0x2042), ("battle-range", 0x204B), ("battle-last-one", 0x2055),
        ("battle-attack-direction", 0x2060), ("battle-get-chest", 0x22A6), ("battle-one-exit", 0x239E), ("battle-north", 0x23B7),
        ("battle-south", 0x23BE), ("battle-east", 0x23C5), ("battle-west", 0x23CB), ("battle-member-killed", 0x29CA),
        ("battle-poisoned", 0x29D7), ("battle-poison-failed", 0x29E2), ("battle-electrified", 0x29EB),
        ("battle-fiery-hit", 0x29F9), ("battle-slept", 0x2A05), ("battle-sleep-failed", 0x2A0D), ("battle-lava-hit", 0x2A16),
        ("battle-magical-hit", 0x2A21), ("battle-hit", 0x2A2F), ("battle-flees", 0x2A35), ("inn-night-attack", 0x544B),
        // Files
        ("battlefield-0", 0x2478), ("battlefield-1", 0x2482), ("battlefield-2", 0x248D), ("battlefield-3", 0x2497),
        ("battlefield-4", 0x24A3), ("battlefield-5", 0x24AC), ("battlefield-6", 0x24B7), ("battlefield-7", 0x24C1),
        ("battlefield-8", 0x24CB), ("battlefield-9", 0x24D7), ("battlefield-10", 0x24E4), ("battlefield-11", 0x24EE),
        ("battlefield-12", 0x24FB), ("dungeon-battlefield-0", 0x252E), ("dungeon-battlefield-1", 0x2537),
        ("dungeon-battlefield-2", 0x2540), ("dungeon-battlefield-3", 0x2549), ("dungeon-battlefield-4", 0x2552),
        ("dungeon-battlefield-5", 0x255B), ("dungeon-battlefield-6", 0x2564), ("inn-battlefield", 0x259C),
        ("camp-battlefield", 0x26D9), ("dungeon-camp-battlefield", 0x26D0), ("dungeon-file-0", 0x079D),
        ("dungeon-file-1", 0x07A8), ("dungeon-file-2", 0x07B4), ("dungeon-file-3", 0x07C0), ("dungeon-file-4", 0x07CA),
        ("dungeon-file-5", 0x07D7), ("dungeon-file-6", 0x07E1), ("dungeon-file-7", 0x07EE),
        // Magic
        ("cast", 0x213A), ("cast-member", 0x2147), ("cast-spell", 0x2152), ("cast-end", 0x215C), ("cast-no-magic", 0x215F),
        ("spell-failed", 0x20A6), ("spell-outdoors-only", 0x20AF), ("spell-combat-only", 0x20BF), ("spell-dungeon-only", 0x20CD),
        ("spell-shot-direction", 0x20DC), ("awaken-member", 0x20E2), ("blink-direction", 0x20EA), ("cure-member", 0x20F0),
        ("dispel-direction", 0x20F8), ("energy-type", 0x20FE), ("energy-direction", 0x210C), ("gate-phase", 0x2112),
        ("heal-member", 0x211F), ("resurrect-member", 0x2127), ("wind-direction", 0x212F), ("mix", 0x270C), ("mix-spell", 0x271A),
        ("mix-reagent", 0x2728), ("mix-nothing", 0x2734), ("mix-reagents", 0x2745), ("mix-success", 0x2764),
        ("mix-fizzles", 0x276F), ("spell-0", 0x1CB9), ("spell-1", 0x1CC0), ("spell-2", 0x1CC6), ("spell-3", 0x1CCB),
        ("spell-4", 0x1CD3), ("spell-5", 0x1CDA), ("spell-6", 0x1CE3), ("spell-7", 0x1CE8), ("spell-8", 0x1CED),
        ("spell-9", 0x1CF5), ("spell-10", 0x1CFA), ("spell-11", 0x1CFF), ("spell-12", 0x1D05), ("spell-13", 0x1D10),
        ("spell-14", 0x1D17), ("spell-15", 0x1D1C), ("spell-16", 0x1D27), ("spell-17", 0x1D31), ("spell-18", 0x1D3B),
        ("spell-19", 0x1D41), ("spell-20", 0x1D48), ("spell-21", 0x1D4F), ("spell-22", 0x1D54), ("spell-23", 0x1D5A),
        ("spell-24", 0x1D5F), ("spell-25", 0x1D64),
        // Dungeons
        ("dungeon-direction", 0x167C), ("dungeon-bad-command", 0x2626), ("dungeon-asleep", 0x2633), ("dungeon-starving", 0x263A),
        ("dungeon-dark", 0x2648), ("bridge-trolls", 0x2998), ("dungeon-winds", 0x29A9), ("falling-rocks", 0x29B2),
        ("dungeon-pit", 0x29C3), ("altar-room", 0x25B9), ("altar-room-1", 0x25CD), ("altar-room-0", 0x25D3),
        ("altar-room-2", 0x25DA), ("leave-room", 0x25F4), ("into-dungeon", 0x2601), ("dungeon-search", 0x2F52),
        ("dungeon-search-nothing", 0x2F5D), ("altar-nothing", 0x2F26), ("altar-found", 0x2F3A), ("altar-stone", 0x2F49),
        ("orb-found", 0x2E06), ("orb-member", 0x2E23), ("orb-disabled", 0x2E33), ("orb-strength", 0x2E3F),
        ("orb-dexterity", 0x2E4D), ("orb-intelligence", 0x2E5C), ("fountain-found", 0x2EAE), ("fountain-member", 0x2EC4),
        ("fountain-disabled", 0x2ED3), ("fountain-heals", 0x2EDF), ("fountain-harms", 0x2EF1), ("fountain-cures", 0x2F01),
        ("fountain-poisons", 0x2F13), ("fountain-no-effect", 0x2DF0), ("stone-colour-0", 0x076D), ("stone-colour-1", 0x0772),
        ("stone-colour-2", 0x0779), ("stone-colour-3", 0x077D), ("stone-colour-4", 0x0783), ("stone-colour-5", 0x078A),
        ("stone-colour-6", 0x0791), ("stone-colour-7", 0x0797),
        // Camp
        ("camp", 0x26C0), ("camp-resting", 0x26E2), ("camp-no-effect", 0x26EE), ("camp-healed", 0x26FA),
        ("camp-ambushed", 0x26AC),
        // Abyss
        ("stones-holes", 0x0080), ("stones-used", 0x00AD), ("stones-key-part", 0x00BC), ("stones-no-place", 0x01BF),
        ("altar-virtue", 0x01D6), ("altar-virtue-end", 0x021D), ("altar-use-stone", 0x0221), ("altar-no-stone", 0x024A),
        ("altar-changes", 0x025C), ("altar-question-0", 0x0111), ("altar-question-1", 0x0117), ("altar-question-2", 0x011C),
        ("altar-question-3", 0x0124), ("altar-question-4", 0x0133), ("altar-question-5", 0x0144), ("altar-question-6", 0x0156),
        ("altar-question-7", 0x016E),
        // Codex
        ("codex-chamber", 0x116B), ("codex-chamber-picture", 0x11C5), ("codex-no-key", 0x11CE), ("codex-key", 0x11FB),
        ("codex-voice", 0x121E), ("codex-password", 0x1233), ("codex-password-question", 0x123D), ("codex-leadership", 0x125C),
        ("codex-not-ready", 0x1298), ("codex-passage", 0x12AE), ("codex-asks", 0x12C4), ("codex-incomplete", 0x12D8),
        ("codex-well-versed", 0x1303), ("codex-rumbles", 0x1338), ("codex-above-din", 0x1360), ("codex-last-question", 0x13F9),
        ("codex-infinity", 0x147B), ("codex-not-pure-1", 0x1484), ("codex-last-question-again", 0x14AE),
        ("codex-universe", 0x15E4), ("codex-not-pure", 0x10C6), ("codex-refused", 0x0C0B), ("codex-question-0", 0x09BE),
        ("codex-question-1", 0x09FB), ("codex-question-2", 0x0A38), ("codex-question-3", 0x0A66), ("codex-question-4", 0x0A97),
        ("codex-question-5", 0x0AC9), ("codex-question-6", 0x0ADE), ("codex-question-7", 0x0B09), ("codex-question-8", 0x0B52),
        ("codex-question-9", 0x0B7C), ("codex-question-10", 0x0BB6), ("codex-principle-0", 0x111A), ("codex-principle-1", 0x1120),
        ("codex-principle-2", 0x1125), ("codex-virtue-picture-0", 0x112D), ("codex-virtue-picture-1", 0x1135),
        ("codex-virtue-picture-2", 0x113E), ("codex-virtue-picture-3", 0x1144), ("codex-virtue-picture-4", 0x114C),
        ("codex-virtue-picture-5", 0x1155), ("codex-virtue-picture-6", 0x115B), ("codex-virtue-picture-7", 0x1162),
        ("codex-picture", 0x08C3), ("codex-revealed-0", 0x0C25), ("codex-revealed-1", 0x0C76), ("codex-revealed-2", 0x0CBD),
        ("codex-revealed-3", 0x0D15), ("codex-revealed-4", 0x0D69), ("codex-revealed-5", 0x0DB9), ("codex-darkness", 0x0E32),
        ("codex-stones-picture", 0x0EBB), ("codex-home-0", 0x0EC8), ("codex-home-1", 0x0F24), ("codex-home-2", 0x0FA7),
        ("codex-won", 0x102D), ("codex-turns", 0x1087)
    ];
}

/// <summary>The rule tables of the combat, magic, dungeons and the ending. Words are little-endian.</summary>
internal static partial class Ultima4DosTables
{
    internal static readonly (string Name, int Address, int Length)[] Battle =
    [
        // One byte a kind of creature. People come after the 36 creatures, where the program reads on into the next table.
        ("creature-hit-points", 0x23D2, 0x44), ("creature-companion", 0x2406, 0x24), ("creature-number", 0x242A, 0x44),
        ("weapon-damage", 0x2450, 16), ("weapon-ranged", 0x2468, 16), ("armour-defence", 0x2460, 8),
        ("ambusher", 0x26B8, 8),
        // What the program finds instead of cells near the world's edge.
        ("text-before-map", 0x6852, 0x310), ("messages-before-map", 0x8652, 0xD0),
        ("spell-cost", 0x208C, 26), ("spell-recipe", 0x277E, 26),
        ("dungeon-step-x", 0x080C, 4), ("dungeon-step-y", 0x0810, 4), ("dungeon-ground", 0x256E, 32), ("dungeon-view", 0x2D74, 0x78),
        ("altar-room-exit", 0x261A, 12), ("altar-room-place-x", 0x0843, 25), ("altar-room-place-y", 0x0863, 25),
        ("altar-room-stones", 0x010E, 3), ("orb-damage", 0x2E6E, 16), ("orb-strength", 0x2E7E, 16), ("orb-dexterity", 0x2E8E, 16),
        ("orb-intelligence", 0x2E9E, 16), ("codex-return-x", 0x0BF0, 14), ("codex-return-y", 0x0BFE, 14)
    ];
}
