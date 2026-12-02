using System.Reflection;
using Action = OpenSosaria.Core.AkalabethSurfaceAction;
using Step = OpenSosaria.Core.AkalabethSurfaceStep;

namespace OpenSosaria.Core.Tests;

public sealed class AkalabethCastleTests
{
    private static readonly RulesProfile Retail = RulesProfile.Resolve("akalabeth-apple2-retail", "akalabeth");
    private const string Food = "item/base/food";
    private const string Name = "JANE DOE";
    private const ulong CastleRandom = 0x805c899c9a;
    private static readonly AkalabethRoll BeforeReward = new(21, 23, 15, 4, 12, 10);
    private static readonly AkalabethRoll OneReward = new(22, 24, 16, 5, 13, 11);
    private static readonly AkalabethRoll TwoRewards = new(23, 25, 17, 6, 14, 12);

    [Theory]
    [InlineData("JANE DOE")]
    [InlineData("L")]
    public void DecliningClearsTheNameAndWaitsBeforeSpendingFood(string name)
    {
        var (surface, random) = Prepare();
        Enter(surface, Step.CastleName);
        Check(surface, random, "", 0, BeforeReward, 10);
        surface.SubmitCastleName(name);
        Assert.Equal(Step.CastleOffer, surface.Step);
        Check(surface, random, name, 0, BeforeReward, 10);

        surface.AnswerCastleOffer(accept: false);

        Assert.Equal(Step.CastleDismissal, surface.Step);
        Check(surface, random, "", 0, BeforeReward, 10);
        ReturnToSurface(surface);
        Check(surface, random, "", 0, BeforeReward, 9);
        Enter(surface, Step.CastleName);
        Check(surface, random, "", 0, BeforeReward, 9);
    }

    [Fact]
    public void AcceptanceAssignsTheTaskBeforeTheRewardAndAVisitWithAnActiveTaskIsAReminder()
    {
        var (surface, random) = Prepare();
        Enter(surface, Step.CastleName);
        Check(surface, random, "", 0, BeforeReward, 10);
        surface.SubmitCastleName(Name);
        Assert.Equal(Step.CastleOffer, surface.Step);
        Check(surface, random, Name, 0, BeforeReward, 10);
        Assert.Throws<InvalidOperationException>(surface.CompleteInteraction);

        surface.AnswerCastleOffer(accept: true);

        Assert.Equal(Step.CastleFirstQuest, surface.Step);
        Assert.Throws<InvalidOperationException>(() => surface.SubmitCastleName("L"));
        Check(surface, random, Name, 4, BeforeReward, 10);
        ReturnToSurface(surface);
        Check(surface, random, Name, 4, OneReward, 9);
        Enter(surface, Step.CastleReminder);
        Check(surface, random, Name, 4, OneReward, 9);
        ReturnToSurface(surface);
        Check(surface, random, Name, 4, OneReward, 8);
    }

    [Fact]
    public void AcceptingWithABlankNameLeavesTheNextVisitAtTheFirstAudience()
    {
        var (surface, random) = Prepare();
        AcceptFirstQuest(surface, "");
        Check(surface, random, "", 4, BeforeReward, 10);
        ReturnToSurface(surface);
        Check(surface, random, "", 4, OneReward, 9);

        AcceptFirstQuest(surface, "");

        Check(surface, random, "", 4, OneReward, 9);
        ReturnToSurface(surface);
        Check(surface, random, "", 4, TwoRewards, 8);
    }

    [Theory]
    [InlineData(3, 10, 1, 4, 11)]
    [InlineData(11.99999999627471, 10, 3, 12.99999999627471, 11)]
    [InlineData(30, 10, 10, 31, 11)]
    [InlineData(9999, 9999, 10, 9999, 9999)]
    public void FirstTaskUsesWisdomBeforeTheReward(double wisdom, int gold, int task, double newWisdom, int newGold)
    {
        var attributes = BeforeReward with { Wisdom = wisdom, Gold = gold };
        var (surface, random) = Prepare(attributes: attributes);
        AcceptFirstQuest(surface, "L");
        Check(surface, random, "L", task, attributes, 10);

        ReturnToSurface(surface);

        Check(surface, random, "L", task, OneReward with { Wisdom = newWisdom, Gold = newGold }, 9);
    }

