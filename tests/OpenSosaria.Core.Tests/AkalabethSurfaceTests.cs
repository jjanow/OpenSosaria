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
    public void MovementMatchesTheArchivedApproachToTheDungeon()
    {
        var random = new ApplesoftRandom();
        var surface = StartSurface(random);
        var route = new (SurfaceAction Action, int X, int Y)[]
        {
            (SurfaceAction.West, 4, 17),
            (SurfaceAction.West, 3, 17),
            (SurfaceAction.North, 3, 16),
            (SurfaceAction.West, 2, 16),
            (SurfaceAction.West, 1, 16),
            (SurfaceAction.South, 1, 17),
            (SurfaceAction.South, 1, 18)
        };

        Assert.Null(surface.Status);
        for (var step = 0; step < route.Length; step++)
        {
            var (action, x, y) = route[step];
            Assert.Equal(SurfaceOutcome.Moved, surface.TakeCommand(action));
            Assert.Equal((x, y), surface.Position);
            Assert.Equal(new AkalabethSurfaceStatus(9 - step, 21, 10), surface.Status);
            Assert.Equal(StartingRandomState, random.State);
        }

        Assert.Equal(SurfaceOutcome.DungeonEntrance, surface.TakeCommand(SurfaceAction.Enter));
        Assert.Equal(3, surface.Inventory[Food]);
        Assert.Equal(StartingRandomState, random.State);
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
    public void AVisitHandsOffToTheCastleBeforeTakingATurn()
    {
        var surface = StartSurface(new ApplesoftRandom());
        surface.TakeCommand(SurfaceAction.East);
        surface.TakeCommand(SurfaceAction.East);
        surface.TakeCommand(SurfaceAction.South);

        Assert.Equal((7, 18), surface.Position);
        Assert.Equal(SurfaceOutcome.Castle, surface.TakeCommand(SurfaceAction.Enter));
        Assert.Equal(7, surface.Inventory[Food]);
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
