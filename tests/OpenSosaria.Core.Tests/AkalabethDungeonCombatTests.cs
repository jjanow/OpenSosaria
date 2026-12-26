using System.Globalization;
using System.Reflection;
using Action = OpenSosaria.Core.AkalabethDungeonAction;
using Effect = OpenSosaria.Core.AkalabethAmuletEffect;
using Outcome = OpenSosaria.Core.AkalabethAttackOutcome;
using Step = OpenSosaria.Core.AkalabethSurfaceStep;
using Weapon = OpenSosaria.Core.AkalabethWeapon;
using WeaponResult = OpenSosaria.Core.AkalabethWeaponResult;

namespace OpenSosaria.Core.Tests;

public sealed class AkalabethDungeonCombatTests
{
    private static readonly AkalabethCreationRules CreationRules = new(1, 10, 21, 4);
    private static readonly string[] ItemKeys = Enumerable.Range(0, 6).Select(slot => $"item/base/slot-{slot}").ToArray();
    private static readonly AkalabethRoll ArchivedAttributes = new(21, 23, 15, 4, 12, 10);
    private const ulong ArchivedRandom = 0x7e4c3c8656;
    private const ulong HitSeed = 0x80644e2682;
    private const ulong AfterHit = 0x801afad2db;
    private const ulong AfterFirstDraw = 0x7e1aa14e86;
    private const ulong ChargeSeed = 0x80369d6c91;
    private const ulong EqualitySeed = 0x8034c58216;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArchivedEmptyAttackDrawsOnceAndTakesOneTurn(bool pause)
    {
        var (surface, _, random) = EnterDungeon();
        StartAttack(surface, pause);
        Assert.Equal(ArchivedRandom, random.State);
        foreach (var weapon in new[] { Weapon.Rapier, Weapon.Axe, Weapon.Shield, Weapon.Bow, Weapon.Amulet })
        {
            Assert.Equal(WeaponResult.NotOwned, surface.ChooseWeapon(weapon));
        }
        Assert.Equal(Step.DungeonWeapon, surface.Step);
        Assert.Equal(2.9, Food(surface), 8);
        Assert.Equal(ArchivedRandom, random.State);
        Assert.Null(surface.LastAttack);

        Assert.Equal(WeaponResult.Accepted, surface.ChooseWeapon(Weapon.Hands));

        Assert.Equal(new AkalabethAttackResult(Outcome.Missed), surface.LastAttack);
        Assert.Equal(ChargeSeed, random.State);
        if (pause)
        {
            Assert.Equal(Step.DungeonAttackPause, surface.Step);
            Assert.Equal(2.9, Food(surface), 8);
            surface.CompleteInteraction();
        }
        Assert.Equal(Step.DungeonCommand, surface.Step);
        Assert.Equal(2.8, Food(surface), 8);
        Assert.Equal(ChargeSeed, random.State);
    }

    [Fact]
    public void MageChecksOwnershipBeforeClassAndCanRetryWithoutTakingATurn()
    {
        var (surface, _, random) = EnterDungeon(AkalabethClass.Mage, Weapon.Bow);
        StartAttack(surface);

        Assert.Equal(WeaponResult.NotOwned, surface.ChooseWeapon(Weapon.Rapier));
        Assert.Equal(WeaponResult.ClassRestricted, surface.ChooseWeapon(Weapon.Bow));
        Assert.Equal(2.9, Food(surface), 8);
        Assert.Equal(ArchivedRandom, random.State);
        Assert.Equal(Step.DungeonWeapon, surface.Step);
        Assert.Throws<InvalidOperationException>(surface.CompleteInteraction);
    }