    [Fact]
    public void AStoredNameAndTaskZeroAdvanceToTheFirstMonsterSlot()
    {
        var (surface, random) = Prepare(attributes: BeforeReward with { Wisdom = 2.5 });
        AcceptFirstQuest(surface, "L");
        Check(surface, random, "L", 0, BeforeReward with { Wisdom = 2.5 }, 10);
        ReturnToSurface(surface);
        Check(surface, random, "L", 0, OneReward with { Wisdom = 3.5 }, 9);

        Enter(surface, Step.CastleNextQuest);

        Check(surface, random, "L", 1, OneReward with { Wisdom = 3.5 }, 9);
        ReturnToSurface(surface);
        Check(surface, random, "L", 1, TwoRewards with { Wisdom = 4.5 }, 8);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(-2, 3)]
    [InlineData(-3, 4)]
    [InlineData(-4, 5)]
    [InlineData(-5, 6)]
    [InlineData(-6, 7)]
    [InlineData(-7, 8)]
    [InlineData(-8, 9)]
    [InlineData(-9, 10)]
    public void ACompletedIntermediateTaskAdvancesBeforeTheReward(int completed, int next)
    {
        var (surface, random) = Prepare(name: Name, task: completed);

        Enter(surface, Step.CastleNextQuest);

        Check(surface, random, Name, next, BeforeReward, 10);
        ReturnToSurface(surface);
        Check(surface, random, Name, next, OneReward, 9);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(10, 11)]
    public void KnighthoodCanRepeatAndSuggestsTheNextDifficulty(int difficulty, int suggestedDifficulty)
    {
        var (surface, random) = Prepare(name: Name, task: -10, difficulty: difficulty);
        for (var visit = 0; visit < 2; visit++)
        {
            Enter(surface, Step.CastleKnighthood);
            Assert.Equal(suggestedDifficulty, surface.SuggestedDifficulty);
            Check(surface, random, Name, -10, visit == 0 ? BeforeReward : OneReward, 10 - visit);

            ReturnToSurface(surface);

            Assert.Null(surface.SuggestedDifficulty);
            Assert.Equal(difficulty, surface.Difficulty);
            Check(surface, random, Name, -10, visit == 0 ? OneReward : TwoRewards, 9 - visit);
        }
    }

    [Theory]
    [InlineData(1, false, 4)]
    [InlineData(0, false, 4)]
    [InlineData(0, true, -10)]
    public void TheRewardPrecedesTheReturnTurnAndStarvation(int food, bool finalQuest, int task)
    {
        var name = finalQuest ? Name : "L";
        var (surface, random) = Prepare(food: food, name: finalQuest ? Name : "", task: finalQuest ? -10 : 0);
        if (finalQuest)
        {
            Enter(surface, Step.CastleKnighthood);
        }
        else
        {
            AcceptFirstQuest(surface, name);
        }
        Check(surface, random, name, task, BeforeReward, food);

        surface.CompleteInteraction();

        Assert.Equal(food == 0 ? Step.Starved : Step.Command, surface.Step);
        var attributes = food == 0 ? OneReward with { HitPoints = 0 } : OneReward;
        Check(surface, random, name, task, attributes, food - 1);
    }

    private static void Enter(AkalabethSurface surface, Step step)
    {
        Assert.Equal(AkalabethSurfaceOutcome.Castle, surface.TakeCommand(Action.Enter));
        Assert.Equal(step, surface.Step);
    }

    private static void AcceptFirstQuest(AkalabethSurface surface, string name)
    {
        Enter(surface, Step.CastleName);
        surface.SubmitCastleName(name);
        Assert.Equal(Step.CastleOffer, surface.Step);
        surface.AnswerCastleOffer(accept: true);
        Assert.Equal(Step.CastleFirstQuest, surface.Step);
    }

    private static void ReturnToSurface(AkalabethSurface surface)
    {
        surface.CompleteInteraction();
        Assert.Equal(Step.Command, surface.Step);
        Assert.Equal(new AkalabethSurfaceStatus(surface.Inventory[Food], surface.Attributes.HitPoints, surface.Attributes.Gold),
            surface.Status);
    }

    private static void Check(AkalabethSurface surface, ApplesoftRandom random, string name, int task,
        AkalabethRoll attributes, double food)
    {
        Assert.Equal((7, 18), surface.Position);
        Assert.Equal(name, surface.PlayerName);
        Assert.Equal(task, surface.QuestTask);
        Assert.Equal(attributes, surface.Attributes);
        Assert.Equal(food, surface.Inventory[Food]);
        Assert.Equal(CastleRandom, random.State);
    }

    private static (AkalabethSurface Surface, ApplesoftRandom Random) Prepare(int food = 10, string name = "",
        int task = 0, int difficulty = 1, AkalabethRoll? attributes = null)
    {
        var random = new ApplesoftRandom();
        var creation = Retail.CreateCharacterCreation(random);
        Assert.True(creation.SubmitNumber("42"));
        Assert.True(creation.SubmitNumber(difficulty == 1 ? "1" : "10"));
        creation.ReviewRoll(accept: true);
        Assert.True(creation.SelectClass(AkalabethClass.Fighter));
        var shop = Retail.CreateOpeningShop(creation, [new(Food, 1, food + 3)]);
        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(Food));
        shop.Leave();
        var surface = shop.StartSurface(Food);
        surface.TakeCommand(Action.East);
        surface.TakeCommand(Action.East);
        surface.TakeCommand(Action.South);

        // Prepare the same player state as the ROM replays at the castle command prompt.
        var player = typeof(AkalabethSurface).GetField("player", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(surface)!;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        player.GetType().GetProperty("Attributes", flags)!.SetValue(player, attributes ?? BeforeReward);
        player.GetType().GetProperty("Name", flags)!.SetValue(player, name);
        player.GetType().GetProperty("QuestTask", flags)!.SetValue(player, task);
        return (surface, random);
    }
}
