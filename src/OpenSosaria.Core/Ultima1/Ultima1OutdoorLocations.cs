namespace OpenSosaria.Core;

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
        <= Ultima1LandmarkId.LastTown => Ultima1LandmarkKind.Town,
        <= Ultima1LandmarkId.LastCastle => Ultima1LandmarkKind.Castle,
        <= Ultima1LandmarkId.LastSignpost => Ultima1LandmarkKind.Signpost,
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
    public int? CastleNumber => CastleKeyId is null ? null : Landmark.Id - Ultima1LandmarkId.LastTown;
    public bool KingIsProtected => CastleNumber == 1;
}

/// <summary>The active dungeon position, facing and floor.</summary>
public sealed record Ultima1DungeonEntry(Ultima1Landmark Landmark, (int X, int Y) Position,
    Ultima1NearbyTerrain NearbyTerrain, int Depth, OverworldAction Facing, ushort FloorSeed,
    OverworldMap<Ultima1DungeonCell> Floor)
    : Ultima1AreaEntry(Landmark, Position, NearbyTerrain)
{
    public ushort ExitHitPointAward { get; init; }
}

/// <summary>The landmark and settlement tables of the imported module.</summary>
/// <param name="LandmarkPositions">Overworld coordinates in landmark id order, starting with id 1.</param>
/// <param name="SignpostRewardAttributes">The attribute each signpost raises, in signpost order.</param>
/// <param name="SettlementActors">The starting residents of each settlement layout.</param>
internal sealed record Ultima1LocationTables(
    IReadOnlyList<(int X, int Y)> LandmarkPositions,
    IReadOnlyList<ushort> SignpostRewardAttributes,
    IReadOnlyList<IReadOnlyList<Ultima1SettlementActor>> SettlementActors);

internal sealed class Ultima1OutdoorLocations(Ultima1LocationTables tables, Ultima1TextCatalogue text)
{
    internal const int SettlementWidth = 38;
    internal const int SettlementHeight = 18;
    internal const int SettlementCount = 10;
    internal const int LandmarkCount = 84;
    internal const int SignpostCount = 8;
    internal const int ActorsPerSettlement = 15;
    private const int AttributeCount = 7;

    internal Ultima1Landmark? Find((int X, int Y) position)
    {
        for (var i = 0; i < tables.LandmarkPositions.Count; i++)
        {
            if (position == tables.LandmarkPositions[i])
                return new(i + 1, position, text.ReadName(Ultima1NameList.Landmarks, i + 1));
        }
        return null;
    }

    internal string Describe(Ultima1Landmark? landmark, byte groundFrame, int continent)
    {
        if (landmark is not null)
        {
            return landmark.Kind == Ultima1LandmarkKind.Town
                ? text.Read(Ultima1Text.InformTownPrefix) + landmark.Name : landmark.Name;
        }

        return groundFrame switch
        {
            (byte)Ultima1SurfaceFrame.Water => text.Read(Ultima1Text.InformWater),
            (byte)Ultima1SurfaceFrame.Woods => text.Read(Ultima1Text.InformWoods),
            _ => text.Read(Ultima1Text.InformContinentPrefix) + text.ReadName(Ultima1NameList.Continents, continent)
        };
    }

    internal IReadOnlyList<string> ReadInscription(int index) =>
        text.ReadBlock(Ultima1TextBlock.SignpostInscription, index);

    internal int ReadRewardAttribute(int index)
    {
        var attribute = tables.SignpostRewardAttributes[index];
        if (attribute >= AttributeCount)
            throw new InvalidDataException("Invalid signpost attribute index.");
        return attribute;
    }

    internal string ReadRewardName(Ultima1SignpostEffect effect, int index) =>
        text.ReadName(effect == Ultima1SignpostEffect.Attribute ? Ultima1NameList.Attributes : Ultima1NameList.Weapons,
            index);

    internal IReadOnlyList<Ultima1SettlementActor> ReadActors(int layout) => tables.SettlementActors[layout];
}
