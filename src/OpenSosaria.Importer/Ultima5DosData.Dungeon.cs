namespace OpenSosaria.Importer;

/// <summary>Tables and texts of dungeons: overlays DUNGEON and DNGLOOK.</summary>
internal static partial class Ultima5DosData
{
    private static readonly (string Name, int Address, int Length)[] DungeonTables =
    [
        // Who wanders in corridors, and how it looks at first.
        ("wanderer-kinds", 0x173C, 8), ("wanderer-looks", 0x1744, 8), ("cells-of-no-floor", 0x991A, 64),
        // Rooms whose foes come back, by location and room.
        ("restless-rooms", 0x383A, 6),
        // Battlefields: what stands in the middle, where the party and its foes stand, and what rooms leave to chance.
        ("ladder-tiles", 0x244A, 8), ("camp-columns", 0x2452, 6), ("camp-rows", 0x2458, 6), ("party-places", 0x245E, 24), ("foe-places", 0x2476, 64),
        ("camp-foe-columns", 0x24B6, 16), ("camp-foe-rows", 0x24C6, 16), ("room-foes", 0x385E, 8), ("room-spreads", 0x3842, 13), ("room-qualities", 0x3850, 13),
        // Signs on the walls, by dungeon and by sign.
        ("sign-starts", 0x2DE8, 8), ("sign-counts", 0x2DF0, 8), ("sign-columns", 0x2DF8, 11), ("sign-rows", 0x2E04, 11),
        // The corridor: parts of the pictures and their places by how far away they are.
        ("wing-beats", 0x2E26, 4), ("wanderer-lefts", 0x2E2A, 8), ("wanderer-tops", 0x2E32, 16), ("spark-starts", 0x2E42, 8), ("spark-ends", 0x2E4A, 8),
        ("spark-numbers", 0x2E52, 8), ("spark-widths", 0x2E5A, 8), ("wall-lefts", 0x2E62, 16), ("item-lefts", 0x2E72, 8), ("item-tops", 0x2E7A, 16),
        ("front-walls", 0x2E8A, 6), ("drop-rows", 0x2E90, 10), ("side-drop-rows", 0x2E9A, 10), ("upper-items", 0x2F16, 8), ("lower-items", 0x2F1E, 8),
        ("spray-0", 0x2EA4, 48), ("spray-1", 0x2ED4, 30), ("spray-2", 0x2EF2, 24), ("spray-3", 0x2F0A, 6), ("spray-top", 0x2F10, 6),
    ];

    private static readonly (string Name, int Address)[] DungeonTexts =
    [
        ("room-enter", 0x2C58), ("heading-0", 0x2C7C), ("heading-1", 0x2C82), ("heading-2", 0x2C88), ("heading-3", 0x2C8E),
        ("level-title", 0x2C9A), ("direction-title", 0x2C9D), ("field-ouch", 0x2CA8), ("electric-field", 0x2CAF), ("advance", 0x2CC0),
        ("doorway-right", 0x2CC9), ("turn-right", 0x2CDA), ("back-up", 0x2CE6), ("doorway-left", 0x2CEF), ("turn-left", 0x2D00), ("turn-around", 0x2D0B),
        ("blocked-by-wall", 0x2D19), ("blocked-by-foe", 0x2D23), ("sleep-field", 0x2D53), ("poison-field", 0x2D61), ("pit-trap", 0x2D6A), ("falling", 0x2D75), ("splat", 0x2D81),
        ("attacked-below", 0x2D92), ("attacked-from", 0x2D9B), ("attacked-0", 0x2DA6), ("attacked-1", 0x2DAC), ("attacked-2", 0x2DB1), ("attacked-3", 0x2DB7),
        ("attacked-end", 0x2DBC), ("fire-field", 0x2DBF), ("bomb-trap", 0x2DC7), ("kaboom", 0x2DD3), ("dungeon-asleep", 0x2DDD),
        ("level-down", 0x6C6C), ("level-up", 0x6C74), ("level-failed", 0x6C7A), ("exit-to", 0x6C84), ("exit-underworld", 0x6C8E), ("exit-britannia", 0x6C9C),
        ("attack-ahead", 0x6CAA), ("attack-nobody", 0x6CB2), ("klimb-both", 0x6CBA), ("klimb-pass", 0x6CC6), ("klimb-one", 0x6CCE), ("klimb-with-what", 0x6CD6), ("klimb-nothing", 0x6CEA),
        // Look.
        ("glance-dark", 0x752E), ("glance", 0x7542), ("glance-field-0", 0x754C), ("glance-field-1", 0x755C), ("glance-field-2", 0x7572), ("glance-field-3", 0x7584),
        ("glance-field-4", 0x7598), ("glance-stalactite", 0x75AA), ("glance-cave-in", 0x75C2), ("glance-pirate", 0x75D8), ("glance-adventurer", 0x75FA),
        ("glance-0", 0x7618), ("glance-1", 0x7624), ("glance-2", 0x7634), ("glance-3", 0x7644), ("glance-4", 0x7650), ("glance-5", 0x7662), ("glance-6", 0x7670),
        ("glance-7", 0x7678), ("glance-9", 0x769A), ("glance-10", 0x76AC), ("glance-11", 0x76BC), ("glance-13", 0x76D6), ("glance-14", 0x76E0), ("glance-15", 0x76F0),
        ("drink", 0x7700), ("drink-no", 0x7712), ("drink-yes", 0x7718), ("drink-cured", 0x7726), ("drink-healed", 0x772E), ("drink-poisoned", 0x7738), ("drink-bad", 0x7744),
    ];

    private static readonly (string Name, int Address, int Count)[] DungeonTextLists =
    [
        ("sign-*", 0x2E10, 11),
    ];
}
