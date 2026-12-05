namespace OpenSosaria.Core;

/// <summary>The rule tables and text the session reads from the imported module.</summary>
/// <param name="SpawnThresholds">The spawn roll limit for each experience level.</param>
/// <param name="MonsterWeights">The hit point weight of each outdoor monster.</param>
/// <param name="MonsterDamage">The strength of each outdoor monster.</param>
/// <param name="WeaponRanges">The reach of each weapon in cells. Zero means it cannot attack.</param>
/// <param name="PursuitThresholds">The chance in 100 that a monster steps towards each transport.</param>
/// <param name="FoodIntervals">The turns per unit of food on each transport.</param>
internal sealed record Ultima1Rules(
    ushort[] SpawnThresholds, ushort[] MonsterWeights, ushort[] MonsterDamage, ushort[] WeaponRanges,
    ushort[] PursuitThresholds, ushort[] FoodIntervals)
{
    internal Ultima1OutdoorLocations? Locations { get; init; }
    internal Ultima1InventoryRules? Inventory { get; init; }
    internal Ultima1TextCatalogue? Text { get; init; }
    internal Func<Ultima1SpaceRules>? LoadSpace { get; init; }
    internal Func<Ultima1MondainRules>? LoadMondain { get; init; }
    internal IReadOnlyList<(int X, int Y)> DungeonObstacles { get; init; } = [];
    internal Ultima1DungeonFloorBuilder? DungeonFloors { get; init; }
}