    [Theory]
    [InlineData(Weapon.Hands, 1, 4, 0, 23, -1, 2, 0, true)]
    [InlineData(Weapon.Shield, 3, 12, 0, 23, 6, 0, 1, true)]
    [InlineData(Weapon.Rapier, 3, 20, 0, 23, 9, 0, 1, true)]
    [InlineData(Weapon.Rapier, 3, 12, 5, 26, 0, 4, 1, true)]
    [InlineData(Weapon.Hands, 3, 12, 0, 60, 0, 4, 1, true)]
    [InlineData(Weapon.Hands, 3, 12, 0, 23, 7, 0, 1, false)]
    public void HitsStoreIntegerDamageAndBankHpBeforeTheTurn(Weapon weapon, int type, int oldHp, int terrain,
        int strength, int newHp, int gold, int bank, bool active)
    {
        var (surface, dungeon, random) = EnterDungeon(AkalabethClass.Fighter, weapon);
        PrepareReplay(surface, dungeon, random, HitSeed, ArchivedAttributes with { Strength = strength });
        SetMonster(dungeon, type, 2, 1, oldHp, terrain, active);
        StartAttack(surface, pause: true);

        surface.ChooseWeapon(weapon);

        var outcome = newHp < 1 ? Outcome.Killed : Outcome.Hit;
        Assert.Equal(new AkalabethAttackResult(outcome, type, newHp, gold), surface.LastAttack);
        Assert.Equal(new AkalabethDungeonMonster(type, (2, 1), newHp, active && newHp > 0), dungeon.Monsters[type - 1]);
        Assert.Equal(terrain + (newHp > 0 ? 10 * type : 0), dungeon[2, 1]);
        Assert.Equal(10 + gold, surface.Attributes.Gold);
        Assert.Equal(bank, dungeon.PendingHitPoints);
        Assert.Equal(AfterHit, random.State);
        Assert.Equal(2.9, Food(surface), 8);
    }

    [Theory]
    [InlineData(true, 1, 4, 8)]
    [InlineData(true, 5, 20, 40)]
    [InlineData(true, 10, 40, 80)]
    [InlineData(false, 10, 22, 26)]
    public void PlaybookScalingChangesOnlyTheStartingHpOfPlacedMonsters(bool enabled, int difficulty,
        int skeletonHp, int ratHp)
    {
        var options = new AkalabethOptions { PlaybookDifficultyScaling = enabled };
        var (_, dungeon, random) = EnterDungeon(options: options, difficulty: difficulty);

        Assert.Equal(new AkalabethDungeonMonster(1, (9, 1), skeletonHp, true), dungeon.Monsters[0]);
        Assert.Equal(new AkalabethDungeonMonster(3, (6, 1), ratHp, true), dungeon.Monsters[2]);
        Assert.Equal(new AkalabethDungeonMonster(2, (0, 0), 6, false), dungeon.Monsters[1]);
        Assert.Equal(ArchivedRandom, random.State);
    }

    [Theory]
    [InlineData(false, 1, 2)]
    [InlineData(true, 0, 1)]
    public void ExitHpOptionPaysTheSelectedAwardOnceOnClimbingOut(bool killsOnly, int afterHit, int afterKill)
    {
        var options = new AkalabethOptions { KillOnlyExitHitPoints = killsOnly };
        var (surface, dungeon, random) = EnterDungeon(options: options);
        PrepareReplay(surface, dungeon, random, HitSeed);
        SetMonster(dungeon, 3, 2, 1, 8);

        StartAttack(surface, pause: true);
        surface.ChooseWeapon(Weapon.Hands);
        Assert.Equal(Outcome.Hit, surface.LastAttack!.Value.Outcome);
        Assert.Equal(afterHit, dungeon.PendingHitPoints);
        surface.CompleteInteraction();
        if (surface.Step == Step.DungeonPause)
            surface.CompleteInteraction();

        SetProperty(random, nameof(random.State), HitSeed);
        StartAttack(surface);
        surface.ChooseWeapon(Weapon.Hands);
        Assert.Equal(Outcome.Killed, surface.LastAttack!.Value.Outcome);
        Assert.Equal(afterKill, dungeon.PendingHitPoints);
        Assert.Equal(14, surface.Attributes.Gold);
        surface.CompleteInteraction();

        var beforeExit = surface.Attributes.HitPoints;
        Assert.Equal(AkalabethDungeonOutcome.Exited, surface.TakeDungeonCommand(Action.Climb));
        Assert.Equal(beforeExit + afterKill, surface.Attributes.HitPoints);
        Assert.Equal(0, dungeon.PendingHitPoints);
    }

