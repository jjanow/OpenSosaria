namespace OpenSosaria.Core;

/// <summary>Frames in the surface object table and the mapped ground buffer.</summary>
internal static class Ultima1SurfaceFrame
{
    internal const ushort Water = 0;
    internal const ushort Grass = 1;
    internal const ushort Woods = 2;
    internal const ushort Mountains = 3;
    internal const ushort FirstLandmark = 4;
    internal const ushort LastLandmark = 9;
    internal const ushort Player = 10;
    internal const ushort Horse = 11;
    internal const ushort Frigate = 14;
    internal const ushort SecondFrigate = 15;
    internal const ushort Shuttle = 17;
    internal const ushort TimeMachine = 18;

    // Fifteen monsters follow at every second frame: four on water, five in woods, then six on grass.
    internal const ushort FirstHostile = 19;
    internal const ushort ThirdWaterHostile = 23;
    internal const ushort LastWaterHostile = 25;
    internal const ushort ThirdWoodsHostile = 31;
    internal const ushort LastWoodsHostile = 35;
    internal const ushort LastHostile = 47;
    private const int FramesPerHostile = 2;
    private const int LowTransportOffset = 10;
    private const int HighTransportOffset = 11;

    internal static bool IsHostile(ushort frame) => frame is >= FirstHostile and <= LastHostile;

    internal static ushort OfMonster(int monster) => (ushort)(FirstHostile + FramesPerHostile * monster);

    internal static int MonsterOf(ushort frame) => (frame - FirstHostile) / FramesPerHostile;

    /// <summary>The transport a parked frame boards. Both frigate frames give the frigate.</summary>
    internal static int TransportOf(ushort frame) => frame switch
    {
        >= Horse and <= Frigate => frame - LowTransportOffset,
        >= SecondFrigate and <= TimeMachine => frame - HighTransportOffset,
        _ => Ultima1Transport.OnFoot
    };

    internal static ushort OfTransport(int transport) =>
        (ushort)(transport + (transport <= Ultima1Transport.Frigate ? LowTransportOffset : HighTransportOffset));
}

/// <summary>Live transport indices, which also index the transport quantities and rule tables.</summary>
internal static class Ultima1Transport
{
    internal const int OnFoot = 0;
    internal const int Horse = 1;
    internal const int Cart = 2;
    internal const int Raft = 3;
    internal const int Frigate = 4;
    internal const int Aircar = 5;
    internal const int Shuttle = 6;
    internal const int TimeMachine = 7;
}

internal static class Ultima1Spell
{
    internal const int Prayer = 0;
    internal const int Open = 1;
    internal const int Unlock = 2;
    internal const int MagicMissile = 3;

    /// <summary>Spell shops accept this spell's key without listing it.</summary>
    internal const int UnlistedInShops = 4;
    internal const int LadderDown = 5;
    internal const int LadderUp = 6;
    internal const int Blink = 7;
    internal const int Create = 8;
    internal const int Destroy = 9;
    internal const int Kill = 10;
}

internal static class Ultima1Weapon
{
    internal const int Amulet = 8;
    internal const int Wand = 9;
    internal const int Staff = 10;
    internal const int Triangle = 11;
}

internal static class Ultima1Class
{
    internal const int Cleric = 1;
    internal const int Wizard = 2;
    internal const int Thief = 3;
}

/// <summary>Landmark ids run through towns, castles, signposts and then dungeons.</summary>
internal static class Ultima1LandmarkId
{
    internal const int LastTown = 32;
    internal const int LastCastle = 40;
    internal const int FirstSignpost = 41;
    internal const int LastSignpost = 48;
    internal const int CastleLayoutCount = 2;
    internal const int TownLayoutCount = 8;
}

/// <summary>Raw cell values in town and castle layouts.</summary>
internal static class Ultima1SettlementTile
{
    internal const byte Floor = 1;
    internal const byte FirstWalkableMarker = 51;
    internal const byte TownHealingOffering = 51;
    internal const byte CastleAttributeOffering = 51;
    internal const byte CastleWeaponOffering = 52;
    internal const byte CastleFoodOffering = 53;
    internal const byte ArmourCounter = 54;
    internal const byte ArmourCache = 55;
    internal const byte FoodCounter = 56;
    internal const byte FoodCache = 57;
    internal const byte WeaponCounter = 58;
    internal const byte WeaponCache = 59;
    internal const byte SpellCounter = 60;
    internal const byte TavernCounter = 61;
    internal const byte TransportCounter = 62;

    // Castles reuse three of the counter values.
    internal const byte FirstCastleLock = 60;
    internal const byte SecondCastleLock = 61;
    internal const byte Throne = 62;
    internal const byte Open = 63;
}

/// <summary>The overworld is four continents in a two by two grid.</summary>
internal static class Ultima1World
{
    internal const int Width = 168;
    internal const int Height = 156;
    internal const int ContinentWidth = 84;
    internal const int ContinentHeight = 78;
    internal const int ContinentCount = 4;

    /// <summary>The highest value of the signed 16-bit counters such as hit points, food and coin.</summary>
    internal const int CounterCap = 9999;

    /// <summary>Purchases and finds stop adding to an inventory quantity here.</summary>
    internal const int QuantityCap = 255;
}
