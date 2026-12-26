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
    DungeonStalled,
    DungeonWeapon,
    DungeonAxeMode,
    DungeonAmuletEffect,
    DungeonAttackPause,
    CastleName,
    CastleOffer,
    CastleDismissal,
    CastleFirstQuest,
    CastleReminder,
    CastleNextQuest,
    CastleKnighthood
}

public readonly record struct AkalabethSurfaceStatus(double Food, double HitPoints, int Gold);

/// <summary>Headless play on the surface and in the dungeon, with shared player and turn state.</summary>
public sealed class AkalabethSurface
{
    private readonly AkalabethPlayer player;
    private readonly ApplesoftRandom random;
    private readonly AkalabethCreationRules creationRules;
    private readonly AkalabethOptions options;
    private readonly double luckyNumber;
    private readonly List<AkalabethMonsterEvent> monsterEvents = [];
    private AkalabethCharacterCreation? restart;
    private int nextMonster;

    internal AkalabethSurface(AkalabethOverworld world, AkalabethPlayer player, ApplesoftRandom random,
        AkalabethCreationRules creationRules, AkalabethOptions options, string foodItemKey, double luckyNumber, int difficulty)
    {
        World = world;
        this.player = player;
        this.random = random;
        this.creationRules = creationRules;
        this.options = options;
        this.luckyNumber = luckyNumber;
        Difficulty = difficulty;
        FoodItemKey = foodItemKey;
        player.SetRetailInventorySlots(foodItemKey);
        MonsterEvents = monsterEvents.AsReadOnly();
        Position = world.StartingTown;
        Step = CanRedraw() ? AkalabethSurfaceStep.Command : AkalabethSurfaceStep.RestartRequired;
    }

    /// <summary>Whether the whole game can be kept now: at a command prompt, outdoors or in a dungeon.</summary>
    public bool CanSave => Step is AkalabethSurfaceStep.Command or AkalabethSurfaceStep.DungeonCommand;

    /// <summary>The whole game. Reading it changes nothing.</summary>
    public AkalabethSave ToSave()
    {
        if (!CanSave)
            throw new InvalidOperationException("The game cannot be saved now.");
        var roll = Attributes;
        return new()
        {
            Random = random.State, LuckyNumber = luckyNumber, Difficulty = Difficulty,
            PlaybookDifficultyScaling = options.PlaybookDifficultyScaling, KillOnlyExitHitPoints = options.KillOnlyExitHitPoints,
            RepeatableLuckyNumberZero = options.RepeatableLuckyNumberZero,
            World = [.. World.Tiles.ToArray().Select(tile => (byte)tile)], TownX = World.StartingTown.X, TownY = World.StartingTown.Y,
            X = Position.X, Y = Position.Y, PauseEnabled = PauseEnabled,
            Status = Status is { } status ? [status.Food, status.HitPoints, status.Gold] : null,
            Class = player.Class, Attributes = [roll.HitPoints, roll.Strength, roll.Dexterity, roll.Stamina, roll.Wisdom, roll.Gold],
            Name = PlayerName, QuestTask = QuestTask, Inventory = new(Inventory), UnlistedInventory = player.UnlistedInventory,
            Dungeon = Dungeon?.ToSave()
        };
    }

    /// <summary>Goes on with a saved game, at the prompt where it was saved.</summary>
    /// <exception cref="InvalidDataException">The saved game is damaged or belongs to another module.</exception>
    internal static AkalabethSurface Restore(AkalabethSave save, AkalabethCharacterCreation creation, IEnumerable<AkalabethShopOffer> offers, string foodItemKey)
    {
        var player = new AkalabethPlayer(creation.Class!.Value, creation.Roll!.Value, offers);
        player.Restore(save);
        var surface = new AkalabethSurface(AkalabethOverworld.Restore(save.World, (save.TownX, save.TownY)), player, creation.Random, creation.Rules,
            creation.Options, foodItemKey, save.LuckyNumber, save.Difficulty) { Position = (save.X, save.Y), PauseEnabled = save.PauseEnabled };
        if (!surface.CanRedraw() || save.Status is { Length: not 3 })
            throw new InvalidDataException("The saved game is damaged.");
        if (save.Status is { } status)
            surface.Status = new(status[0], status[1], (int)status[2]);
        if (save.Dungeon is { } floor)
        {
            surface.Dungeon = new(creation.Random, player, save.LuckyNumber, save.Difficulty, creation.Options);
            surface.Dungeon.Restore(floor);
        }
        surface.Step = surface.Dungeon is { Depth: > 0 } ? AkalabethSurfaceStep.DungeonCommand : AkalabethSurfaceStep.Command;
        return surface;
    }