    [Theory]
    [InlineData(3, 3, 12, Outcome.Hit, 3, Step.CastleReminder, 3)]
    [InlineData(3, 1, 4, Outcome.Killed, 3, Step.CastleReminder, 3)]
    [InlineData(3, 3, 4, Outcome.Killed, -3, Step.CastleNextQuest, 4)]
    [InlineData(10, 10, 4, Outcome.Killed, -10, Step.CastleKnighthood, -10)]
    public void CastleRecognizesOnlyAKillOfTheAssignedCreature(int task, int target, int hp, Outcome outcome,
        int taskAfterAttack, Step audience, int taskAfterAudience)
    {
        var (surface, dungeon, random) = EnterDungeon();
        PrepareReplay(surface, dungeon, random, HitSeed, ArchivedAttributes with { Dexterity = 50, Stamina = 50 });
        SetMonster(dungeon, target, 2, 1, hp);
        var player = GetField<object>(surface, "player");
        SetProperty(player, nameof(surface.QuestTask), task);
        SetProperty(player, "Name", "Knight");
        StartAttack(surface, pause: true);

        surface.ChooseWeapon(Weapon.Hands);

        Assert.Equal(outcome, surface.LastAttack!.Value.Outcome);
        Assert.Equal(Step.DungeonAttackPause, surface.Step);
        Assert.Equal(taskAfterAttack, surface.QuestTask);
        surface.CompleteInteraction();
        if (surface.Step == Step.DungeonPause)
            surface.CompleteInteraction();
        Assert.Equal(AkalabethDungeonOutcome.Exited, surface.TakeDungeonCommand(Action.Climb));

        // Jump to the castle as in the prepared ROM turn-in checkpoints.
        SetProperty(surface, nameof(surface.Position), (7, 18));
        Assert.Equal(AkalabethSurfaceOutcome.Castle, surface.TakeCommand(AkalabethSurfaceAction.Enter));
        Assert.Equal(audience, surface.Step);
        Assert.Equal(taskAfterAudience, surface.QuestTask);
    }

    [Theory]
    [InlineData(22.75, 7, 0x804ef35b88UL)]
    [InlineData(22.74999999254942, 12, 0x8040000000UL)]
    public void EqualityInTheAccuracyCheckHits(double dexterity, int hp, ulong expectedRandom)
    {
        var (surface, dungeon, random) = EnterDungeon();
        PrepareReplay(surface, dungeon, random, EqualitySeed, ArchivedAttributes with { Dexterity = dexterity });
        SetMonster(dungeon, 3, 2, 1, 12);
        StartAttack(surface, pause: true);

        surface.ChooseWeapon(Weapon.Hands);

        Assert.Equal(hp, dungeon.Monsters[2].HitPoints);
        Assert.Equal(expectedRandom, random.State);
    }

    [Theory]
    [InlineData(false, 2, 4, 1, AfterHit)]
    [InlineData(false, 5, 12, 1, AfterFirstDraw)]
    [InlineData(true, 5, 4, 0, AfterHit)]
    [InlineData(true, 7, 12, 0, AfterFirstDraw)]
    public void AxeChoiceWaitsAndThrowsSpendAnAxeEvenOnAMiss(bool throwAxe, int targetX, int hp, int axes, ulong expectedRandom)
    {
        var (surface, dungeon, random) = EnterDungeon(AkalabethClass.Fighter, Weapon.Axe);
        PrepareReplay(surface, dungeon, random, HitSeed);
        SetTile(dungeon, 2, 1, 1);
        SetMonster(dungeon, 3, targetX, 1, 12);
        StartAttack(surface, pause: true);
        surface.ChooseWeapon(Weapon.Axe);
        Assert.Equal(Step.DungeonAxeMode, surface.Step);
        Assert.Equal(HitSeed, random.State);
        Assert.Equal(2.9, Food(surface), 8);

        surface.ChooseAxeMode(throwAxe);

        Assert.Equal(hp, dungeon.Monsters[2].HitPoints);
        Assert.Equal(axes, Count(surface, Weapon.Axe));
        Assert.Equal(expectedRandom, random.State);
    }

