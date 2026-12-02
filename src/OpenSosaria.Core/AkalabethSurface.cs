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
    RestartRequired
}

public readonly record struct AkalabethSurfaceStatus(long Food, int HitPoints, int Gold);

/// <summary>Headless surface play through the town shop and handoffs to the castle and dungeon.</summary>
public sealed class AkalabethSurface
{
    private readonly AkalabethPlayer player;
    private readonly ApplesoftRandom random;
    private AkalabethCharacterCreation? restart;

    internal AkalabethSurface(AkalabethOverworld world, AkalabethPlayer player, ApplesoftRandom random, string foodItemKey)
    {
        World = world;
        this.player = player;
        this.random = random;
        FoodItemKey = foodItemKey;
        Position = world.StartingTown;
        Step = CanRedraw() ? AkalabethSurfaceStep.Command : AkalabethSurfaceStep.RestartRequired;
    }

    public AkalabethOverworld World { get; }
    public string FoodItemKey { get; }
    public (int X, int Y) Position { get; private set; }
    public AkalabethRoll Attributes => player.Attributes;
    public IReadOnlyList<AkalabethShopOffer> Offers => player.Offers;
    public IReadOnlyDictionary<string, long> Inventory => player.Inventory;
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

    public ShopPurchaseResult Buy(string itemKey)
    {
        ArgumentNullException.ThrowIfNull(itemKey);
        if (Step != AkalabethSurfaceStep.TownShop)
        {
            throw new InvalidOperationException("The town shop is closed.");
        }

        return player.Buy(itemKey);
    }

    /// <summary>Closes statistics or the town shop and takes the return turn.</summary>
    public void CompleteInteraction()
    {
        if (Step is not (AkalabethSurfaceStep.Statistics or AkalabethSurfaceStep.TownShop))
        {
            throw new InvalidOperationException("There is no surface interaction to complete.");
        }

        TakeTurn();
    }

    public AkalabethCharacterCreation Restart()
    {
        if (Step is not (AkalabethSurfaceStep.Starved or AkalabethSurfaceStep.Dead or AkalabethSurfaceStep.RestartRequired))
        {
            throw new InvalidOperationException("The surface session is still active.");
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
        AkalabethOverworldTile.Dungeon => AkalabethSurfaceOutcome.DungeonEntrance,
        AkalabethOverworldTile.Castle => AkalabethSurfaceOutcome.Castle,
        _ => AkalabethSurfaceOutcome.Unrecognized
    };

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
        if (!player.ConsumeSurfaceFood(FoodItemKey))
        {
            Step = AkalabethSurfaceStep.Starved;
            return;
        }

        // Both retail status updates give the same result for whole-unit surface rations.
        player.CapStatus();
        Status = new(Inventory[FoodItemKey], Attributes.HitPoints, Attributes.Gold);
        if (Attributes.HitPoints <= 0)
        {
            Step = AkalabethSurfaceStep.Dead;
            return;
        }

        Step = CanRedraw() ? AkalabethSurfaceStep.Command : AkalabethSurfaceStep.RestartRequired;
    }

    private bool CanRedraw() => Position.X is > 0 and < (AkalabethOverworld.Size - 1) &&
                                Position.Y is > 0 and < (AkalabethOverworld.Size - 1);
}