    public AkalabethOverworld World { get; }
    public string FoodItemKey { get; }
    /// <summary>What the world was made from.</summary>
    internal string WorldName => FormattableString.Invariant($"{luckyNumber}/{Difficulty}");
    public (int X, int Y) Position { get; private set; }
    public AkalabethRoll Attributes => player.Attributes;
    public string PlayerName => player.Name;
    /// <summary>The retail monster slot. Positive is active, negative is completed, and zero has no target.</summary>
    public int QuestTask => player.QuestTask;
    public int Difficulty { get; }
    public int? SuggestedDifficulty => Step == AkalabethSurfaceStep.CastleKnighthood ? Difficulty + 1 : null;
    public IReadOnlyList<AkalabethShopOffer> Offers => player.Offers;
    public IReadOnlyDictionary<string, double> Inventory => player.Inventory;
    public AkalabethDungeon? Dungeon { get; private set; }
    public IReadOnlyList<AkalabethMonsterEvent> MonsterEvents { get; }
    public AkalabethAttackResult? LastAttack { get; private set; }
    public bool LastAmuletChargeSpent { get; private set; }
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
                    LastAttack = null;
                    LastAmuletChargeSpent = false;
                    Step = AkalabethSurfaceStep.DungeonWeapon;
                    return AkalabethDungeonOutcome.Attack;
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

    /// <summary>Submits a weapon at the attack prompt. Unbound retail keys select Hands.</summary>
    public AkalabethWeaponResult ChooseWeapon(AkalabethWeapon weapon)
    {
        if (Step != AkalabethSurfaceStep.DungeonWeapon)
        {
            throw new InvalidOperationException("The weapon prompt is inactive.");
        }
        if (weapon is < AkalabethWeapon.Hands or > AkalabethWeapon.Amulet)
        {
            throw new ArgumentOutOfRangeException(nameof(weapon));
        }
        if (weapon != AkalabethWeapon.Hands && player.GetSlot((int)weapon) < 1)
        {
            return AkalabethWeaponResult.NotOwned;
        }
        if (player.Class == AkalabethClass.Mage && weapon is AkalabethWeapon.Rapier or AkalabethWeapon.Bow)
        {
            return AkalabethWeaponResult.ClassRestricted;
        }

        if (weapon == AkalabethWeapon.Axe)
        {
            Step = AkalabethSurfaceStep.DungeonAxeMode;
        }
        else if (weapon == AkalabethWeapon.Amulet && player.Class == AkalabethClass.Mage)
        {
            Step = AkalabethSurfaceStep.DungeonAmuletEffect;
        }
        else
        {
            ResolveAttack(weapon);
        }
        return AkalabethWeaponResult.Accepted;
    }

    public void ChooseAxeMode(bool throwAxe)
    {
        if (Step != AkalabethSurfaceStep.DungeonAxeMode)
        {
            throw new InvalidOperationException("The axe prompt is inactive.");
        }

        ResolveAttack(AkalabethWeapon.Axe, throwAxe);
    }

    /// <summary>Pass null for a key that does not select one of the Mage's four effects.</summary>
    public bool ChooseAmuletEffect(AkalabethAmuletEffect? effect)
    {
        if (Step != AkalabethSurfaceStep.DungeonAmuletEffect)
        {
            throw new InvalidOperationException("The amulet prompt is inactive.");
        }
        if (effect is null or < AkalabethAmuletEffect.UpLadder or > AkalabethAmuletEffect.Transformation)
        {
            return false;
        }

        ResolveAttack(AkalabethWeapon.Amulet, effect: effect.Value);
        return true;
    }