    [Theory]
    [InlineData(1, 1, 1, 0, 4, 1, true)]
    [InlineData(1, 1, 1, 0, 6, 1, true)]
    [InlineData(1, 1, 1, 0, 7, 1, false)]
    [InlineData(1, 1, -1, 0, 0, 1, false)]
    [InlineData(1, 1, 0, -1, 1, 0, true)]
    [InlineData(9, 1, 1, 0, 10, 1, false)]
    [InlineData(1, 9, 0, 1, 1, 10, false)]
    public void BowScansFiveSquaresThroughTerrainWithinTheRetailBounds(int x, int y, int dx, int dy,
        int targetX, int targetY, bool hit)
    {
        var (surface, dungeon, random) = EnterDungeon(AkalabethClass.Fighter, Weapon.Bow);
        PrepareReplay(surface, dungeon, random, HitSeed);
        SetProperty(dungeon, nameof(dungeon.Position), (x, y));
        SetProperty(dungeon, nameof(dungeon.Facing), (dx, dy));
        SetTile(dungeon, 2, 1, 4);
        SetTile(dungeon, 3, 1, 3);
        if (targetX == 4)
        {
            SetMonster(dungeon, 1, 6, 1, 20);
        }
        SetMonster(dungeon, 3, targetX, targetY, 12);
        StartAttack(surface, pause: true);

        surface.ChooseWeapon(Weapon.Bow);

        Assert.Equal(hit ? 4 : 12, dungeon.Monsters[2].HitPoints);
        if (targetX == 4)
        {
            Assert.Equal(20, dungeon.Monsters[0].HitPoints);
        }
        Assert.Equal(1, Count(surface, Weapon.Bow));
        Assert.Equal(hit ? AfterHit : AfterFirstDraw, random.State);
    }

    [Theory]
    [InlineData(AkalabethClass.Mage, Effect.UpLadder, EqualitySeed, 8, 1, 0x8040000000UL)]
    [InlineData(AkalabethClass.Mage, Effect.DownLadder, ChargeSeed, 7, 0, HitSeed)]
    [InlineData(AkalabethClass.Fighter, null, HitSeed, 8, 1, AfterFirstDraw)]
    [InlineData(AkalabethClass.Fighter, null, 0x8046b6ebdfUL, 7, 1, 0x7f3f68f919UL)]
    [InlineData(AkalabethClass.Fighter, null, 0x8034c58243UL, 8, 1, 0x8100000000UL)]
    public void AmuletLaddersReplaceTheTileAndTakeATurnWithoutPausing(AkalabethClass playerClass, Effect? effect,
        ulong seed, int tile, int amulets, ulong expectedRandom)
    {
        var (surface, dungeon, random) = EnterDungeon(playerClass, Weapon.Amulet);
        PrepareReplay(surface, dungeon, random, seed);
        SetTile(dungeon, 1, 1, 5);
        StartAttack(surface, pause: true);
        surface.ChooseWeapon(Weapon.Amulet);
        if (effect is { } choice)
        {
            Assert.Equal(Step.DungeonAmuletEffect, surface.Step);
            Assert.False(surface.ChooseAmuletEffect(null));
            Assert.False(surface.ChooseAmuletEffect((Effect)0));
            Assert.False(surface.ChooseAmuletEffect((Effect)5));
            Assert.False(surface.ChooseAmuletEffect((Effect)9));
            Assert.Equal(seed, random.State);
            Assert.Equal(1, Count(surface, Weapon.Amulet));
            Assert.Equal(2.9, Food(surface), 8);
            Assert.True(surface.ChooseAmuletEffect(choice));
        }

        Assert.Equal(tile == 8 ? Outcome.UpLadder : Outcome.DownLadder, surface.LastAttack?.Outcome);
        Assert.Equal(tile, dungeon[1, 1]);
        Assert.Equal(1, dungeon.Depth);
        Assert.Equal(amulets, Count(surface, Weapon.Amulet));
        Assert.Equal(Step.DungeonCommand, surface.Step);
        Assert.Equal(expectedRandom, random.State);
        Assert.Equal(2.8, Food(surface), 8);
    }

