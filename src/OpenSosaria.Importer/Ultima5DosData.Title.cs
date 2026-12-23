namespace OpenSosaria.Importer;

/// <summary>The title, the story, the making of a character and the transfer from Ultima IV.</summary>
internal static partial class Ultima5DosData
{
    private static readonly (string Name, int Address, int Length)[] TitleTables =
    [
        ("logo-widths", 0x5306, 14),
        ("logo-heights", 0x5314, 14),
        ("letter-widths", 0x50CA, 124),
        ("story-lefts", 0x2F98, 42),
        ("story-rights", 0x2FC2, 84),
        ("story-offsets", 0x3016, 42),
        ("story-tops", 0x3040, 21),
        ("story-bottoms", 0x3056, 21),
        ("story-pen-x", 0x306C, 21),
        ("story-pen-y", 0x3082, 21),
        ("story-parts", 0x3098, 21),
        ("story-files", 0x30AE, 21),
        ("story-x", 0x30C4, 21),
        ("story-y", 0x30DA, 21),
        ("story-kinds", 0x30F0, 21),
        ("virtue-intelligence", 0x5164, 8),
        ("virtue-dexterity", 0x516C, 8),
        ("virtue-strength", 0x5174, 8),
        ("question-offsets", 0x517C, 128),
        ("card-x", 0x51FC, 8),
        ("card-y", 0x5204, 8),
        ("show-step-x", 0x24D6, 8),
        ("show-step-y", 0x24DE, 8),
    ];

    private static readonly (string Name, int Address)[] TitleTexts =
    [
        ("story-door", 0x2F31), ("story-step", 0x2F5F),
        ("menu-0", 0x310C), ("menu-1", 0x311B), ("menu-2", 0x3130), ("menu-3", 0x3148), ("menu-4", 0x315E), ("menu-5", 0x316F),
        ("title-journey", 0x31A4), ("copyright", 0x31C1), ("menu-select", 0x31DD),
        ("no-game", 0x31F0), ("no-game-create", 0x3203), ("no-game-transfer", 0x321E),
        ("scene-0", 0xA010), ("scene-1", 0xA01E), ("scene-2", 0xA02A), ("scene-3", 0xA036),
        ("create-name", 0xA06A), ("create-sex", 0xA08C),
        ("transfer-bad", 0x3282), ("transfer-stop", 0x32B4), ("transfer-return", 0x32D4),
        ("profession-0", 0x3306), ("profession-1", 0x330C), ("profession-2", 0x3312), ("profession-3", 0x331B),
        ("profession-4", 0x3322), ("profession-5", 0x332A), ("profession-6", 0x3333), ("profession-7", 0x333B),
        ("transfer-title", 0x3357), ("transfer-insert", 0x3379), ("transfer-drive", 0x33A1), ("transfer-abort", 0x33B8),
        ("transfer-found", 0x33D9), ("transfer-level", 0x33E1), ("transfer-is-male", 0x33EA), ("transfer-is-female", 0x33F1),
        ("transfer-str", 0x33FA), ("transfer-dex", 0x3401), ("transfer-int", 0x3408), ("transfer-is", 0x340F),
        ("transfer-an-avatar", 0x3414), ("transfer-not-avatar", 0x341F), ("transfer-male", 0x342D), ("transfer-female", 0x3432),
        ("transfer-avatar", 0x3440), ("transfer-non-avatar", 0x3447), ("transfer-keep-name", 0x345E), ("transfer-new-name", 0x346E),
        ("transfer-keep-sex", 0x3495), ("transfer-class-avatar", 0x34CF), ("transfer-class-kept", 0x34E7),
        ("transfer-experience-done", 0x3514), ("transfer-level-done", 0x354A), ("transfer-strength", 0x357B), ("transfer-of-fifty", 0x358A),
        ("transfer-of-thirty", 0x3595), ("transfer-dexterity", 0x35AE), ("transfer-intelligence", 0x35E2), ("transfer-saving", 0x361E),
        ("transfer-frame-left", 0x3676), ("transfer-frame-right", 0x367A), ("transfer-frame-title", 0x6D3A),
        ("transfer-line-0", 0x6CF8), ("transfer-line-1", 0x6D02), ("transfer-line-2", 0x6D0A), ("transfer-line-3", 0x6D12),
        ("transfer-line-4", 0x6D1A), ("transfer-line-5", 0x6D22), ("transfer-line-6", 0x6D2A), ("transfer-line-7", 0x6D32),
        ("disk-insert", 0x545F), ("disk-four", 0x547A), ("disk-player", 0x548F), ("disk-disk", 0x5496), ("disk-drive", 0x549C),
    ];
}
