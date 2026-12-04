using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

public enum Ultima1LandmarkKind
{
    Town,
    Castle,
    Signpost,
    Dungeon
}

public sealed record Ultima1Landmark(int Id, (int X, int Y) Position, string Name)
{
    public Ultima1LandmarkKind Kind => Id switch
    {
        <= 32 => Ultima1LandmarkKind.Town,
        <= 40 => Ultima1LandmarkKind.Castle,
        <= 48 => Ultima1LandmarkKind.Signpost,
        _ => Ultima1LandmarkKind.Dungeon
    };
}

public sealed record Ultima1SurfaceInformation(Ultima1Landmark? Landmark, string Description);

public enum Ultima1SignpostEffect
{
    Silent,
    NoEffect,
    Attribute,
    Weapon
}

public sealed record Ultima1SignpostVisit(IReadOnlyList<string> Inscription, bool QuestCompleted,
    Ultima1SignpostEffect Effect, string? RewardName, int Amount);

public sealed record Ultima1EnterResult(Ultima1Landmark? Landmark, Ultima1SignpostVisit? Signpost = null,
    Ultima1AreaEntry? Area = null);

public readonly record struct Ultima1NearbyTerrain(int Water, int Grass, int Woods);

public abstract record Ultima1AreaEntry(Ultima1Landmark Landmark, (int X, int Y) Position, Ultima1NearbyTerrain NearbyTerrain);

public readonly record struct Ultima1SettlementActor(short Frame, int X, int Y, ushort HitPoints);

public sealed record Ultima1SettlementEntry(Ultima1Landmark Landmark, (int X, int Y) Position,
    Ultima1NearbyTerrain NearbyTerrain, int LayoutIndex, OverworldMap<byte> Layout,
    IReadOnlyList<Ultima1SettlementActor> Actors, int? CastleKeyId) : Ultima1AreaEntry(Landmark, Position, NearbyTerrain)
{
    public int? CastleNumber => CastleKeyId is null ? null : Landmark.Id - 32;
    public bool KingIsProtected => CastleNumber == 1;
}

public sealed record Ultima1DungeonEntry(Ultima1Landmark Landmark, (int X, int Y) Position,
    Ultima1NearbyTerrain NearbyTerrain, int Depth, OverworldAction Facing, ushort FloorSeed)
    : Ultima1AreaEntry(Landmark, Position, NearbyTerrain);

internal sealed class Ultima1OutdoorLocations(byte[] data)
{
    internal const int SettlementWidth = 38;
    internal const int SettlementHeight = 18;
    internal const int SettlementCount = 10;
    private const int LocationCount = 84;
    private const int ActorCount = 15;
    private const int ActorRecordSize = 8;
    private static readonly int[][] InscriptionOffsets =
    [
        [0x99e, 0x9b6],
        [0x9c7, 0x9dd],
        [0x9f9, 0xa07],
        [0xa21, 0xa30, 0xa44, 0xa5c, 0xa6b, 0xa7d, 0xa96, 0xaae],
        [0xac8, 0xad8, 0xae8, 0xb02],
        [0xac8, 0xb1c],
        [0xac8, 0xb2e],
        [0xb44, 0xb59]
    ];

    internal Ultima1Landmark? Find((int X, int Y) position)
    {
        for (var i = 0; i < LocationCount; i++)
        {
            if (position == (data[0x18c8 + i], data[0x191c + i]))
                return new(i + 1, position, ReadName(0x307c, i + 1));
        }
        return null;
    }

    internal string Describe(Ultima1Landmark? landmark, byte groundFrame, int continent)
    {
        if (landmark is not null)
            return landmark.Kind == Ultima1LandmarkKind.Town ? ReadText(0xc6b) + landmark.Name : landmark.Name;

        return groundFrame switch
        {
            0 => ReadText(0xc78),
            2 => ReadText(0xc87),
            _ => ReadText(0xc9c) + ReadName(0x3174, continent)
        };
    }

    internal IReadOnlyList<string> ReadInscription(int index) =>
        Array.AsReadOnly(Array.ConvertAll(InscriptionOffsets[index], ReadText));

    internal int ReadRewardAttribute(int index)
    {
        var attribute = ReadWord(0x3708 + index * 2);
        if (attribute > 6)
            throw new InvalidDataException("Invalid DOS signpost attribute index.");
        return attribute;
    }

    internal string ReadRewardName(Ultima1SignpostEffect effect, int index) =>
        ReadName(effect == Ultima1SignpostEffect.Attribute ? 0x28aa : 0x277e, index);

    internal IReadOnlyList<Ultima1SettlementActor> ReadActors(int layout)
    {
        var actors = new Ultima1SettlementActor[ActorCount];
        for (var i = 0; i < actors.Length; i++)
        {
            var offset = 0x31dc + (layout * ActorCount + i) * ActorRecordSize;
            actors[i] = new((short)ReadWord(offset), ReadWord(offset + 2), ReadWord(offset + 4), ReadWord(offset + 6));
        }
        return Array.AsReadOnly(actors);
    }

    private ushort ReadWord(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset));

    private string ReadName(int table, int index) => ReadText(ReadWord(table + index * 2));

    private string ReadText(int offset)
    {
        if (offset >= data.Length)
            throw new InvalidDataException("The DOS outdoor text pointer is outside the data segment.");

        var text = data.AsSpan(offset);
        var length = text.IndexOf((byte)0);
        if (length < 0)
            throw new InvalidDataException("The DOS outdoor text has no terminator.");
        return Ultima1CharacterCreation.NameEncoding.GetString(text[..length]);
    }
}
