namespace OpenSosaria.Core;

public enum AkalabethSurfaceAction
{
    Unknown,
    North,
    East,
    West,
    South,
    Enter,
    Attack,
    Pass,
    Statistics,
    TogglePause
}

public enum AkalabethSurfaceOutcome
{
    Unrecognized,
    Moved,
    BlockedByMountain,
    TownShop,
    DungeonEntrance,
    Castle,
    Unavailable,
    Passed,
    Statistics,
    PauseChanged
}

public enum AkalabethSurfaceStep
{
    Command,
    TownShop,
    Statistics,
    Starved,
    Dead,
    RestartRequired,
    DungeonCommand,
    DungeonPause,
    DungeonStalled
}

public readonly record struct AkalabethSurfaceStatus(double Food, int HitPoints, int Gold);

/// <summary>Headless play on the surface and in the dungeon, with shared player and turn state.</summary>
public sealed class AkalabethSurface
{
    private readonly AkalabethPlayer player;
    private readonly ApplesoftRandom random;
    private readonly double luckyNumber;
    private readonly int difficulty;
    private readonly List<AkalabethMonsterEvent> monsterEvents = [];
    private AkalabethCharacterCreation? restart;
    private int nextMonster;

    internal AkalabethSurface(AkalabethOverworld world, AkalabethPlayer player, ApplesoftRandom random,
        string foodItemKey, double luckyNumber, int difficulty)
    {
        World = world;
        this.player = player;
        this.random = random;
        this.luckyNumber = luckyNumber;
        this.difficulty = difficulty;
        FoodItemKey = foodItemKey;
        player.SetRetailInventorySlots(foodItemKey);
        MonsterEvents = monsterEvents.AsReadOnly();
        Position = world.StartingTown;
        Step = CanRedraw() ? AkalabethSurfaceStep.Command : AkalabethSurfaceStep.RestartRequired;
    }

    public AkalabethOverworld World { get; }
    public string FoodItemKey { get; }
    public (int X, int Y) Position { get; private set; }
    public AkalabethRoll Attributes => player.Attributes;
    public IReadOnlyList<AkalabethShopOffer> Offers => player.Offers;
    public IReadOnlyDictionary<string, double> Inventory => player.Inventory;
    public AkalabethDungeon? Dungeon { get; private set; }
    public IReadOnlyList<AkalabethMonsterEvent> MonsterEvents { get; }
    public AkalabethSurfaceStep Step { get; private set; }
    public bool PauseEnabled { get; private set; }
    public AkalabethSurfaceStatus? Status { get; private set; }

    public AkalabethSurfaceOutcome TakeCommand(AkalabethSurfaceAction action)
    {
        if (Step != AkalabethSurfaceStep.Command)
        {
            throw new InvalidOperationException("The surface command prompt is inactive.");
        }

        return action switch
        {
            AkalabethSurfaceAction.North => Move(0, -1),
            AkalabethSurfaceAction.East => Move(1, 0),
            AkalabethSurfaceAction.West => Move(-1, 0),
            AkalabethSurfaceAction.South => Move(0, 1),
            AkalabethSurfaceAction.Enter => Enter(),
            AkalabethSurfaceAction.Attack => AkalabethSurfaceOutcome.Unavailable,
            AkalabethSurfaceAction.Pass => Pass(),
            AkalabethSurfaceAction.Statistics => OpenStatistics(),
            AkalabethSurfaceAction.TogglePause => TogglePause(),
            _ => AkalabethSurfaceOutcome.Unrecognized
        };
    }

    public AkalabethDungeonOutcome TakeDungeonCommand(AkalabethDungeonAction action)
    {
        if (Step != AkalabethSurfaceStep.DungeonCommand)
        {
            throw new InvalidOperationException("The dungeon command prompt is inactive.");
        }

        var dungeon = Dungeon!;
        AkalabethDungeonOutcome outcome;
        try
        {
            switch (action)
            {
                case AkalabethDungeonAction.Forward:
                    outcome = dungeon.Forward(Position);
                    break;
                case AkalabethDungeonAction.TurnRight:
                case AkalabethDungeonAction.TurnLeft:
                case AkalabethDungeonAction.TurnAround:
                    outcome = dungeon.Rotate(action);
                    break;
                case AkalabethDungeonAction.Climb:
                    outcome = dungeon.Climb(Position);
                    break;
                case AkalabethDungeonAction.Pass:
                    outcome = AkalabethDungeonOutcome.Passed;
                    break;
                case AkalabethDungeonAction.Statistics:
                    OpenStatistics();
                    return AkalabethDungeonOutcome.Statistics;
                case AkalabethDungeonAction.TogglePause:
                    TogglePause();
                    return AkalabethDungeonOutcome.PauseChanged;
                case AkalabethDungeonAction.Attack:
                    return AkalabethDungeonOutcome.Unavailable;
                default:
                    return AkalabethDungeonOutcome.Unrecognized;
            }
        }
        catch (OverflowException)
        {
            Step = AkalabethSurfaceStep.RestartRequired;
            return AkalabethDungeonOutcome.RestartRequired;
        }

        TakeTurn();
        return outcome;
    }

