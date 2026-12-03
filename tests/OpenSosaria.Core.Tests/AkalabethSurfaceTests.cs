using System.Buffers.Binary;
using System.Security.Cryptography;
using DungeonAction = OpenSosaria.Core.AkalabethDungeonAction;
using DungeonOutcome = OpenSosaria.Core.AkalabethDungeonOutcome;
using SurfaceAction = OpenSosaria.Core.AkalabethSurfaceAction;
using SurfaceOutcome = OpenSosaria.Core.AkalabethSurfaceOutcome;
using SurfaceStep = OpenSosaria.Core.AkalabethSurfaceStep;

namespace OpenSosaria.Core.Tests;

public sealed class AkalabethSurfaceTests
{
    private const string Food = "item/base/provisions";
    private const string Gear = "item/base/gear";
    private const ulong StartingRandomState = 0x805c899c9a;
    private static readonly RulesProfile Retail = RulesProfile.Resolve("akalabeth-apple2-retail", "akalabeth");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutdoorAttackLeavesThePromptAndPlayerUnchanged(bool buyFood)
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random, buyFood);
        var food = surface.Inventory[Food];
        var attributes = surface.Attributes;

        Assert.Equal(SurfaceOutcome.Unavailable, surface.TakeCommand(SurfaceAction.Attack));
        Assert.Equal(SurfaceStep.Command, surface.Step);
        Assert.Equal((5, 17), surface.Position);
        Assert.Equal(food, surface.Inventory[Food]);
        Assert.Equal(attributes, surface.Attributes);
        Assert.Null(surface.Status);
        Assert.Equal(StartingRandomState, random.State);
    }

    [Fact]
    public void MovementAndEntryMatchTheArchivedFirstDungeonPrompt()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random);
        Assert.Null(surface.Status);
        var step = 0;
        foreach (var (action, x, y) in DungeonRoute)
        {
            Assert.Equal(SurfaceOutcome.Moved, surface.TakeCommand(action));
            Assert.Equal((x, y), surface.Position);
            Assert.Equal(new AkalabethSurfaceStatus(9 - step++, 21, 10), surface.Status);
            Assert.Equal(StartingRandomState, random.State);
        }

        Assert.Equal(SurfaceOutcome.DungeonEntrance, surface.TakeCommand(SurfaceAction.Enter));
        var dungeon = Assert.IsType<AkalabethDungeon>(surface.Dungeon);
        Assert.Equal(SurfaceStep.DungeonCommand, surface.Step);
        Assert.Equal((1, 18), surface.Position);
        Assert.Equal(1, dungeon.Depth);
        Assert.Equal((1, 1), dungeon.Position);
        Assert.Equal((1, 0), dungeon.Facing);
        Assert.Equal(2.900000000372529, surface.Inventory[Food]);
        Assert.Equal(new AkalabethSurfaceStatus(2.900000000372529, 21, 10), surface.Status);
        Assert.Equal(0x7e4c3c8656UL, random.State);
        Assert.Empty(surface.MonsterEvents);

        Assert.Equal("2f2ccee396cf95ec363f11f227f38c56408bd0fff8e08a7721a3ec7e98139108",
            DungeonGridDigest(dungeon));
        Assert.Equal(10, dungeon.Monsters.Count);
        for (var type = 1; type <= 10; type++)
        {
            var expected = type switch
            {
                1 => new AkalabethDungeonMonster(1, (9, 1), 4, true),
                3 => new(3, (6, 1), 8, true),
                _ => new(type, (0, 0), type + 4, false)
            };
            Assert.Equal(expected, dungeon.Monsters[type - 1]);
        }
    }

    [Fact]
    public void ChestAndLadderRoundTripMatchRetail()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random);
        ReachDungeon(surface);
        surface.TakeCommand(SurfaceAction.Enter);
        foreach (var action in new[]
        {
            DungeonAction.TurnRight, DungeonAction.Forward, DungeonAction.Forward,
            DungeonAction.TurnLeft, DungeonAction.Forward, DungeonAction.Forward,
            DungeonAction.TurnRight, DungeonAction.Forward, DungeonAction.Forward
        })
        {
            surface.TakeDungeonCommand(action);
        }

        Assert.Equal(DungeonOutcome.OpenedChest, surface.TakeDungeonCommand(DungeonAction.Forward));
        Assert.Equal(14, surface.Attributes.Gold);
        Assert.Equal(new AkalabethChestReward(4, null), surface.Dungeon!.LastChestReward);
        Assert.Equal(0x80644e2682UL, random.State);
        Assert.Equal(DungeonOutcome.Moved, surface.TakeDungeonCommand(DungeonAction.Forward));

        Assert.Equal(DungeonOutcome.Descended, surface.TakeDungeonCommand(DungeonAction.Climb));
        var dungeon = surface.Dungeon!;
        Assert.Equal(2, dungeon.Depth);
        Assert.Equal((3, 7), dungeon.Position);
        Assert.Equal((0, 1), dungeon.Facing);
        Assert.Equal(8, dungeon[3, 7]);
        Assert.Equal(1.5, surface.Inventory[Food]);
        Assert.Equal(0x8014f9ccb2UL, random.State);
        Assert.Equal("daa7453d063fe871f346401dccb8981f94ee01d82a97cbce3787ac2c75cf5179",
            DungeonGridDigest(dungeon));

        Assert.Equal(DungeonOutcome.Ascended, surface.TakeDungeonCommand(DungeonAction.Climb));
        Assert.Equal(1, dungeon.Depth);
        Assert.Equal((3, 7), dungeon.Position);
        Assert.Equal((0, 1), dungeon.Facing);
        Assert.Equal(7, dungeon[3, 7]);
        Assert.Equal(1.2999999998137355, surface.Inventory[Food]);
        Assert.Equal(0x7e4c3c8656UL, random.State);
        Assert.Equal("2c1ba14111dc675be3de63eca2aa48a68631eb48d0c1bbb3f0a574c6c6aaa88f",
            DungeonGridDigest(dungeon));
    }

    [Fact]
    public void PauseResumesTheSameMonsterPassWithoutTakingAnotherTurn()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random);
        ReachDungeon(surface);
        surface.TakeCommand(SurfaceAction.TogglePause);
        surface.TakeCommand(SurfaceAction.Enter);
        surface.TakeDungeonCommand(DungeonAction.TurnRight);
        for (var step = 0; step < 6; step++)
        {
            surface.TakeDungeonCommand(DungeonAction.Forward);
        }
        surface.TakeDungeonCommand(DungeonAction.TurnLeft);
        surface.TakeDungeonCommand(DungeonAction.Forward);

        Assert.Equal(DungeonOutcome.Blocked, surface.TakeDungeonCommand(DungeonAction.Forward));
        Assert.Equal(SurfaceStep.DungeonPause, surface.Step);
        Assert.Equal(3, Assert.Single(surface.MonsterEvents).Type);
        Assert.Equal(1.7, surface.Inventory[Food], 8);
        Assert.Equal(0x80644e2682UL, random.State);
        Assert.Throws<InvalidOperationException>(() => surface.TakeDungeonCommand(DungeonAction.Pass));

        surface.CompleteInteraction();

        Assert.Equal(SurfaceStep.DungeonCommand, surface.Step);
        Assert.Equal(1.7, surface.Inventory[Food], 8);
        Assert.Equal(0x80644e2682UL, random.State);
    }

    [Fact]
    public void ClimbingOutSpendsOneSurfaceRationAndKeepsTheEntrance()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random);
        ReachDungeon(surface);
        surface.TakeCommand(SurfaceAction.Enter);
        Assert.Throws<InvalidOperationException>(() => surface.TakeCommand(SurfaceAction.Pass));

        Assert.Equal(DungeonOutcome.Exited, surface.TakeDungeonCommand(DungeonAction.Climb));

        Assert.Equal(SurfaceStep.Command, surface.Step);
        Assert.Equal((1, 18), surface.Position);
        Assert.Equal(0, surface.Dungeon!.Depth);
        Assert.Equal(1.9, surface.Inventory[Food], 8);
        Assert.Equal(0x7e4c3c8656UL, random.State);
        Assert.Throws<InvalidOperationException>(() => surface.TakeDungeonCommand(DungeonAction.Pass));
    }

    [Fact]
    public void EnteringWithZeroFoodGeneratesTheFloorButSkipsItsMonsterTurn()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random, foodLot: 7);
        ReachDungeon(surface);

        Assert.Equal(SurfaceOutcome.DungeonEntrance, surface.TakeCommand(SurfaceAction.Enter));

        Assert.Equal(SurfaceStep.Starved, surface.Step);
        Assert.Equal(0, surface.Attributes.HitPoints);
        Assert.Equal((9, 2), surface.Dungeon!.Monsters[0].Position);
        Assert.Equal((7, 1), surface.Dungeon.Monsters[2].Position);
        Assert.Equal(0x7e4c3c8656UL, random.State);
        Assert.Equal(AkalabethCreationStep.LuckyNumber, surface.Restart().Step);
    }

    [Fact]
    public void InvalidClimbAndStatisticsUseDungeonTurns()
    {
        var surface = StartSurface(new());
        ReachDungeon(surface);
        surface.TakeCommand(SurfaceAction.Enter);

        Assert.Equal(DungeonOutcome.Moved, surface.TakeDungeonCommand(DungeonAction.Forward));
        Assert.Equal((2, 1), surface.Dungeon!.Position);
        Assert.Equal(DungeonOutcome.Unrecognized, surface.TakeDungeonCommand(DungeonAction.Climb));
        Assert.Equal(2.7, surface.Inventory[Food], 8);
        Assert.Equal(DungeonOutcome.Statistics, surface.TakeDungeonCommand(DungeonAction.Statistics));
        Assert.Equal(2.7, surface.Inventory[Food], 8);

        surface.CompleteInteraction();

        Assert.Equal(SurfaceStep.DungeonCommand, surface.Step);
        Assert.Equal(2.6, surface.Inventory[Food], 8);
    }

    [Fact]
    public void ABlockedMoveConsumesFoodAndRefreshesTheStrip()
    {
        var surface = StartSurface(new ApplesoftRandom());

        Assert.Equal(SurfaceOutcome.BlockedByMountain, surface.TakeCommand(SurfaceAction.North));
        Assert.Equal((5, 17), surface.Position);
        Assert.Equal(9, surface.Inventory[Food]);
        Assert.Equal(new AkalabethSurfaceStatus(9, 21, 10), surface.Status);
    }

    [Fact]
    public void InvalidEntryPauseAndAttackLeaveThePreviousStatusInPlace()
    {
        var surface = StartSurface(new ApplesoftRandom());
        Assert.Equal(SurfaceOutcome.Moved, surface.TakeCommand(SurfaceAction.East));
        Assert.Equal((6, 17), surface.Position);
        var status = surface.Status;

        Assert.Equal(SurfaceOutcome.Unrecognized, surface.TakeCommand(SurfaceAction.Enter));
        Assert.Equal(SurfaceOutcome.Unrecognized, surface.TakeCommand(SurfaceAction.Unknown));
        Assert.Equal(SurfaceOutcome.PauseChanged, surface.TakeCommand(SurfaceAction.TogglePause));
        Assert.True(surface.PauseEnabled);
        Assert.Equal(SurfaceOutcome.PauseChanged, surface.TakeCommand(SurfaceAction.TogglePause));
        Assert.False(surface.PauseEnabled);
        Assert.Equal(SurfaceOutcome.Unavailable, surface.TakeCommand(SurfaceAction.Attack));
        Assert.Equal(9, surface.Inventory[Food]);
        Assert.Equal(status, surface.Status);
    }

    [Fact]
    public void EnteringTheCastleOpensTheNamePromptBeforeTakingATurn()
    {
        var surface = StartSurface(new ApplesoftRandom());
        surface.TakeCommand(SurfaceAction.East);
        surface.TakeCommand(SurfaceAction.East);
        surface.TakeCommand(SurfaceAction.South);

        Assert.Equal((7, 18), surface.Position);
        Assert.Equal(SurfaceOutcome.Castle, surface.TakeCommand(SurfaceAction.Enter));
        Assert.Equal(SurfaceStep.CastleName, surface.Step);
        Assert.Equal(7, surface.Inventory[Food]);
        Assert.Throws<InvalidOperationException>(() => surface.TakeCommand(SurfaceAction.Pass));
        Assert.Throws<InvalidOperationException>(surface.CompleteInteraction);
        Assert.Throws<InvalidOperationException>(() => surface.AnswerCastleOffer(accept: true));
    }

    [Fact]
    public void TownUsesCurrentInventoryAndSpendsATurnOnQuit()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random);

        Assert.Equal(SurfaceOutcome.TownShop, surface.TakeCommand(SurfaceAction.Enter));
        Assert.Equal(SurfaceStep.TownShop, surface.Step);
        Assert.Equal(10, surface.Inventory[Food]);
        Assert.Equal(ShopPurchaseResult.UnknownItem, surface.Buy("item/base/missing"));
        Assert.Equal(ShopPurchaseResult.Purchased, surface.Buy(Food));
        Assert.Equal(20, surface.Inventory[Food]);
        Assert.Null(surface.Status);
        surface.CompleteInteraction();

        Assert.Equal(SurfaceStep.Command, surface.Step);
        Assert.Equal(19, surface.Inventory[Food]);
        Assert.Equal(new AkalabethSurfaceStatus(19, 21, 9), surface.Status);
        Assert.Equal(StartingRandomState, random.State);
    }

    [Fact]
    public void StatisticsOnlySpendsATurnWhenDismissed()
    {
        var surface = StartSurface(new ApplesoftRandom());

        Assert.Equal(SurfaceOutcome.Statistics, surface.TakeCommand(SurfaceAction.Statistics));
        Assert.Equal(SurfaceStep.Statistics, surface.Step);
        Assert.Equal(10, surface.Inventory[Food]);
        Assert.Throws<InvalidOperationException>(() => surface.TakeCommand(SurfaceAction.Attack));
        Assert.Throws<InvalidOperationException>(() => surface.Buy(Food));
        surface.CompleteInteraction();

        Assert.Equal(SurfaceStep.Command, surface.Step);
        Assert.Equal(9, surface.Inventory[Food]);
        Assert.Equal(new AkalabethSurfaceStatus(9, 21, 10), surface.Status);
        Assert.Throws<InvalidOperationException>(surface.CompleteInteraction);
    }

    [Fact]
    public void ZeroFoodSurvivesUntilTheNextTurnAndDeathCanRestartCharacterCreation()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random, foodLot: 1);

        Assert.Equal(SurfaceOutcome.Passed, surface.TakeCommand(SurfaceAction.Pass));
        Assert.Equal(SurfaceStep.Command, surface.Step);
        Assert.Equal(0, surface.Inventory[Food]);
        Assert.Equal(new AkalabethSurfaceStatus(0, 21, 10), surface.Status);
        Assert.Equal(SurfaceOutcome.Unavailable, surface.TakeCommand(SurfaceAction.Attack));
        surface.TakeCommand(SurfaceAction.Pass);

        Assert.Equal(SurfaceStep.Starved, surface.Step);
        Assert.Equal(-1, surface.Inventory[Food]);
        Assert.Equal(0, surface.Attributes.HitPoints);
        Assert.Equal(new AkalabethSurfaceStatus(0, 21, 10), surface.Status);
        Assert.Throws<InvalidOperationException>(() => surface.TakeCommand(SurfaceAction.Pass));
        Assert.Equal(AkalabethCreationStep.LuckyNumber, surface.Restart().Step);
        Assert.Equal(StartingRandomState, random.State);
    }

    [Fact]
    public void AReturnTurnCapsAllInventoryCounters()
    {
        var surface = StartSurface(new ApplesoftRandom(), foodLot: 12_000);
        surface.TakeCommand(SurfaceAction.Enter);
        Assert.Equal(ShopPurchaseResult.Purchased, surface.Buy(Gear));
        Assert.Equal(15_000, surface.Inventory[Gear]);
        surface.CompleteInteraction();

        Assert.Equal(9999, surface.Inventory[Food]);
        Assert.Equal(9999, surface.Inventory[Gear]);
        Assert.Equal(new AkalabethSurfaceStatus(9999, 21, 9), surface.Status);
    }

    private static readonly (SurfaceAction Action, int X, int Y)[] DungeonRoute =
    [
        (SurfaceAction.West, 4, 17),
        (SurfaceAction.West, 3, 17),
        (SurfaceAction.North, 3, 16),
        (SurfaceAction.West, 2, 16),
        (SurfaceAction.West, 1, 16),
        (SurfaceAction.South, 1, 17),
        (SurfaceAction.South, 1, 18)
    ];

    private static void ReachDungeon(AkalabethSurface surface)
    {
        foreach (var (action, _, _) in DungeonRoute)
        {
            surface.TakeCommand(action);
        }
    }

    private static string DungeonGridDigest(AkalabethDungeon dungeon)
    {
        var tileBytes = new byte[dungeon.Tiles.Length * sizeof(short)];
        for (var index = 0; index < dungeon.Tiles.Length; index++)
        {
            BinaryPrimitives.WriteInt16BigEndian(tileBytes.AsSpan(index * sizeof(short)), dungeon.Tiles[index]);
        }
        return Convert.ToHexStringLower(SHA256.HashData(tileBytes));
    }

    private static AkalabethSurface StartSurface(ApplesoftRandom random, bool buyFood = true, int foodLot = 10)
    {
        var creation = Retail.CreateCharacterCreation(random);
        Assert.True(creation.SubmitNumber("42"));
        Assert.True(creation.SubmitNumber("1"));
        creation.ReviewRoll(accept: true);
        Assert.True(creation.SelectClass(AkalabethClass.Fighter));

        var shop = Retail.CreateOpeningShop(creation, [new(Food, 1, foodLot), new(Gear, 1, 15_000)]);
        Assert.Throws<InvalidOperationException>(() => shop.StartSurface(Food));
        if (buyFood)
        {
            Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(Food));
        }
        shop.Leave();

        var surface = shop.StartSurface(Food);
        Assert.Same(surface, shop.StartSurface(Food));
        Assert.Same(surface.World, shop.EnterOverworld());
        Assert.Throws<InvalidOperationException>(() => shop.StartSurface(Gear));
        return surface;
    }
}