    [Theory]
    [InlineData(AkalabethClass.Mage, ChargeSeed, 1, 20, 8, 0, 1, AfterHit)]
    [InlineData(AkalabethClass.Mage, ArchivedRandom, 1, 20, 20, 1, 0, HitSeed)]
    [InlineData(AkalabethClass.Fighter, AfterFirstDraw, 2, 25, 9, 1, 3, 0x80626cb8e1UL)]
    public void AmuletAttackUsesTheRangedScanAndDepthBasedDamage(AkalabethClass playerClass, ulong seed, int depth,
        int oldHp, int hp, int amulets, int bank, ulong expectedRandom)
    {
        var (surface, dungeon, random) = EnterDungeon(playerClass, Weapon.Amulet);
        var attributes = ArchivedAttributes with { Dexterity = depth == 2 ? 30 : 15 };
        PrepareReplay(surface, dungeon, random, seed, attributes);
        SetProperty(dungeon, nameof(dungeon.Depth), depth);
        SetMonster(dungeon, 3, 5, 1, oldHp);
        StartAttack(surface, pause: true);
        surface.ChooseWeapon(Weapon.Amulet);
        if (playerClass == AkalabethClass.Mage)
        {
            Assert.True(surface.ChooseAmuletEffect(Effect.MagicAttack));
        }

        var expected = new AkalabethAttackResult(hp == oldHp ? Outcome.Missed : Outcome.Hit, 3, hp == oldHp ? null : hp);
        Assert.Equal(expected, surface.LastAttack);
        Assert.Equal(amulets == 0, surface.LastAmuletChargeSpent);
        Assert.Equal(hp, dungeon.Monsters[2].HitPoints);
        Assert.Equal(bank, dungeon.PendingHitPoints);
        Assert.Equal(amulets, Count(surface, Weapon.Amulet));
        Assert.Equal(expectedRandom, random.State);
        Assert.Equal(Step.DungeonAttackPause, surface.Step);
    }

    [Theory]
    [InlineData(AkalabethClass.Mage, ChargeSeed, Outcome.Toad, 21, 3, 3, 3, 3, 0, AfterFirstDraw)]
    [InlineData(AkalabethClass.Mage, HitSeed, Outcome.Lizard, 52, 57, 37, 10, 30, 1, AfterHit)]
    [InlineData(AkalabethClass.Mage, ArchivedRandom, Outcome.Backfire, 10.5, 23, 15, 4, 12, 1, HitSeed)]
    [InlineData(AkalabethClass.Fighter, ChargeSeed, Outcome.Toad, 21, 3, 3, 3, 3, 1, AfterFirstDraw)]
    public void TransformationsKeepGoldAndBackfireKeepsFractionalHp(AkalabethClass playerClass, ulong seed,
        Outcome outcome, double hp, int strength, int dexterity, int stamina, int wisdom, int amulets, ulong expectedRandom)
    {
        var (surface, dungeon, random) = EnterDungeon(playerClass, Weapon.Amulet);
        PrepareReplay(surface, dungeon, random, seed);
        StartAttack(surface, pause: true);
        surface.ChooseWeapon(Weapon.Amulet);
        if (playerClass == AkalabethClass.Mage)
        {
            Assert.True(surface.ChooseAmuletEffect(Effect.Transformation));
        }

        Assert.Equal(new AkalabethAttackResult(outcome), surface.LastAttack);
        Assert.Equal(amulets == 0, surface.LastAmuletChargeSpent);
        Assert.Equal(new AkalabethRoll(hp, strength, dexterity, stamina, wisdom, 10), surface.Attributes);
        Assert.Equal(hp, surface.Status?.HitPoints);
        Assert.Equal(amulets, Count(surface, Weapon.Amulet));
        Assert.Equal(expectedRandom, random.State);
        Assert.Equal(Step.DungeonCommand, surface.Step);
        Assert.Equal(2.8, Food(surface), 8);
    }

