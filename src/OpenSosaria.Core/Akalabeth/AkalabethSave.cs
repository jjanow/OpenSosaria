namespace OpenSosaria.Core;

/// <summary>
/// All of a game of Akalabeth at a command prompt, the random generator included. The original saves nothing, so this is OpenSosaria's own.
/// </summary>
public sealed record AkalabethSave
{
    public required ulong Random { get; init; }
    public required double LuckyNumber { get; init; }
    public required int Difficulty { get; init; }
    public required bool PlaybookDifficultyScaling { get; init; }
    public required bool KillOnlyExitHitPoints { get; init; }
    public required bool RepeatableLuckyNumberZero { get; init; }
    public required byte[] World { get; init; }
    public required int TownX { get; init; }
    public required int TownY { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required bool PauseEnabled { get; init; }
    /// <summary>What the last redraw showed of the food, the hit points and the gold, or null before the first turn.</summary>
    public double[]? Status { get; init; }
    public required AkalabethClass Class { get; init; }
    /// <summary>Hit points, strength, dexterity, stamina, wisdom and gold.</summary>
    public required double[] Attributes { get; init; }
    public required string Name { get; init; }
    public required int QuestTask { get; init; }
    /// <summary>What the player has of each thing in the module's shop, by its key, and in the slots that have none.</summary>
    public required Dictionary<string, double> Inventory { get; init; }
    public required double[] UnlistedInventory { get; init; }
    /// <summary>Null until the first dungeon is entered.</summary>
    public AkalabethDungeonSave? Dungeon { get; init; }
}

public sealed record AkalabethDungeonSave
{
    public required int Depth { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int FacingX { get; init; }
    public required int FacingY { get; init; }
    public required int PendingHitPoints { get; init; }
    public required short[] Tiles { get; init; }
    public required AkalabethMonsterSave[] Monsters { get; init; }
}

public sealed record AkalabethMonsterSave(int Type, int X, int Y, int HitPoints, bool Active);
