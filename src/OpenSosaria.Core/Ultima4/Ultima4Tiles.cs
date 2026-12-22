namespace OpenSosaria.Core;

/// <summary>Tiles that the rules of fights, magic and dungeons compare with.</summary>
internal static class Ultima4Tiles
{
    internal const byte Marsh = 3, Brush = 5, Forest = 6, Hills = 7, DungeonDoor = 9, Ship = 0x10, FloorBrick = 0x16,
        Bridge = 0x17, FirstPerson = 0x20, Body = 0x38, Chest = 0x3C, BrickFloor = 0x3E, WoodFloor = 0x3F,
        PoisonField = 0x44, EnergyField = 0x45, FireField = 0x46, SleepField = 0x47, Wall = 0x49, Altar = 0x4A, Lava = 0x4C,
        Missile = 0x4D, MagicBolt = 0x4E, Blast = 0x4F, Guard = 0x50, LordBritish = 0x5E;
    /// <summary>How many tiles are open water: deep, middle and shallow.</summary>
    internal const byte Waters = 3;
}

/// <summary>Creatures by their first picture. Those at sea have two pictures and the others four.</summary>
internal static class Ultima4Creatures
{
    internal const byte First = 0x80, Pirate = 0x80, Nixie = 0x84, Squid = 0x86, Serpent = 0x88, Seahorse = 0x8A, Whirlpool = 0x8C,
        Twister = 0x8E, Rat = 0x90, Bat = 0x94, Spider = 0x98, Ghost = 0x9C, Slime = 0xA0, Troll = 0xA4, Gremlin = 0xA8, Mimic = 0xAC,
        Reaper = 0xB0, Insects = 0xB4, Gazer = 0xB8, Phantom = 0xBC, Skeleton = 0xC4, Rogue = 0xC8, Python = 0xCC, Ettin = 0xD0,
        Cyclops = 0xD8, Wisp = 0xDC, Mage = 0xE0, Liche = 0xE4, LavaLizard = 0xE8, Zorn = 0xEC, Daemon = 0xF0, Hydra = 0xF4,
        Dragon = 0xF8, Balron = 0xFC;

    /// <summary>Those the undead spell turns and sleep does not hold (routine 636d).</summary>
    internal static bool IsUndead(byte tile) => tile is Ghost or Phantom or Skeleton or Liche;

    /// <summary>Its place in the tables of creatures (routine 7c25).</summary>
    internal static int Kind(byte tile)
    {
        const int people = 0x24, seaKinds = 8;
        if (tile < First)
            return (tile & 0x1F) + people;
        var pair = (tile - First) / 2;
        return pair < seaKinds ? pair : (tile - First) / 4 + seaKinds / 2;
    }
}