    [Fact]
    public void PlayerPauseThenMonsterPauseResumeOneTurn()
    {
        var (surface, dungeon, random) = EnterDungeon(AkalabethClass.Fighter, Weapon.Shield);
        PrepareReplay(surface, dungeon, random, HitSeed, ArchivedAttributes with { Stamina = 50 });
        SetMonster(dungeon, 3, 2, 1, 12);
        StartAttack(surface, pause: true);
        surface.ChooseWeapon(Weapon.Shield);

        Assert.Equal(Step.DungeonAttackPause, surface.Step);
        Assert.Equal(6, dungeon.Monsters[2].HitPoints);
        Assert.Equal(1, dungeon.PendingHitPoints);
        Assert.Empty(surface.MonsterEvents);
        Assert.Equal(2.9, Food(surface), 8);
        Assert.Equal(AfterHit, random.State);
        Assert.Throws<InvalidOperationException>(() => surface.TakeDungeonCommand(Action.Pass));

        surface.CompleteInteraction();

        Assert.Equal(Step.DungeonPause, surface.Step);
        Assert.Equal(new AkalabethMonsterEvent(3, AkalabethMonsterAction.Missed), Assert.Single(surface.MonsterEvents));
        Assert.Equal(2.8, Food(surface), 8);
        Assert.Equal(0x801e7997dcUL, random.State);

        surface.CompleteInteraction();

        Assert.Equal(Step.DungeonCommand, surface.Step);
        Assert.Equal(2.8, Food(surface), 8);
        Assert.Equal(0x801e7997dcUL, random.State);
    }

    [Fact]
    public void ExitingPaysTheAccumulatedBankIncludingHitsOnSurvivingMonsters()
    {
        var (surface, dungeon, random) = EnterDungeon(AkalabethClass.Fighter, Weapon.Shield);
        PrepareReplay(surface, dungeon, random, HitSeed);
        SetMonster(dungeon, 3, 2, 1, 12);
        SetProperty(dungeon, nameof(dungeon.PendingHitPoints), 2);
        StartAttack(surface);
        surface.ChooseWeapon(Weapon.Shield);
        Assert.Equal(3, dungeon.PendingHitPoints);
        Assert.True(dungeon.Monsters[2].Active);
        Assert.Equal(18, surface.Attributes.HitPoints);

        Assert.Equal(AkalabethDungeonOutcome.Exited, surface.TakeDungeonCommand(Action.Climb));

        Assert.Equal(0, dungeon.PendingHitPoints);
        Assert.Equal(21, surface.Attributes.HitPoints);
        Assert.Equal(1.7, Food(surface), 8);
        Assert.Equal(0x80626cb8e1UL, random.State);
    }

    [Fact]
    public void StarvationAfterAHitSkipsTheMonsterPass()
    {
        var (surface, dungeon, random) = EnterDungeon();
        PrepareReplay(surface, dungeon, random, HitSeed);
        SetMonster(dungeon, 3, 2, 1, 12);
        var player = GetField<object>(surface, "player");
        GetField<Dictionary<string, double>>(player, "inventory")[ItemKeys[0]] = 0;
        StartAttack(surface);

        surface.ChooseWeapon(Weapon.Hands);

        Assert.Equal(Step.Starved, surface.Step);
        Assert.Equal(7, dungeon.Monsters[2].HitPoints);
        Assert.Equal(0, surface.Attributes.HitPoints);
        Assert.Empty(surface.MonsterEvents);
        Assert.Equal(AfterHit, random.State);
    }

    [Fact]
    public void TheAutomapKeepsPassagesAndTrapsToItself()
    {
        var (surface, dungeon, _) = EnterDungeon();
        var map = new Automap("test");
        surface.Observe(map);
        var place = map.Position!.Place;
        Assert.Equal((1, 1, 1, 1), (place.Level, map.Position.X, map.Position.Y, map.Position.Facing));
        var turns = 0;
        for (var step = 0; step < 60 && surface.Step == Step.DungeonCommand; step++)
        {
            surface.TakeDungeonCommand(step % 3 == 2 ? Action.TurnRight : Action.Forward);
            if (surface.Step != Step.DungeonCommand || dungeon.Depth != 1)
                break;
            surface.Observe(map);
            turns++;
            for (var y = 0; y < AkalabethDungeon.Size; y++)
                for (var x = 0; x < AkalabethDungeon.Size; x++)
                    if (map[place, x, y] is { } seen)
                    {
                        // A chest and the monsters that look like one, and nothing for what the view does not draw.
                        AutomapCell[] expected = (dungeon[x, y] % 10) switch
                        {
                            1 or 3 => [AutomapCell.Wall],
                            4 => [AutomapCell.Door],
                            7 => [AutomapCell.Floor | AutomapCell.LadderDown],
                            8 => [AutomapCell.Floor | AutomapCell.LadderUp],
                            9 => [AutomapCell.Floor | AutomapCell.HoleBelow],
                            _ => [AutomapCell.Floor]
                        };
                        Assert.Contains((AutomapCell)seen & ~AutomapCell.Chest, expected.Append(AutomapCell.Floor));
                    }
        }
        Assert.True(turns > 0);
    }

