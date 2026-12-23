using System.Buffers.Binary;

namespace OpenSosaria.Core;

/// <summary>Tables of Britannia, the Underworld, places and their people, and the commands of travel.</summary>
public sealed partial class Ultima5Rules
{
    /// <summary>The first map of each place in its file, by location (1e19).</summary>
    internal ReadOnlySpan<byte> PlaceMaps => Table("place-maps");
    /// <summary>Where the 32 places and 8 dungeons lie, by location less one (1e8a, 1eb2).</summary>
    internal ReadOnlySpan<byte> PlaceColumns => Table("place-columns");
    internal ReadOnlySpan<byte> PlaceRows => Table("place-rows");
    /// <summary>Where the shrines are (1f6e, 1f76), in the order of the virtues.</summary>
    internal ReadOnlySpan<byte> ShrineColumns => Table("shrine-columns");
    internal ReadOnlySpan<byte> ShrineRows => Table("shrine-rows");
    /// <summary>The parts of the map with a dungeon (3866) or a shrine (386e).</summary>
    internal ReadOnlySpan<byte> DungeonParts => Table("dungeon-parts");
    internal ReadOnlySpan<byte> ShrineParts => Table("shrine-parts");
    /// <summary>Where each part of Britannia stands in its file, FF for deep water (3876).</summary>
    internal ReadOnlySpan<byte> BritanniaParts => Table("britannia-parts");
    /// <summary>Where the shards lie in the Underworld, and which each is (3a06 to 3a0e).</summary>
    internal ReadOnlySpan<byte> ShardColumns => Table("shard-columns");
    internal ReadOnlySpan<byte> ShardRows => Table("shard-rows");
    internal ReadOnlySpan<byte> ShardKinds => Table("shard-kinds");

    /// <summary>Creatures by land and sea (2bc0 to 2bda) and their chances in 256 (2bdc to 2bf6), above and below ground.</summary>
    internal ReadOnlySpan<byte> LandCreatures => Table("land-creatures");
    internal ReadOnlySpan<byte> LowerLandCreatures => Table("lower-land-creatures");
    internal ReadOnlySpan<byte> SeaCreatures => Table("sea-creatures");
    internal ReadOnlySpan<byte> LowerSeaCreatures => Table("lower-sea-creatures");
    internal ReadOnlySpan<byte> LandChances => Table("land-chances");
    internal ReadOnlySpan<byte> LowerLandChances => Table("lower-land-chances");
    internal ReadOnlySpan<byte> SeaChances => Table("sea-chances");
    internal ReadOnlySpan<byte> LowerSeaChances => Table("lower-sea-chances");
    /// <summary>Moves of a pirate ship before it rests once, by its direction and the wind from 1 on (2bf8).</summary>
    internal int PirateDelay(int direction, int wind) => Word("pirate-delays", direction * 4 + wind - 1);
    /// <summary>The cells around the party, a quarter of the view, where a Shadowlord counts its turns (2c18).</summary>
    internal ReadOnlySpan<byte> ShadowlordRing => Table("shadowlord-ring");

    /// <summary>The row where a Shadowlord stands in each town, by location (13a5).</summary>
    internal ReadOnlySpan<byte> ShadowlordRows => Table("shadowlord-rows");
    /// <summary>What the harpsichord's keys sound like (2746), and the tune that opens a wall (275a).</summary>
    internal ushort HarpsichordPitch(int note) => Word("harpsichord-pitches", note);
    internal ReadOnlySpan<byte> SecretTune => Table("secret-tune");
    /// <summary>The bits of those people of a place who are marked by quality FF (28c2).</summary>
    internal uint MarkedPeople(int location) => BinaryPrimitives.ReadUInt32LittleEndian(Table("marked-people")[(location * 4)..]);
    /// <summary>A bit for each tile that people do not walk on (367e).</summary>
    internal ReadOnlySpan<byte> PeoplesBarriers => Table("peoples-barriers");

    /// <summary>The reagents of each spell, sulfurous ash in the highest bit (1cc0).</summary>
    internal int Recipe(int spell)
    {
        const int nightshade = 0x02;
        int reagents = Table("recipes")[spell];
        // The manual's sixth reagent. With it the program's mixture explodes.
        return spell == (int)Ultima5Spell.Clone && !PlaysAsProgram ? reagents | nightshade : reagents;
    }
    /// <summary>The tile of each dungeon's entrance, in the order of the words of power (4512).</summary>
    internal ReadOnlySpan<byte> DungeonEntrances => Table("dungeon-entrances");
}
