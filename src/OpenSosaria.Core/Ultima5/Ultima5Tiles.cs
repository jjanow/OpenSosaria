namespace OpenSosaria.Core;

/// <summary>The ground's tiles that rules name, of the first 256. The game's own words for them are in LOOK2.DAT.</summary>
internal static class Ultima5Ground
{
    internal const byte DeepWater = 1, Shoals = 3, Swamp = 4, Grass = 5, Brush = 6, Desert = 7, ThickBrush = 8, Trees = 9, Mountains = 0x0C, Peaks = 0x0D, LastHills = 0x0F,
        Hut = 0x10, CodexShrine = 0x11, Keep = 0x12, Village = 0x13, Towne = 0x14, Castle = 0x15, Cave = 0x16, Mine = 0x17, Dungeon = 0x18, Shrine = 0x19, RuinedShrine = 0x1A,
        Lighthouse = 0x1B, DesertEdge = 0x1E, DesertEdgeLast = 0x1F, FirstRoad = 0x20, LastRoad = 0x26, Lamp = 0x2A, BareTree = 0x2B, PlowedPatch = 0x2C, Crops = 0x2D,
        FruitTree = 0x2E, Cactus = 0x2F, BlackthornsCastle = 0x39, BritishsCastle = 0x3E, Rail = 0x43, Cobble = 0x44, CannonFloor = 0x45, Pier = 0x47, Bridge = 0x48, RockPile = 0x4C,
        Plant = 0x5B, WideBridge = 0x6A, Stocks = 0x84, Manacles = 0x85, Grate = 0x86, Archway = 0x87, LooseBrick = 0x8C, Harpsichord = 0x8D, Lava = 0x8F, Chair = 0x90,
        FirstOddDoor = 0x97, Portcullis = 0x99, Mirror = 0x9D, BrokenMirror = 0x9F, HitchingPost = 0xA2, Bed = 0xAB, Cannon = 0xB4, FirstDoor = 0xB8, LastDoor = 0xBB,
        Fireplace = 0xBC, Stairs = 0xC4, LadderUp = 0xC8, LadderDown = 0xC9, FenceFirst = 0xCA, FenceLast = 0xCB, Waterfall = 0xD4, Moongate = 0xDC, ClosedDungeon = 0xDF,
        Darkness = 0xFF;
}

/// <summary>Things, creatures and vehicles, of the second 256 tiles. Most have four pictures or directions from the given one on.</summary>
internal static class Ultima5Things
{
    internal const byte Horse = 0x10, RiddenHorse = 0x12, Carpet = 0x14, Blank = 0x16, RolledCarpet = 0x1B, OnFoot = 0x1C, SleepingPerson = 0x1E, LastCorpse = 0x1F,
        ShipUnderSail = 0x20, Ship = 0x24, Skiff = 0x28, PirateShip = 0x2C, FirstPerson = 0x40, Guard = 0x70, OldMan = 0x74, LordBritish = 0x78, Blackthorn = 0x78,
        SeaHorse = 0x80, Squid = 0x84, Serpent = 0x88, Shark = 0x8C, Bat = 0x94, Shard = 0xB4, Amulet = 0xB7, Insects = 0xBC, Daemon = 0xD8, Dragon = 0xDC, SandTrap = 0xE0,
        Troll = 0xE4, Field = 0xE8, Whirlpool = 0xEC, Mongbat = 0xF0, Rotworm = 0xF8, Shadowlord = 0xFC;

    /// <summary>The kind of a thing, without its picture or direction.</summary>
    internal static int Kind(int tile) => tile & 0xFC;
}