    private static (AkalabethSurface Surface, AkalabethDungeon Dungeon, ApplesoftRandom Random) EnterDungeon(
        AkalabethClass playerClass = AkalabethClass.Fighter, Weapon weapon = Weapon.Hands,
        AkalabethOptions options = default, int difficulty = 1)
    {
        var random = new ApplesoftRandom();
        var creation = new AkalabethCharacterCreation(random, CreationRules, options);
        creation.SubmitNumber("42");
        creation.SubmitNumber(difficulty.ToString(CultureInfo.InvariantCulture));
        creation.ReviewRoll(accept: true);
        creation.SelectClass(playerClass);
        var offers = ItemKeys.Select((key, slot) => new AkalabethShopOffer(key, 1, slot == 0 ? 10 : 1));
        var shop = new AkalabethOpeningShop(creation, offers);
        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(ItemKeys[0]));
        if (weapon != Weapon.Hands)
        {
            Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(ItemKeys[(int)weapon]));
        }
        shop.Leave();
        var surface = shop.StartSurface(ItemKeys[0]);
        foreach (var action in new[]
        {
            AkalabethSurfaceAction.West, AkalabethSurfaceAction.West, AkalabethSurfaceAction.North,
            AkalabethSurfaceAction.West, AkalabethSurfaceAction.West, AkalabethSurfaceAction.South,
            AkalabethSurfaceAction.South
        })
        {
            surface.TakeCommand(action);
        }
        Assert.Equal(AkalabethSurfaceOutcome.DungeonEntrance, surface.TakeCommand(AkalabethSurfaceAction.Enter));
        return (surface, surface.Dungeon!, random);
    }

    private static void StartAttack(AkalabethSurface surface, bool pause = false)
    {
        if (pause)
        {
            surface.TakeDungeonCommand(Action.TogglePause);
        }
        Assert.Equal(AkalabethDungeonOutcome.Attack, surface.TakeDungeonCommand(Action.Attack));
        Assert.Equal(Step.DungeonWeapon, surface.Step);
    }

    // Apply the same targeted state edits as the ROM replays after reaching the normal dungeon prompt.
    private static void PrepareReplay(AkalabethSurface surface, AkalabethDungeon dungeon, ApplesoftRandom random,
        ulong seed, AkalabethRoll? attributes = null)
    {
        foreach (var monster in dungeon.Monsters.Where(monster => monster.Active).ToArray())
        {
            var (x, y) = monster.Position;
            SetTile(dungeon, x, y, dungeon[x, y] - 10 * monster.Type);
            GetField<AkalabethDungeonMonster[]>(dungeon, "monsters")[monster.Type - 1] = monster with { Active = false };
        }
        SetProperty(random, nameof(random.State), seed);
        SetProperty(GetField<object>(surface, "player"), nameof(surface.Attributes), attributes ?? ArchivedAttributes);
    }

    private static void SetMonster(AkalabethDungeon dungeon, int type, int x, int y, int hp, int terrain = 0, bool active = true)
    {
        GetField<AkalabethDungeonMonster[]>(dungeon, "monsters")[type - 1] = new(type, (x, y), hp, active);
        SetTile(dungeon, x, y, 10 * type + terrain);
    }

    private static void SetTile(AkalabethDungeon dungeon, int x, int y, int value) =>
        GetField<short[]>(dungeon, "tiles")[y * AkalabethDungeon.Size + x] = (short)value;

    private static double Food(AkalabethSurface surface) => surface.Inventory[ItemKeys[0]];

    private static double Count(AkalabethSurface surface, Weapon weapon) => surface.Inventory[ItemKeys[(int)weapon]];

    private static T GetField<T>(object instance, string name) =>
        (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;

    private static void SetProperty(object instance, string name, object value) =>
        instance.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(instance, value);
}
