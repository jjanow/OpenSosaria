namespace OpenSosaria.Importer;

/// <summary>Texts and tables of fights and camps.</summary>
internal static partial class Ultima5DosData
{
    private static readonly (string Name, int Address, int Length)[] FightTables =
    [
        ("foes", 0x13BC, 384),
        ("foe-traits", 0x153C, 96),
        ("foe-ranges", 0x159C, 48),
        ("foe-missiles", 0x15CC, 48),
        ("foe-companions", 0x16D4, 48),
        ("attack-damage", 0x15FC, 56),
        ("attack-ranges", 0x1664, 56),
        ("attack-missiles", 0x169C, 56),
        ("night-foes", 0x1734, 8),
        ("missile-shapes", 0x2188, 50),
        ("cloud-spread", 0x21BA, 16),
        ("apparition-pitches", 0x3A26, 12),
    ];

    private static readonly (string Name, int Address)[] FightTexts =
    [
        // Setting up (ROOT).
        ("fight-line", 0xA402), ("foes-pirates", 0xA3FA), ("sceptre-reclaimed", 0xA406), ("ring-vanished", 0xA422), ("conflict", 0xA438),
        // Turns (COMBAT).
        ("thief", 0x6D74), ("stole-food", 0x6D78), ("foe-escapes", 0x6D8C), ("fight-no-hands", 0x6D98), ("weapon-separator", 0x6DA0),
        ("armed-with", 0x6DA4), ("bare-hands", 0x6DB2), ("weapons-end", 0x6DBE), ("argh", 0x6DC0), ("fight-asleep", 0x6DC8), ("fight-buffer", 0x6DD2),
        ("fight-buffer-off", 0x6DDC), ("fight-buffer-on", 0x6DE0), ("fight-sound", 0x6DE4), ("fight-sound-off", 0x6DEC), ("fight-sound-on", 0x6DF2),
        ("fight-cast", 0x6DF6), ("fight-absorbed", 0x6E00), ("fight-cannot-cast", 0x6E0C), ("fight-get", 0x6E14), ("fight-jimmy", 0x6E1A),
        ("fight-open", 0x6E22), ("fight-push", 0x6E28), ("fight-ready", 0x6E2E), ("fight-search", 0x6E3A), ("fight-use", 0x6E42),
        ("fight-yell", 0x6E4E), ("fight-z-stats", 0x6E54), ("fight-pass", 0x6E60), ("fight-active-none", 0x6E66), ("fight-board", 0x6E7E),
        ("fight-d-what", 0x6E84), ("fight-enter", 0x6E8E), ("fight-fire", 0x6E94), ("fight-hole-up", 0x6E9A), ("fight-ignite", 0x6EA2),
        ("fight-look", 0x6EB0), ("fight-mix", 0x6EB6), ("fight-new-order", 0x6EBA), ("fight-quit", 0x6EC4), ("fight-talk", 0x6ECA),
        ("fight-view", 0x6ED0), ("fight-w-what", 0x6ED6), ("fight-x-it", 0x6EE0), ("fight-unknown", 0x6EE6), ("battle-lost", 0x6EEE),
        ("victory", 0x6F00), ("teleports", 0x6F0C), ("sword-shattered", 0x6F1A), ("vanishes", 0x6F36), ("divides", 0x6F42), ("is-poisoned", 0x6F4E),
        ("regurgitated", 0x6F5E),
        // Attacks and powers (COMSUBS).
        ("spell-failed", 0x99A0), ("fight-missed", 0x99AA), ("possessed", 0x99B4), ("reappears", 0x99C2), ("disappears", 0x99CE), ("gates-daemon", 0x99DC),
        ("grazed", 0x99F2), ("killed", 0x99FC), ("slept", 0x9A06), ("dragged-under", 0x9A10), ("hit", 0x9A22), ("wounded-4", 0x9A2A),
        ("wounded-3", 0x9A3C), ("wounded-2", 0x9A50), ("wounded-1", 0x9A64), ("interferes", 0x9A70), ("aim-shot", 0x9A7E), ("aim", 0x9A84),
        ("nothing-hit", 0x9A8A), ("weapon-line", 0x9A94), ("fight-attack", 0x9A98), ("attack-bare", 0x9AA0),
        // Moving on and off the field (SJOG, CMDS).
        ("stay-with-ship", 0x8E76), ("same-exit", 0x8E88), ("leave-field", 0x8EA6), ("escape-field", 0x8EAE), ("fight-north", 0x8EB8),
        ("fight-south", 0x8EC0), ("fight-east", 0x8EC8), ("fight-west", 0x8ECE), ("fight-blocked", 0x8ED4), ("fight-klimb", 0x8EDE),
        ("up-or-down", 0x8EE6), ("fight-up", 0x8EEC), ("fight-down", 0x8EF2), ("fight-klimb-what", 0x8EFA), ("is-absorbed", 0x8F02),
        ("fight-what", 0x8F12), ("fight-not-here", 0x8F1A), ("fight-no-response", 0x8F24), ("fight-set-active", 0x8F3A),
        ("fight-active-invalid", 0x8F4C), ("passes-out", 0x8F56), ("escape", 0x4574), ("escape-not-here", 0x457B), ("escape-not-yet", 0x4587),
        // Hole up (ROOT, CMDS).
        ("hole-up-and", 0xA2C2), ("hole-up-repair", 0xA2CE), ("sails-must-be", 0xA2DC), ("sails-lowered", 0xA2EC), ("hull-now", 0xA2F8),
        ("hull-end", 0xA302), ("hole-up-camp", 0xA306), ("land-or-ship", 0xA30E), ("camp-on-foot", 0xA322), ("how-many-hours", 0xA32C),
        ("set-a-watch", 0xA348), ("watch-no", 0xA362), ("watch-yes", 0xA368), ("who-guards", 0xA36E), ("none-posted", 0xA386),
        ("camp-asleep", 0x41D4), ("ambushed", 0x41E0), ("party-rested", 0x41EC), ("camp-no-effect", 0x41FB),
        // The apparition (OUTSUBS).
        ("apparition", 0x7750), ("hail", 0x776A), ("reward", 0x7774), ("now-level", 0x77A4), ("level-and", 0x77B8),
        ("gains-1", 0x77C0), ("gains-2", 0x77CA), ("gains-3", 0x77D4), ("reward-end", 0x77DC), ("apparition-speaks", 0x77E0),
        ("apparition-goes", 0x77F8),
        // Names of foes, one (1856) and many (18b6).
        ("foe-0", 0x01C3), ("foe-1", 0x01C8), ("foe-2", 0x01CD), ("foe-3", 0x01D5), ("foe-4", 0x01DC), ("foe-5", 0x01E5), ("foe-6", 0x01EE),
        ("foe-7", 0x01F5), ("foe-8", 0x0000), ("foe-9", 0x0000), ("foe-10", 0x01FA), ("foe-11", 0x0200), ("foe-12", 0x0207), ("foe-13", 0x020D),
        ("foe-14", 0x0216), ("foe-15", 0x0221), ("foe-16", 0x022E), ("foe-17", 0x0238), ("foe-18", 0x023E), ("foe-19", 0x024A), ("foe-20", 0x0250),
        ("foe-21", 0x025A), ("foe-22", 0x025E), ("foe-23", 0x026B), ("foe-24", 0x0271), ("foe-25", 0x0277), ("foe-26", 0x027F), ("foe-27", 0x0285),
        ("foe-28", 0x028C), ("foe-29", 0x0292), ("foe-30", 0x029A), ("foe-31", 0x02A3), ("foe-32", 0x02B0), ("foe-33", 0x02B4), ("foe-34", 0x02BD),
        ("foe-35", 0x02C4), ("foe-36", 0x02CA), ("foe-37", 0x02D3), ("foe-38", 0x02D8), ("foe-39", 0x02DF), ("foe-40", 0x02E6), ("foe-41", 0x02F0),
        ("foe-42", 0x0000), ("foe-43", 0x0000), ("foe-44", 0x02F6), ("foe-45", 0x02FE), ("foe-46", 0x0306), ("foe-47", 0x030F), ("foes-0", 0x031B),
        ("foes-1", 0x0323), ("foes-2", 0x0328), ("foes-3", 0x0330), ("foes-4", 0x0332), ("foes-5", 0x033B), ("foes-6", 0x0344), ("foes-7", 0x034B),
        ("foes-8", 0x0350), ("foes-9", 0x0358), ("foes-10", 0x035A), ("foes-11", 0x0360), ("foes-12", 0x0367), ("foes-13", 0x036E),
        ("foes-14", 0x0370), ("foes-15", 0x037B), ("foes-16", 0x0388), ("foes-17", 0x0393), ("foes-18", 0x039A), ("foes-19", 0x03A7),
        ("foes-20", 0x03AE), ("foes-21", 0x03B9), ("foes-22", 0x03BE), ("foes-23", 0x03C6), ("foes-24", 0x03CD), ("foes-25", 0x03D3),
        ("foes-26", 0x03DC), ("foes-27", 0x03E3), ("foes-28", 0x03EB), ("foes-29", 0x03F2), ("foes-30", 0x03F4), ("foes-31", 0x03FD),
        ("foes-32", 0x0405), ("foes-33", 0x040A), ("foes-34", 0x0414), ("foes-35", 0x041B), ("foes-36", 0x0422), ("foes-37", 0x042D),
        ("foes-38", 0x0433), ("foes-39", 0x043B), ("foes-40", 0x0443), ("foes-41", 0x044E), ("foes-42", 0x0455), ("foes-43", 0x0457),
        ("foes-44", 0x0459), ("foes-45", 0x0462), ("foes-46", 0x046B), ("foes-47", 0x0474),
        // Names of what one can attack with (17f6).
        ("weapon-3", 0x004F), ("weapon-6", 0x0075), ("weapon-16", 0x176C), ("weapon-17", 0x1774), ("weapon-18", 0x177A), ("weapon-19", 0x00E8),
        ("weapon-20", 0x00F4), ("weapon-21", 0x1780), ("weapon-22", 0x0100), ("weapon-23", 0x010D), ("weapon-24", 0x1786), ("weapon-25", 0x0119),
        ("weapon-26", 0x178C), ("weapon-27", 0x1790), ("weapon-28", 0x1798), ("weapon-29", 0x17A2), ("weapon-30", 0x17AC), ("weapon-31", 0x17B8),
        ("weapon-32", 0x17C2), ("weapon-33", 0x17CA), ("weapon-34", 0x17D4), ("weapon-35", 0x0126), ("weapon-36", 0x17DC), ("weapon-37", 0x0135),
        ("weapon-38", 0x17E6), ("weapon-39", 0x0142), ("weapon-40", 0x014E), ("weapon-41", 0x015C),
    ];
}
