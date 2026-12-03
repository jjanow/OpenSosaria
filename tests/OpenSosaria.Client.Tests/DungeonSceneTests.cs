using System.Reflection;
using OpenSosaria.Core;
using DungeonAction = OpenSosaria.Core.AkalabethDungeonAction;
using Step = OpenSosaria.Core.AkalabethSurfaceStep;
using SurfaceAction = OpenSosaria.Core.AkalabethSurfaceAction;

namespace OpenSosaria.Client.Tests;

public sealed class DungeonSceneTests
{
    [Fact]
    public void SceneChangesAtCommandPromptsAfterTurningOpeningChestAndClimbing()
    {
        var surface = EnterDungeon(new());
        var entry = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, null));
        Assert.Equal((1, 1), entry.Position);
        Assert.Equal((1, 0), entry.Facing);
        Assert.Equal(8, entry[1, 1]);

        surface.TakeDungeonCommand(DungeonAction.TurnRight);
        var turned = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, entry));
        Assert.Equal((0, 1), turned.Facing);
        Assert.Equal((1, 0), entry.Facing);

        foreach (var action in new[]
        {
            DungeonAction.Forward, DungeonAction.Forward, DungeonAction.TurnLeft,
            DungeonAction.Forward, DungeonAction.Forward, DungeonAction.TurnRight,
            DungeonAction.Forward, DungeonAction.Forward
        })
        {
            surface.TakeDungeonCommand(action);
        }

        var chestAhead = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, turned));
        surface.TakeDungeonCommand(DungeonAction.Forward);
        var opened = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, chestAhead));
        Assert.Equal((3, 6), opened.Position);
        Assert.Equal(5, chestAhead[3, 6]);
        Assert.Equal(0, opened[3, 6]);

        surface.TakeDungeonCommand(DungeonAction.Forward);
        surface.TakeDungeonCommand(DungeonAction.Climb);
        var below = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, opened));
        Assert.Equal(2, below.Depth);
        Assert.Equal((3, 7), below.Position);
        Assert.Equal(8, below[3, 7]);

        surface.TakeDungeonCommand(DungeonAction.Climb);
        var above = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, below));
        Assert.Equal(1, above.Depth);
        Assert.Equal(7, above[3, 7]);
    }

    [Fact]
    public void KilledCreatureStaysInSceneUntilBothCombatPausesFinish()
    {
        var random = new ApplesoftRandom();
        var surface = EnterDungeon(random);
        var dungeon = surface.Dungeon!;
        PrepareAdjacentCreatures(dungeon, random);
        var beforeAttack = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, null));
        Assert.Equal(10, beforeAttack[2, 1]);

        surface.TakeDungeonCommand(DungeonAction.TogglePause);
        surface.TakeDungeonCommand(DungeonAction.Attack);
        Assert.Equal(Step.DungeonWeapon, surface.Step);
        Assert.Same(beforeAttack, DungeonView.AfterInput(surface, beforeAttack));

        surface.ChooseWeapon(AkalabethWeapon.Hands);
        Assert.Equal(Step.DungeonAttackPause, surface.Step);
        Assert.Equal(AkalabethAttackOutcome.Killed, surface.LastAttack?.Outcome);
        Assert.Equal(0, dungeon[2, 1]);
        Assert.Same(beforeAttack, DungeonView.AfterInput(surface, beforeAttack));
        Assert.Equal(10, beforeAttack[2, 1]);

        surface.CompleteInteraction();
        Assert.Equal(Step.DungeonPause, surface.Step);
        Assert.Equal(3, Assert.Single(surface.MonsterEvents).Type);
        Assert.Same(beforeAttack, DungeonView.AfterInput(surface, beforeAttack));

        surface.CompleteInteraction();
        Assert.Equal(Step.DungeonCommand, surface.Step);
        var afterTurn = Assert.IsType<DungeonView.Scene>(DungeonView.AfterInput(surface, beforeAttack));
        Assert.Equal(0, afterTurn[2, 1]);
        Assert.Equal(10, beforeAttack[2, 1]);

        surface.TakeDungeonCommand(DungeonAction.Climb);
        Assert.Equal(Step.Command, surface.Step);
        Assert.Null(DungeonView.AfterInput(surface, afterTurn));
    }

    private static AkalabethSurface EnterDungeon(ApplesoftRandom random)
    {
        const string food = "item/base/food";
        var profile = RulesProfile.Resolve("akalabeth-apple2-retail", "akalabeth");
        var creation = profile.CreateCharacterCreation(random);
        creation.SubmitNumber("42");
        creation.SubmitNumber("1");
        creation.ReviewRoll(accept: true);
        creation.SelectClass(AkalabethClass.Fighter);
        var shop = profile.CreateOpeningShop(creation, [new(food, 1, 10)]);
        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(food));
        shop.Leave();

        var surface = shop.StartSurface(food);
        foreach (var action in new[]
        {
            SurfaceAction.West, SurfaceAction.West, SurfaceAction.North, SurfaceAction.West,
            SurfaceAction.West, SurfaceAction.South, SurfaceAction.South, SurfaceAction.Enter
        })
        {
            surface.TakeCommand(action);
        }

        Assert.Equal(Step.DungeonCommand, surface.Step);
        return surface;
    }

    private static void PrepareAdjacentCreatures(AkalabethDungeon dungeon, ApplesoftRandom random)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var tiles = (short[])typeof(AkalabethDungeon).GetField("tiles", fields)!.GetValue(dungeon)!;
        var monsters = (AkalabethDungeonMonster[])typeof(AkalabethDungeon).GetField("monsters", fields)!.GetValue(dungeon)!;
        foreach (var monster in monsters.Where(monster => monster.Active))
        {
            var (x, y) = monster.Position;
            tiles[y * AkalabethDungeon.Size + x] %= 10;
        }

        monsters[0] = new(1, (2, 1), 4, true);
        monsters[2] = new(3, (1, 2), 12, true);
        tiles[AkalabethDungeon.Size + 2] = 10;
        tiles[2 * AkalabethDungeon.Size + 1] = 30;
        typeof(ApplesoftRandom).GetProperty(nameof(ApplesoftRandom.State))!.SetValue(random, 0x80644e2682UL);
    }
}