    private void ResolveAttack(AkalabethWeapon weapon, bool throwAxe = false,
        AkalabethAmuletEffect effect = AkalabethAmuletEffect.UpLadder)
    {
        AkalabethAttackResult result;
        try
        {
            result = weapon == AkalabethWeapon.Amulet
                ? Dungeon!.UseAmulet(effect)
                : Dungeon!.UseWeapon(weapon, throwAxe);
        }
        catch (OverflowException)
        {
            Step = AkalabethSurfaceStep.RestartRequired;
            return;
        }

        LastAttack = result;
        LastAmuletChargeSpent = weapon == AkalabethWeapon.Amulet && Dungeon!.LastAmuletChargeSpent;
        if (result is { Outcome: AkalabethAttackOutcome.Killed, TargetType: int target } && player.QuestTask == target)
        {
            player.QuestTask = -target;
        }
        if (PauseEnabled && result.Outcome is AkalabethAttackOutcome.Missed or AkalabethAttackOutcome.Hit or AkalabethAttackOutcome.Killed)
        {
            Step = AkalabethSurfaceStep.DungeonAttackPause;
            return;
        }

        TakeTurn();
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

    /// <summary>Submits the castle name field, including an empty name.</summary>
    public void SubmitCastleName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (Step != AkalabethSurfaceStep.CastleName)
        {
            throw new InvalidOperationException("The castle name prompt is inactive.");
        }

        player.Name = name;
        Step = AkalabethSurfaceStep.CastleOffer;
    }

    /// <summary>Answers the adventure offer. Only the affirmative action accepts it.</summary>
    public void AnswerCastleOffer(bool accept)
    {
        if (Step != AkalabethSurfaceStep.CastleOffer)
        {
            throw new InvalidOperationException("The castle offer is inactive.");
        }
        if (!accept)
        {
            player.Name = "";
            Step = AkalabethSurfaceStep.CastleDismissal;
            return;
        }

        var wisdomThird = ApplesoftNumericInput.TruncateWorking(Attributes.Wisdom / 3);
        player.QuestTask = (int)Math.Min(Math.Floor(wisdomThird), AkalabethDungeon.MonsterTypes);
        Step = AkalabethSurfaceStep.CastleFirstQuest;
    }

    /// <summary>Closes a display or acknowledges a castle, player attack or monster prompt.</summary>
    public void CompleteInteraction()
    {
        switch (Step)
        {
            case AkalabethSurfaceStep.DungeonPause:
                ContinueMonsterTurn();
                return;
            case AkalabethSurfaceStep.CastleFirstQuest:
            case AkalabethSurfaceStep.CastleNextQuest:
            case AkalabethSurfaceStep.CastleKnighthood:
                player.ApplyCastleReward();
                break;
            case AkalabethSurfaceStep.Statistics:
            case AkalabethSurfaceStep.TownShop:
            case AkalabethSurfaceStep.DungeonAttackPause:
            case AkalabethSurfaceStep.CastleDismissal:
            case AkalabethSurfaceStep.CastleReminder:
                break;
            default:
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

        return restart ??= new(random, creationRules, options);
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
        AkalabethOverworldTile.Castle => OpenCastle(),
        _ => AkalabethSurfaceOutcome.Unrecognized
    };

    private AkalabethSurfaceOutcome OpenDungeon()
    {
        Dungeon ??= new(random, player, luckyNumber, Difficulty, options);
        Dungeon.Enter(Position);
        TakeTurn();
        return AkalabethSurfaceOutcome.DungeonEntrance;
    }

    private AkalabethSurfaceOutcome OpenTownShop()
    {
        Step = AkalabethSurfaceStep.TownShop;
        return AkalabethSurfaceOutcome.TownShop;
    }

    private AkalabethSurfaceOutcome OpenCastle()
    {
        if (PlayerName.Length == 0)
        {
            Step = AkalabethSurfaceStep.CastleName;
        }
        else if (QuestTask > 0)
        {
            Step = AkalabethSurfaceStep.CastleReminder;
        }
        else if (QuestTask == -AkalabethDungeon.MonsterTypes)
        {
            Step = AkalabethSurfaceStep.CastleKnighthood;
        }
        else
        {
            player.QuestTask = 1 - QuestTask;
            Step = AkalabethSurfaceStep.CastleNextQuest;
        }

        return AkalabethSurfaceOutcome.Castle;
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