    public ShopPurchaseResult Buy(string itemKey)
    {
        ArgumentNullException.ThrowIfNull(itemKey);
        if (Step != AkalabethSurfaceStep.TownShop)
        {
            throw new InvalidOperationException("The town shop is closed.");
        }

        return player.Buy(itemKey);
    }

    /// <summary>Closes a display or resumes the current monster pass after a pause.</summary>
    public void CompleteInteraction()
    {
        if (Step == AkalabethSurfaceStep.DungeonPause)
        {
            ContinueMonsterTurn();
            return;
        }
        if (Step is not (AkalabethSurfaceStep.Statistics or AkalabethSurfaceStep.TownShop))
        {
            throw new InvalidOperationException("There is no interaction to complete.");
        }

        TakeTurn();
    }

    public AkalabethCharacterCreation Restart()
    {
        if (Step is not (AkalabethSurfaceStep.Starved or AkalabethSurfaceStep.Dead or AkalabethSurfaceStep.RestartRequired))
        {
            throw new InvalidOperationException("The session is still active.");
        }

        return restart ??= new(random);
    }

    private AkalabethSurfaceOutcome Move(int dx, int dy)
    {
        var destination = (X: Position.X + dx, Y: Position.Y + dy);
        var blocked = World[destination.X, destination.Y] == AkalabethOverworldTile.Mountain;
        if (!blocked)
        {
            Position = destination;
        }

        TakeTurn();
        return blocked ? AkalabethSurfaceOutcome.BlockedByMountain : AkalabethSurfaceOutcome.Moved;
    }

    private AkalabethSurfaceOutcome Enter() => World[Position.X, Position.Y] switch
    {
        AkalabethOverworldTile.Town => OpenTownShop(),
        AkalabethOverworldTile.Dungeon => OpenDungeon(),
        AkalabethOverworldTile.Castle => AkalabethSurfaceOutcome.Castle,
        _ => AkalabethSurfaceOutcome.Unrecognized
    };

    private AkalabethSurfaceOutcome OpenDungeon()
    {
        Dungeon ??= new(random, player, luckyNumber, difficulty);
        Dungeon.Enter(Position);
        TakeTurn();
        return AkalabethSurfaceOutcome.DungeonEntrance;
    }

    private AkalabethSurfaceOutcome OpenTownShop()
    {
        Step = AkalabethSurfaceStep.TownShop;
        return AkalabethSurfaceOutcome.TownShop;
    }

    private AkalabethSurfaceOutcome Pass()
    {
        TakeTurn();
        return AkalabethSurfaceOutcome.Passed;
    }

    private AkalabethSurfaceOutcome OpenStatistics()
    {
        Step = AkalabethSurfaceStep.Statistics;
        return AkalabethSurfaceOutcome.Statistics;
    }

    private AkalabethSurfaceOutcome TogglePause()
    {
        PauseEnabled = !PauseEnabled;
        return AkalabethSurfaceOutcome.PauseChanged;
    }

    private void TakeTurn()
    {
        var underground = Dungeon is { Depth: > 0 };
        monsterEvents.Clear();
        if (!player.ConsumeFood(FoodItemKey, underground))
        {
            Step = AkalabethSurfaceStep.Starved;
            return;
        }

        UpdateStatus();
        player.TruncateFood(FoodItemKey);
        if (Attributes.HitPoints <= 0)
        {
            Step = AkalabethSurfaceStep.Dead;
            return;
        }

        if (underground)
        {
            nextMonster = 0;
            ContinueMonsterTurn();
        }
        else
        {
            UpdateStatus();
            Step = CanRedraw() ? AkalabethSurfaceStep.Command : AkalabethSurfaceStep.RestartRequired;
        }
    }

    private void ContinueMonsterTurn()
    {
        try
        {
            while (nextMonster < AkalabethDungeon.MonsterTypes)
            {
                if (Dungeon!.ActMonster(nextMonster++) is not { } result)
                {
                    continue;
                }

                monsterEvents.Add(result);
                if (result.Action == AkalabethMonsterAction.TheftStalled)
                {
                    Step = AkalabethSurfaceStep.DungeonStalled;
                    return;
                }
                if (PauseEnabled)
                {
                    Step = AkalabethSurfaceStep.DungeonPause;
                    return;
                }
            }
        }
        catch (OverflowException)
        {
            Step = AkalabethSurfaceStep.RestartRequired;
            return;
        }

        if (Attributes.HitPoints <= 0)
        {
            Step = AkalabethSurfaceStep.Dead;
            return;
        }

        UpdateStatus();
        Step = AkalabethSurfaceStep.DungeonCommand;
    }

    private void UpdateStatus()
    {
        player.CapStatus();
        var food = Inventory[FoodItemKey];
        Status = new(food > 100 ? Math.Floor(food) : food, Attributes.HitPoints, Attributes.Gold);
    }

    private bool CanRedraw() => Position.X is > 0 and < (AkalabethOverworld.Size - 1) &&
                                Position.Y is > 0 and < (AkalabethOverworld.Size - 1);
}
